using System;
using System.Linq;
using System.Collections.Generic;

struct V : IEquatable<V> {
 public bool Equals(V other){return x.Equals(other.x)&&y.Equals(other.y);}
 public override bool Equals(object other){return other is V&&Equals((V)other);}
 public override int GetHashCode(){return unchecked(x.GetHashCode()*397^y.GetHashCode());}
 public double x,y;
 public V(double a,double b){x=a;y=b;}
 public static V operator +(V a,V b){return new V(a.x+b.x,a.y+b.y);}
 public static V operator -(V a,V b){return new V(a.x-b.x,a.y-b.y);}
 public static V operator *(V a,double b){return new V(a.x*b,a.y*b);}
 public double dot(V b){return x*b.x+y*b.y;}
 public double len(){return Math.Sqrt(dot(this));}
 public V unit(){return this*(1/Math.Max(.000001,len()));}
}
class Shot {
 public Dictionary<int,V> pendingTable;
 public bool Verified(){
  if(pendingTable==null)return true;
  if(!Engine.MovingClear(pendingTable,this))return false;
  pendingTable=null;
  return true;
 }
 public Film live;
 public int ball,hole,power,rails,freed; public double spin,side;
 public Dictionary<int,List<V>> moved=new Dictionary<int,List<V>>();
 public string Force {get{return power<40?"小力":power<65?"中力":"大力";}}
 public string English {get{return Math.Abs(side)<.001?"无塞":(Math.Abs(side)>=1.5?"强":"")+(side<0?"左塞":"右塞");}}
 public double angle,cost;
 public double bankTime,dropTime,rebound; public Engine.Entry entry;
 public List<V> objectPath;
 public V landing;
 public double height,aimError,railError;
 public Kind style {get{return entry==null?Kind.Standard:entry.style;}}
 public bool Special {get{return style!=Kind.Standard;}}
 public string Label {get{return style==Kind.Combo?"传":style==Kind.Kiss?"借":style==Kind.Jump?"跳":Bank?"翻":"";}}
 public string Hint {get{
  if(style==Kind.Combo)return "先碰 "+entry.other+" 号，传进 "+ball+" 号  ·  粉圈为 "+entry.other+" 号停位";
  if(style==Kind.Kiss)return ball+" 号擦碰 "+entry.other+" 号后入袋  ·  粉圈为 "+entry.other+" 号停位";
  return "起跳角 "+entry.setting+"°  ·  腾空约 "+Math.Round(height)+" mm  ·  蓝圈为落点";
 }}
 public string Description {get{
  if(live!=null)return "拼球 · 先打 "+ball+" 号";
  if(style==Kind.Combo)return entry.other+" 传 "+ball+" → "+Engine.names[hole];
  if(style==Kind.Kiss)return ball+" 借 "+entry.other+" → "+Engine.names[hole];
  return (style==Kind.Jump?"跳打 ":"")+ball+" 号球  →  "+Destination;
 }}
 public bool Bank {get{return entry!=null&&entry.Bank;}}
 public string Destination {get{return (Bank?Engine.RailNames[entry.rail]+"翻进":"")+Engine.names[hole];}}
 public V ghost,normal,mark,aim; public double margin; public double impact,ratio,initial,rolling=double.NaN,at20=double.NaN;
 public List<V> path;
 public string Stroke {get{return Math.Abs(spin)<.001?"中杆":spin<0?(spin<=-1.5?"低杆":"中低"):(spin>=1.5?"高杆":"中高");}}
}
class Route {
 public int success,samples,potted,stable;
 public int[] through=new int[8],opened=new int[8];
 public string stopReason;
 public double continuation=-1;
 public double trappedPenalty;
 public bool practice,studyFailed,adjust;
 public int policy;
 public Route NoFinish(){var copy=(Route)MemberwiseClone();copy.studyFailed=true;return copy;}
 public Dictionary<int,V> balls;
 public List<Shot> shots=new List<Shot>();
 public double cost;
}
partial class Engine {
 // Coordinates in mm. Constant rolling resistance and approximate residual spin at impact.
 public const double W=2540,H=1270,R=28.575;
 public static V[] pockets { get {return new[]{new V(0,0),new V(W/2,0),new V(W,0),new V(0,H),new V(W/2,H),new V(W,H)};} }
 public static string[] names={"左上底袋","上中袋","右上底袋","左下底袋","下中袋","右下底袋"};
 public static bool Inside(V p){return p.x>=R&&p.x<=W-R&&p.y>=R&&p.y<=H-R;}
 public static double Gap(V a,V b,V p){
  V d=b-a;
  return (p-(a+d*Math.Min(1,Math.Max(0,(p-a).dot(d)/Math.Max(.001,d.dot(d)))))).len();
 }
 static bool Clear(Dictionary<int,V> balls,int id,V a,V b){
  foreach(var k in balls)if(k.Key!=0&&k.Key!=id&&Gap(a,b,k.Value)<2*R+2)return false;
  return true;
 }
 public static Dictionary<int,V> After(Dictionary<int,V> balls,Shot s){
  var b=new Dictionary<int,V>(balls);
  b.Remove(s.ball);b[0]=s.path.Last();
  foreach(var k in s.moved)b[k.Key]=k.Value.Last();
  return b;
 }
 // mm, seconds. q is the horizontal rolling-equivalent spin velocity R*omega.
 // Solid sphere I=2mR^2/5. Slip v-q decays at 3.5 times the sliding deceleration.
 internal static double MaxStep=.016; const double Slide=.20*9810, Roll=.018*9810, Transfer=.97;
 public static double Launch(int power){return 40.0*power;}
 static double Travel(double v,double q,double distance,out double spin){
  double acc=Math.Sign(q-v)*Slide;
  double time=Math.Abs(v-q)/(3.5*Slide);
  double length=(v+.5*acc*time)*time;
  if(distance<length){
   time=2*distance/(v+Math.Sqrt(Math.Max(0,v*v+2*acc*distance)));
   spin=q-2.5*acc*time;
   return v+acc*time;
  }
  v+=acc*time;
  spin=Math.Sqrt(Math.Max(0,v*v-2*Roll*(distance-length)));
  return spin;
 }
 public static double Separation(V v,V n){
  if(v.len()<1)return double.NaN;
  return Math.Acos(Math.Max(-1,Math.Min(1,v.unit().dot(n))))*180/Math.PI;
 }
 static V CushionVelocity(V vel,V inward,double english){
  V tangent=new V(-inward.y,inward.x);
  return inward*(-BankNormal*vel.dot(inward))+tangent*(BankTangent*vel.dot(tangent)-english*Math.Min(vel.len(),850)*.27);
 }
 static bool Trace(Dictionary<int,V> balls,Shot s,int id,V a,V vel,V q,double english,Film film=null,double clock=0,int goal=-1){
  var path=new List<V>{a};
  if(goal>=0)s.objectPath=path;else if(id==0)s.path=path;else s.moved.Add(id,path);
  bool free=id==0;
  double traveled=0;
  for(int i=0;i<Math.Ceiling(4/MaxStep)+12;i++){
   V slip=vel-q;
   bool sliding=slip.len()>.001;
   if(!sliding&&free&&double.IsNaN(s.rolling))s.rolling=Separation(vel,s.normal);
   double dt=sliding?Math.Min(MaxStep,slip.len()/(3.5*Slide)):vel.len()/Roll;
   V acc=sliding?slip.unit()*(-Slide):vel.unit()*(-Roll);
   V deltaMove=(vel+acc*(.5*dt))*dt;
   double remaining=deltaMove.len();
   V d=deltaMove.unit();
   var wall=Sweep(a,d,remaining);double dist=wall.distance;
   int hit=-1;
   foreach(var k in balls){
    if(k.Key==0||k.Key==s.ball||s.moved.Count!=0&&s.moved.ContainsKey(k.Key))continue;
    V delta=k.Value-a;
    double along=delta.dot(d);
    if(along<=0||along>dist+D)continue;
    double disc=4*R*R-delta.dot(delta)+along*along;
    if(disc<=0)continue;
    double t=Math.Max(0,along-Math.Sqrt(disc));
    if(t<dist){dist=t;hit=k.Key;}
   }
   V b=a+d*dist;
   if(hit<0&&wall.hole>=0&&wall.hole!=goal)return false;
   path.Add(b);
   if(free&&traveled<200&&traveled+dist>=200){
    double part=(200-traveled)/dist; s.mark=a+d*(200-traveled);
    s.at20=Separation(sliding?vel+acc*(dt*part):vel,s.normal);
   }
   traveled+=dist;
   bool eventNow=dist<remaining;
   if(eventNow)dt*=sliding?dist/remaining:1-Math.Sqrt(1-dist/remaining);
   if(s.Bank&&Recollision(s,a,vel,acc,clock,dt))return false; if(film!=null)film.Segment(id,clock,a,vel,acc,dt,b,q,sliding?acc*(-2.5):acc);
   clock+=dt;
   if(goal>=0&&hit<0&&wall.hole==goal){
    if((vel+acc*dt).len()<120)return false;
    if(film!=null){film.sunk[id]=clock;film.Sound(clock,3,(vel+acc*dt).len());}
    return true;
   }
   vel=vel+acc*dt;
   q=sliding?q-acc*(2.5*dt):vel;
   if(english!=0)english*=Math.Exp(-dist/1600);
   a=b;
   if(!eventNow){
    if(!sliding)return goal<0;
    continue;
   }
   if(goal>=0||s.Special&&hit>=0)return false; free=false;
   if(hit>=0){
    if(s.moved.Count>=3)return false;
    V normal=(balls[hit]-b).unit(),transfer=normal*(Transfer*Math.Max(0,vel.dot(normal)));
    if(film!=null)film.Sound(clock,1,transfer.len());
    if(!Trace(balls,s,hit,balls[hit],transfer,new V(),0,film,clock))return false;
    vel=vel-transfer;
    english*=.72;
   }else{
    V inward=wall.normal;
    if(film!=null)film.Sound(clock,2,Math.Abs(vel.dot(inward)));
    vel=CushionVelocity(vel,inward,english);
    q=q*.62;
    english*=.45;
    if(++s.rails>6)return false;
   }
  }
  return false;
 }
 public static Shot TryShot(Dictionary<int,V> balls,int id,int h,double spin,double side,int power,Entry entry=null,bool deferContact=false){
  if(entry!=null&&entry.style!=Kind.Standard)return Checked(balls,id,h,spin,side,power,entry);
  if(entry==null)entry=FindEntry(balls[id],h); if(entry==null)return null;
  V obj=balls[id],n=(entry.First-obj).unit(),g=obj-n*(2*R),u=(g-balls[0]).unit();
  double approach=(g-balls[0]).len(),run=(obj-entry.First).len()+(entry.aim-entry.First).len(),cut=u.dot(n);
  if(entry.Bank&&(!Clear(balls,id,obj,entry.bounce)||!Clear(balls,id,entry.bounce,entry.aim)))return null; double speed=Launch(power),q;
  double impact=Travel(speed,speed*spin*.60,approach,out q);
  double target=impact*cut*Transfer;
  if(target<=0||PocketSpeed(obj,entry,target)<120)return null;
  double angle=Math.Acos(Math.Min(cut,1))*180/Math.PI;
  var s=new Shot{entry=entry,aim=entry.aim,margin=entry.margin,ball=id,hole=h,spin=spin,side=side,power=power,angle=angle,ghost=g,normal=n,impact=impact,ratio=q/impact};
  V v=u*impact-n*target;
  if(entry.Bank)SetReturn(s,obj,target); s.initial=Separation(v,n);
  if(!Trace(balls,s,0,g,v,u*q,side*.5*Math.Exp(-approach/2800)))return null;
  V end=s.path.Last();
  if(s.moved.Count>0){
   var final=After(balls,s);
   foreach(int key in s.moved.Keys){
    foreach(var k in final)if(k.Key!=key&&(k.Value-final[key]).len()<2*R-.001)return null;
    if(Gap(obj,entry.First,final[key])<2*R||entry.Bank&&Gap(entry.bounce,entry.aim,final[key])<2*R)return null;
   }
   foreach(var k in final)if(k.Key!=0&&(k.Value-end).len()<2*R-.001)return null;
   if(!deferContact&&!MovingClear(balls,s))return null;
  }
  double edge=Math.Min(Math.Min(end.x,W-end.x),Math.Min(end.y,H-end.y));
  s.cost=approach/1700+run/1500+angle*angle/1450+speed/3500+Math.Abs(spin)*.10+Math.Abs(side)*.085+s.rails*.26+Math.Max(0,150-edge)/260+s.moved.Count*.32;
  s.cost+=Math.Max(0,1-entry.margin/14)*(.85+target/2100)+Math.Max(0,run/1100-1)*angle/75;
  s.cost+=CueDemand(approach,spin,side,power);
  if(entry.Bank)s.cost+=1.25+target/6000; return s;
 }
 static readonly int[] smallSides={-1,1},allSides={-1,1,-2,2};
 static IEnumerable<Shot> Options(Route r,bool stripe,bool onlyBank,Kind mode,bool first,int problems,Dictionary<Tuple<V,int>,List<Entry>> cache,bool explore=false,int precision=0,double maxRisk=1.30,bool deferContact=false,int required=0){
  var balls=r.balls;
  V cue=balls[0];
  breakToken.ThrowIfCancellationRequested();
  var ids=balls.Keys.Where(i=>i!=0&&i!=8&&(i>8)==stripe).ToList();
  if(ids.Count==0&&balls.ContainsKey(8))ids.Add(8);
  if(required>0)ids=new List<int>{required};
  bool hasDirect=false; if(mode==Kind.Standard)foreach(int id in ids)for(int h=0;h<6;h++)foreach(var entry in Lines(balls[id],h,onlyBank,cache)){
   V obj=balls[id],p=entry.First,n=(p-obj).unit(),g=obj-n*(2*R),u=(g-cue).unit();
   double cut=u.dot(n),approach=(cue-g).len();
   if(!OnCloth(g)||cut<CutLimit||approach<1||!Clear(balls,id,cue,g)||!Clear(balls,id,obj,p)||entry.Bank&&!Clear(balls,id,p,entry.aim))continue;
   if(Sweep(cue,u,approach).distance<approach-.001)continue;
   // Zero tip offset and soft speed minimise the scatter for this cut.
   if(!onlyBank&&Difficulty(balls,new Shot{ball=id,entry=entry,ghost=g,normal=n,aim=entry.aim,margin=entry.margin})>maxRisk)continue;
   foreach(double spin in StrokeHeights(precision)){
    int lo=1,hi=101;
    while(lo<hi){
     int mid=(lo+hi)/2;double dummy;
     double hit=Travel(Launch(mid),Launch(mid)*spin*.60,approach,out dummy);
     if(PocketSpeed(obj,entry,hit*cut*Transfer)>=240)hi=mid;else lo=mid+1;
    }
    foreach(int extra in StrokePowers(precision,explore,problems)){
     int power=lo+extra;
     if(power>100)break;
    var straight=TryShot(balls,id,h,spin,0,power,entry,deferContact);
    if(straight!=null){if(!entry.Bank&&Difficulty(balls,straight)<1)hasDirect=true;yield return straight;}
    if(straight!=null&&straight.rails==0)continue;
    foreach(int side in explore?smallSides:allSides){
     if(spin*spin+side*side>8)continue;
     var s=TryShot(balls,id,h,spin,side,power,entry,deferContact);
     if(s!=null&&s.rails>0)yield return s; }
    }
   }
  }
  // A singleton target list permits jumps and kisses but no wrong-first combinations.
  if(!onlyBank&&(first||!hasDirect))
   foreach(var s in Extras(balls,ids,mode,first))yield return s;
 } public static List<Route> Solve(Dictionary<int,V> start,bool stripe,bool requireK=false,bool firstBank=false,Kind mode=Kind.Standard){
  var routes=SolveCore(start,stripe,requireK,firstBank,mode);
  foreach(var route in routes){
   if(!firstBank&&mode==Kind.Standard)CheckLastPocket(start,route);
   var b=start;
   for(int i=0;i<route.shots.Count;i++){
    var s=route.shots[i];
    if(!s.Special&&!MovingClear(b,s)){
     route.shots=route.shots.Take(i).ToList();route.balls=b;
     route.stable=Math.Min(i,route.stable);route.success=0;
     route.stopReason="后续有二次碰撞，请按停位重算";
     break;
    }
    b=After(b,s);
   }
  }
  return routes.OrderByDescending(r=>!r.practice&&r.success>0).ThenByDescending(r=>r.success>0).ThenByDescending(r=>r.shots.Count>0).ToList();
 }
 static List<Route> SolveCore(Dictionary<int,V> start,bool stripe,bool requireK,bool firstBank,Kind mode){
  if(!requireK&&!firstBank&&mode==Kind.Standard&&start.ContainsKey(8)&&start.Keys.Any(k=>k!=0&&k!=8&&(k>8)==stripe))
   return ComparePlans(start,stripe);
  var saved=prefixes;
  prefixes=new PrefixStore(start);
  try{return Plan(start,stripe,requireK,firstBank,mode);}
  finally{prefixes=saved;}
 }
 static List<Route> Plan(Dictionary<int,V> start,bool stripe,bool requireK,bool firstBank,Kind mode,bool tactical=false){
  var cache=new Dictionary<Tuple<V,int>,List<Entry>>();
  var entries=new Dictionary<Tuple<V,int>,Entry>();
  var backup=new List<Route>(); var beam=new List<Route>{new Route{balls=start}};
  for(int i=0;i<8;i++){
   var next=new List<Route>();
   foreach(var r in beam){
    int problems=RailProblems(r.balls,stripe);
    foreach(var s in Options(r,stripe,firstBank&&i==0,i==0?mode:Kind.Standard,i==0,problems,cache,false,0,1.30,true)){
    if(!s.Special&&(s.moved.Count!=0||s.rails>0))s.pendingTable=r.balls;
    if(requireK&&i==0&&(s.moved.Count==0||s.Special))continue;
    double risk=Difficulty(r.balls,s);
    if(risk>1.30&&!((firstBank||mode!=Kind.Standard)&&i==0))continue;
    var b=After(r.balls,s);
    s.freed=s.Special?0:Freed(r.balls,b,s,problems);
    // Reserve early opportunities to free trapped balls. A complete
    // route must still survive execution errors in the final ranking.
    double value=s.freed>0?2.0/(1+.35*i):0;
    double reserve=s.Special?400:PocketSpeed(r.balls[s.ball],s.entry,s.impact*s.normal.dot((s.ghost-r.balls[0]).unit())*Transfer);
    double shortRisk=Math.Max(0,380-reserve)/700;
    double shape=tactical?CutCost(s)+s.rails*.18+Math.Abs(s.side)*.13:0;
    next.Add(new Route{balls=b,shots=new List<Shot>(r.shots){s},cost=r.cost+s.cost+shortRisk-value+Math.Min(4,risk*risk*1.6)+shape});
    }
   }
   if(next.Count==0)break; if(i>0)backup.AddRange(beam.OrderBy(r=>r.cost).Take(10));
   if(i==0)backup.AddRange(next.Where(r=>r.shots[0].Special).OrderBy(r=>r.cost).Take(10));
   if(i==0)backup.AddRange(next.Where(r=>r.shots[0].freed!=0).OrderBy(r=>r.cost).Where(r=>r.shots[0].Verified()).Take(16));
   var seen=new HashSet<string>();
   var unique=next.OrderBy(r=>r.cost).Where(r=>{
    if(!r.shots[i].Verified())return false;
    var p=r.balls[0];
    return seen.Add(string.Join(",",r.balls.Where(k=>k.Key!=0).Select(k=>k.Key+"@"+Math.Round(k.Value.x/80)+"."+Math.Round(k.Value.y/80)))+"-"+Math.Round(p.x/80)+"-"+Math.Round(p.y/80));
   });
   // Keep alternatives with different remaining groups and different cue zones.
   var visits=new Dictionary<int,int>();var zones=new Dictionary<int,int>();
   int width=tactical?36:start.Count>10?84:40;
   var screened=unique.Take(width*10).ToList();
   if(screened.Count==0)break;
   beam=screened.OrderBy(r=>{
    int mask=0;
    foreach(int key in r.balls.Keys)mask|=1<<key;
    int count;visits.TryGetValue(mask,out count);visits[mask]=count+1;
        V cue=r.balls[0];
    int zone=mask*128+(int)(cue.x/360)*10+(int)(cue.y/330);
    int local;zones.TryGetValue(zone,out local);zones[zone]=local+1;
    return r.cost+count*.10+local*.45+(tactical?1.25*ShapeCost(r,stripe,entries):0);
   }).Take(width).ToList();
  }
  var result=Rank(start,beam,backup,firstBank||mode!=Kind.Standard);
  if(tactical)return result;
  if(!requireK&&!firstBank&&start.ContainsKey(8)&&start.Keys.Any(id=>id>0&&id!=8&&(id>8)==stripe)&&result[0].success<Trials*.93){
   var extra=Explore(start,stripe,cache,mode);
   if(extra.Count>0)result=result.Where(r=>r.stable>0).Concat(extra).OrderByDescending(RouteValue).ThenByDescending(r=>Priority(r))
     .ThenByDescending(r=>r.success>0?Robustness(r):0).ThenBy(r=>r.cost).GroupBy(Signature).Select(group=>group.First()).Take(3).ToList();
  }
  return result;
 }
}




