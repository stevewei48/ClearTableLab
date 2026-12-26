using System;
using System.Linq;
using System.Collections.Generic;

partial class Engine {
 // A rail ball is a problem only if it lacks a reasonably open direct lane.
 public static double RailGap(V p){
  return Math.Min(Math.Min(p.x,W-p.x),Math.Min(p.y,H-p.y))-R;
 }
 static bool HasExit(Dictionary<int,V> b,int id){
  V obj=b[id];
  for(int h=0;h<6;h++){
   V rough=(mouths[h].drop-obj).unit();
   V back=obj-rough*(2*R);
   if(RailGap(back)<-4)continue;
   var e=FindEntry(obj,h);
   if(e==null||e.margin<2.5||!Clear(b,id,obj,e.aim))continue;
   V n=(e.aim-obj).unit(),g=obj-n*(2*R);
   if(!OnCloth(g)||!Clear(b,id,g,g))continue;
   // There must be room to approach the contact point, including on cuts.
   V side=new V(-n.y,n.x);
   for(int i=-1;i<=1;i++){
    V from=g-(n+side*(i*1.25)).unit()*100;
    if(OnCloth(from)&&Clear(b,id,from,g))return true;
   }
  }
  return false;
 }
 public static int RailProblems(Dictionary<int,V> b,bool stripe){
  int mask=0;
  foreach(var kv in b){
   int id=kv.Key;
   if(id==0||id!=8&&(id>8)!=stripe)continue;
   if(RailGap(kv.Value)<=2*R&&!HasExit(b,id))mask|=1<<id;
  }
  return mask;
 }
 static int Freed(Dictionary<int,V> before,Dictionary<int,V> after,Shot shot,int mask){
  if(mask==0)return 0;
  foreach(int id in shot.moved.Keys){
   if((mask&(1<<id))==0)continue;
   V p=after[id];
   if(RailGap(p)>=Math.Max(R,RailGap(before[id])+R*.5)&&HasExit(after,id))return id;
  }
  return 0;
 }
 // Common deviations across all routes for stable, comparable results.
 public const int Trials=192;
 // These are conservative practice settings, not measured player statistics.
 // Lateral impact error combines a contact-point floor (mm) and angular error.
 [ThreadStatic] static int aimLevel;
 public static int AimLevel {
  get{return aimLevel==0?3:aimLevel;}
  set{if(value<3||value>5)throw new ArgumentOutOfRangeException("value");aimLevel=value;}
 }
 static double CutLimit {get{return AimLevel==5?.25:AimLevel==4?.32:.39;}}
 public static double AimScale {get{return AimLevel==5?.42:AimLevel==4?.66:1;}}
 static double AimSigma(double distance){
  return AimScale*Math.Sqrt(.27*.27+Math.Pow(.00072*distance,2));
 }
 // Extra execution demand for a long power draw or a tip very near
 // the edge. A short stop or a gentle low hit has no such surcharge.
 internal static double CueDemand(double distance,double spin,double side,int power){
  double draw=Math.Max(0,-spin-.8);
  double reach=Math.Min(1.6,Math.Max(0,distance-300)/750);
  double pace=Math.Max(0,power-50)/50.0;
  double edge=Math.Max(0,Math.Sqrt(spin*spin+side*side)-1.8);
  return draw*(.19*reach+.18*pace)+.22*edge*edge;
 }
 static double Spread(Dictionary<int,V> b,V dir,double length,Shot s){
  double sigma=AimSigma(length);
  double load=1+.11*Math.Abs(s.side)+.045*Math.Abs(s.spin)+.005*Math.Max(0,s.power-55)
   +CueDemand(length,s.spin,s.side,s.power);
  V rear=b[0]-dir*180;
  if(!Inside(rear)){
   load+=.18+.23*Math.Max(0,-s.spin);
   if(RailGap(b[0])<15)load+=.3;
  }
  foreach(var k in b)if(k.Key!=0&&Gap(b[0],rear,k.Value)<R+7){load+=.65;break;}
  return sigma*load;
 }
 static double Difficulty(Dictionary<int,V> b,Shot shot){
  V obj=b[shot.ball],cue=b[0],u=(shot.ghost-cue).unit();
  double cut=Math.Max(.01,u.dot(shot.normal));
  double miss=Spread(b,u,(shot.ghost-cue).len(),shot)/(2*R*cut);
  if(shot.Special){
   double risk=miss*(obj-shot.aim).len()/Math.Max(1,shot.margin);
   if(shot.style==Kind.Jump)return risk*1.85+.18;
   double leg=(b[shot.entry.other]-obj).len();
   return risk*(1+leg/D*.65)+.16;
  }
  double run=(obj-shot.entry.First).len()+(shot.aim-shot.entry.First).len();
  double scatter=run*Math.Sqrt(miss*miss+.0015*.0015);
  if(shot.Bank)scatter=Math.Sqrt(scatter*scatter+Math.Pow((shot.aim-shot.entry.bounce).len()*.006,2));
  return scatter/Math.Max(.1,shot.margin);
 }
 struct ErrorSample { public double aim,vertical,lateral,rail;public int power; }
 static readonly ErrorSample[,] errors=Samples(1531),validation=Samples(29093);
 static double Gaussian(Random random){
  return Math.Sqrt(-2*Math.Log(1-random.NextDouble()))*Math.Cos(2*Math.PI*random.NextDouble());
 }
 static ErrorSample[,] Samples(int seed){
  var result=new ErrorSample[Trials,8];
  var rng=new Random(seed);
  for(int i=0;i<Trials;i++)for(int j=0;j<8;j++)result[i,j]=new ErrorSample{
   aim=Gaussian(rng),vertical=Gaussian(rng)*.12,lateral=Gaussian(rng)*.12,rail=Gaussian(rng)*.03,
   power=(int)Math.Round(2.0*Gaussian(rng))};
  return result;
 }
 // Re-aim at the chosen pocket from the simulated lie. Trace the perturbed
 // cue ray to its true contact, then test the resulting object-ball ray.
 static Shot Attempt(Dictionary<int,V> b,Shot planned,ErrorSample err,bool deferContact=false){
  int id=planned.ball,h=planned.hole;
  V obj=b[id],cue=b[0];
  Entry e=planned.entry;
  if(planned.Special){
   int power=Math.Max(1,Math.Min(100,planned.power+err.power));
   V tipError=new V(planned.side+err.lateral,planned.spin+err.vertical);
   if(tipError.len()>Math.Sqrt(8))tipError=tipError.unit()*Math.Sqrt(8);
   return Trick(b,id,h,tipError.y,tipError.x,power,e,err,new Film(b,planned.ghost-cue,null,true));
  }
  if((obj-planned.normal*(2*R)-planned.ghost).len()>.001){
   e=planned.Bank?BankEntry(obj,h,e.rail):FindEntry(obj,h);
   if(e==null)return null;
  }
  V center=obj-(e.First-obj).unit()*(2*R),line=(center-cue).unit();
  double length=(center-cue).len();
  if(length<1)return null;
  double error=err.aim*Spread(b,line,length,planned)/length;
  V u=(line+new V(-line.y,line.x)*error).unit(),delta=obj-cue;
  double along=u.dot(delta),disc=4*R*R-delta.dot(delta)+along*along;
  if(along<=0||disc<=0)return null;
  double travel=along-Math.Sqrt(disc);
  V g=cue+u*travel,n=(obj-g).unit();
  if(travel<1||u.dot(n)<CutLimit||!OnCloth(g)||!Clear(b,id,cue,g)||Sweep(cue,u,travel).distance<travel-.001)return null;
  var hit=Sweep(obj,n,4000);
  var actual=new Entry{margin=e.margin};
  if(planned.Bank){
   V normal=normals[e.rail];
   if(hit.jaw||hit.hole>=0||hit.normal.dot(normal)<.999)return null;
   actual.bounce=obj+n*hit.distance;actual.rail=e.rail;
   V reflected=n*BankTangent-normal*((BankTangent+BankNormal+err.rail)*n.dot(normal));
   actual.retention=reflected.len();
   var end=Sweep(actual.bounce,reflected.unit(),4000);
   if(end.hole!=h)return null;
   actual.aim=actual.bounce+reflected.unit()*end.distance;
  }else{
   if(hit.hole!=h)return null;
   actual.aim=obj+n*hit.distance;
   if(!Clear(b,id,obj,actual.aim))return null;
  }
  V tip=new V(planned.side+err.lateral,planned.spin+err.vertical);
  if(tip.len()>Math.Sqrt(8))tip=tip.unit()*Math.Sqrt(8);
  return TryShot(b,id,h,tip.y,tip.x,Math.Max(1,Math.Min(100,planned.power+err.power)),actual,deferContact);
 }
 // Correct the leave using only the table visible BEFORE this stroke.
 // The independent execution error is applied once, after control selection.
 static Shot Execute(Dictionary<int,V> b,Route route,int j,ErrorSample error){
  Shot plan=route.shots[j];
  if(route.adjust&&j>0&&plan.ball==8&&!plan.Special&&!plan.Bank&&(b[0]-route.shots[j-1].path.Last()).len()>5){
   // Reassess scratch risk and pocket access before committing to the eight.
   var pick=Attempt(b,plan,new ErrorSample());
   double risk=pick==null?2:Difficulty(b,pick);
   if(risk>.65){
    V obj=b[8];
    for(int h=0;h<6;h++){
     Entry entry=FindEntry(obj,h);
     if(entry==null)continue;
     V axis8=(entry.aim-obj).unit(),ghost=obj-axis8*D;
     if((ghost-b[0]).unit().dot(axis8)<CutLimit||!Clear(b,8,obj,entry.aim)||!Clear(b,8,b[0],ghost))continue;
     foreach(int power in new[]{38,52,68}){
      var candidate=TryShot(b,8,h,0,0,power,entry,true);
      if(candidate==null||candidate.moved.Count>0)continue;
      var safe=Attempt(b,candidate,new ErrorSample());
      if(safe==null||!MovingClear(b,safe))continue;
      double cost=Difficulty(b,safe)+.001*safe.angle;
      if(pick!=null&&pick.angle<=15&&safe.angle>=32&&pick.hole%3==safe.hole%3&&pick.hole%3!=1&&
         (obj-pick.aim).len()<(obj-safe.aim).len())continue;
      if(cost+.08<risk&&cost<1.30){pick=safe;risk=cost;}
      break;
     }
    }
   }
   return Attempt(b,pick??plan,error);
  }
  if(!route.adjust||j==0||j+1==route.shots.Count||plan.Special||plan.Bank||
      plan.moved.Count!=0||(b[0]-route.shots[j-1].path.Last()).len()<5)
   return Attempt(b,plan,error);
  V goal=plan.path.Last(),axis=(route.shots[j+1].ghost-goal).unit();
  Shot choice=plan;
  double best=double.MaxValue;
  foreach(var change in corrections){
   var trial=Attempt(b,plan,change,true);
   if(trial==null||trial.moved.Count!=0)continue;
   V delta=trial.path.Last()-goal;
   double score=delta.len()+1.5*(delta-axis*delta.dot(axis)).len()+Math.Abs(change.power)+16*Math.Abs(change.vertical);
   if(route.policy!=0){
    Shot next=route.shots[j+1];
    V ray=next.ghost-trial.path.Last();
    double across=(delta-axis*delta.dot(axis)).len();
    double effort=Math.Abs(change.power)+16*Math.Abs(change.vertical);
    score=delta.len()+(route.policy==1?.25:route.policy==2?3:1)*across+.3*effort;
    if(route.policy>=2&&!next.Special){
     if(ray.unit().dot(next.normal)<CutLimit||!Clear(After(b,trial),next.ball,trial.path.Last(),next.ghost))score+=1500;
     else score+=45*(1-ray.unit().dot(next.normal));
    }
   }
   if(score<best){best=score;choice=trial;}
   if(best<9)break;
  }
  return Attempt(b,choice,error);
 }
 static readonly ErrorSample[] corrections={new ErrorSample(),new ErrorSample{power=-3},new ErrorSample{power=3},
  new ErrorSample{vertical=-.2},new ErrorSample{vertical=.2},new ErrorSample{power=-8},new ErrorSample{power=8}};
 static Route Feedback(Dictionary<int,V> start,Route r){
  if(r.adjust||r.shots.Count<3||r.shots.Last().ball!=8||r.success>=Trials*.98)return r;
  var copy=new Route{adjust=true,shots=r.shots,balls=r.balls,cost=r.cost};
  Evaluate(start,copy,true);
  Route best=copy.stable==copy.shots.Count&&(r.stable<r.shots.Count||copy.success>r.success)?copy:r;
  int learned=LearnedPolicy;
  if(learned!=0){
   var tuned=new Route{adjust=true,policy=learned,shots=r.shots,balls=r.balls,cost=r.cost};
   Evaluate(start,tuned,true);
   if(tuned.stable==tuned.shots.Count&&(best.stable<best.shots.Count||tuned.success>best.success))best=tuned;
  }
  return best;
 }
 public static void Evaluate(Dictionary<int,V> start,Route route,bool check=false,int attempts=Trials){
  route.success=route.samples=route.potted=0;
  route.stable=0;route.stopReason=null;
  if(route.shots.Count==0)return;
  Array.Clear(route.through,0,8);Array.Clear(route.opened,0,8);
  var tests=check?validation:errors;
  if(!route.adjust&&prefixes!=null&&prefixes.start==start&&route.shots.Count>1)SimulateShared(route,check,attempts);
  else for(int i=0;i<attempts;i++){
   var b=start;
   for(int j=0;j<route.shots.Count;j++){
    Shot shot=Execute(b,route,j,tests[i,j]);
    if(shot==null)break;
    route.potted++;route.through[j]++;
    if(shot.ball==8){route.success++;break;}
    var after=After(b,shot);
    int target=route.shots[j].freed;
    if(target>0&&Freed(b,after,shot,1<<target)>0)route.opened[j]++;
    b=after;
   }
  }
  route.samples=attempts;
  var table=start;
  for(int j=0;j<route.shots.Count;j++){
   int entered=j==0?attempts:route.through[j-1];
   var shot=route.shots[j];
   if(entered*Trials<40*attempts){route.stopReason="后续有效样本不足";break;}
   if(Difficulty(table,shot)>1.30){route.stopReason="进球容错太小";break;}
   if(route.through[j]<.65*entered){
    route.stopReason=j>0&&!route.shots[j-1].Special&&route.shots[j-1].moved.Count>0?"K 球后落位不稳":"下一杆通过率偏低";break;
   }
   route.stable++;table=After(table,shot);
  }
 }
 // Recalculate downstream contact points and K positions after changing
 // the stroke. Preserve the chosen pocket, rail and intentional breakouts.
 static Route Variant(Dictionary<int,V> start,Route route,int index,int extra,double vertical,double lateral){
  var candidate=new Route{balls=start};
  foreach(var planned in route.shots){
   int i=candidate.shots.Count;
   var b=candidate.balls;
   Shot shot=planned;
   if(i>=index){
    double spin=planned.spin+(i==index?vertical:0),side=planned.side+(i==index?lateral:0);
    int power=planned.power+(i==index?extra:0);
    if(power<1||power>100||spin*spin+side*side>8)return null;
    var e=planned.entry;
    if(!planned.Special){
    V obj=b[planned.ball];
    if((obj-planned.normal*(2*R)-planned.ghost).len()>.001){
     e=e.Bank?BankEntry(obj,planned.hole,e.rail):FindEntry(obj,planned.hole);
     if(e==null)return null;
    }
    V n=(e.First-obj).unit(),g=obj-n*(2*R),u=(g-b[0]).unit();
    double length=(g-b[0]).len();
    if(!OnCloth(g)||length<1||u.dot(n)<CutLimit||!Clear(b,planned.ball,b[0],g)||!Clear(b,planned.ball,obj,e.First)||Sweep(b[0],u,length).distance<length-.001)return null;
    }
    shot=TryShot(b,planned.ball,planned.hole,spin,side,power,e);
    if(shot==null||!shot.moved.Keys.OrderBy(k=>k).SequenceEqual(planned.moved.Keys.OrderBy(k=>k)))return null;
   }
   candidate.balls=After(b,shot);
   if(i>=index&&planned.freed!=0){
    shot.freed=Freed(b,candidate.balls,shot,1<<planned.freed);
    if(shot.freed==0)return null;
   }
   candidate.shots.Add(shot);
  }
  candidate.cost=route.cost;
  return candidate;
 }
 static Route Refine(Dictionary<int,V> start,Route best){
  if(best.samples==0||best.shots.Any(s=>s.Special))return best;
  for(int i=0;i<best.shots.Count;i++){
   Route basis=best;
   int changes=basis.shots[i].rails==0?4:6;
   for(int j=0;j<changes;j++){
    int sign=j%2==0?-1:1;
    var r=Variant(start,basis,i,j<2?sign*2:0,j==2||j==3?sign*.16:0,j>=4?sign*.16:0);
    if(r==null)continue;
    Evaluate(start,r);
    if(r.stable>best.stable||r.stable==best.stable&&(r.success>best.success||r.success==best.success&&r.potted>best.potted))best=r;
   }
  }
  return best;
 }
 public static Route Limit(Dictionary<int,V> start,Route route,int keep=0){
  int count=Math.Max(route.stable,keep);
  if(count>=route.shots.Count)return route;
  var result=new Route{balls=start,shots=route.shots.Take(count).ToList(),stable=route.stable,
   cost=route.cost,samples=route.samples,stopReason=route.stopReason,through=route.through,opened=route.opened};
  foreach(var s in result.shots)result.balls=After(result.balls,s);
  return result;
 }
 static string Signature(Route r){
  return string.Join(",",r.shots.Select(s=>s.ball+"/"+s.hole+"/"+s.entry.rail+"/"+s.freed+"/"+s.style+"/"+s.entry.other));
 }
 static int Reached(Route r){return r.stable>0?r.through[r.stable-1]:0;}
 static double Priority(Route r){
  int n=Reached(r);
  if(r.stable==0||r.shots[r.stable-1].ball==8)return n;
  if(r.continuation>=0)n=(int)Math.Round(n*(.55+.45*r.continuation));
  // Among safe partial lines, prefer one that repeatedly frees a blocked ball.
  for(int i=0;i<r.stable;i++){
   if(r.shots[i].freed!=0)return n+0.45*r.opened[i]*Trials/(i==0?Trials:r.through[i-1]);
  }
  return n;
 }
 static List<Route> Rank(Dictionary<int,V> start,List<Route> beam,List<Route> backup,bool firstBank,bool optimize=false){
  if(beam[0].shots.Count==0)return beam;
  var candidates=beam.Concat(backup).ToList();
  foreach(var r in candidates)Evaluate(start,r);
  var best=candidates.OrderByDescending(r=>r.stable).ThenByDescending(r=>Priority(r)).ThenBy(r=>r.cost).ToList();
  var finalists=best.Take(12).Concat(best.GroupBy(Signature).Take(8).Select(group=>group.First())).Distinct().ToList();
  finalists.AddRange(best.Where(r=>r.stable>0&&r.shots[0].freed>0&&r.opened[0]>=.65*r.through[0])
   .GroupBy(r=>r.shots[0]).Select(g=>g.First()).Take(8));
  finalists.AddRange(best.Take(3).Select(r=>Refine(start,r)).ToList());
  if(optimize||candidates.Any(r=>r.shots[0].Special)){
   var near=candidates.Where(r=>r.shots.Last().ball==8&&(optimize||r.shots[0].Special))
    .OrderByDescending(r=>r.success).GroupBy(r=>string.Join("/",r.shots.Take(r.shots.Count-1).Select(s=>s.ball+"-"+s.hole+"-"+s.power)))
    .Select(group=>group.First()).Take(3);
   foreach(var line in near)finalists.Add(Polish(start,line));
  }
  if(optimize&&start.Count>4&&!best.Any(r=>r.shots.Last().ball==8&&r.stable==r.shots.Count)){
   var close=candidates.Where(r=>r.stable>=1&&r.stable<r.shots.Count&&r.stable>=best[0].stable-1&&r.through[r.stable]>.30*r.through[r.stable-1])
    .OrderByDescending(r=>r.stable).ThenByDescending(r=>r.through[r.stable]/(double)r.through[r.stable-1])
    .GroupBy(r=>string.Join(",",r.shots.Take(r.stable+1).Select(s=>s.ball+"/"+s.hole)))
    .Select(g=>g.First()).Take(4).ToList();
   foreach(var route in close)finalists.Add(RepairLeave(start,route));
  }
  // Selection uses the search samples. Publish only after fresh independent trials.
  foreach(var r in finalists.Distinct())Evaluate(start,r,true);
  if(!firstBank&&!finalists.Any(r=>r.success>0&&r.stable==r.shots.Count)){
   var near=finalists.Where(r=>r.success>0&&r.stable>=2).OrderByDescending(r=>r.success).FirstOrDefault();
   if(near!=null)finalists.Add(Feedback(start,near));
  }
  var result=finalists.Distinct().Where(r=>r.stable>0).Select(r=>Limit(start,r)).Select(r=>AssessLeave(start,r))
   .OrderByDescending(RouteValue).ThenByDescending(DecisionScore).ThenByDescending(r=>r.success>0?Robustness(r):0).ThenBy(r=>r.cost)
   .GroupBy(Signature).Select(group=>group.First()).Take(3).ToList();
  foreach(var r in result)if(r.shots.Last().ball!=8&&r.stopReason==null)
   r.stopReason=!r.shots.Last().Special&&r.shots.Last().moved.Count>0?"K 球后需确认落位":"未找到可靠的下一杆";
  if(result.Count>0)return result;
  var fallback=Limit(start,finalists[0],firstBank?1:0);
  fallback.practice=firstBank;
  return new List<Route>{fallback};
 }
}


