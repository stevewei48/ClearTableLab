using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

// The lab owns a snapshot. Trials never resolve a turn on the live match.
sealed class PositionCase {
 public readonly Dictionary<int,V> table;
 public readonly bool eight,classic;
 public readonly int group,level,ball,hole;
 public readonly V dir;
 public readonly StrokeSetting original;
 public readonly double distance,cut;
 public readonly int[] choices;
 public readonly int suggested;
 public PositionCase(Dictionary<int,V> start,V direction,StrokeSetting stroke,bool isEight,int colour,int accuracy,
                     int target=0,int pocket=-1,int next=0,bool legacy=false){
  table=new Dictionary<int,V>(start);dir=direction.unit();original=stroke;
  eight=isEight;group=colour;level=accuracy;classic=legacy;
  var f=Engine.PositionRoll(this,stroke);
  var d=Match();
  var legal=d.Targets(table,0);
  // Preserve a combination when the ball that goes in differs from the first contact.
  int potted=f.sunk.OrderBy(k=>k.Value).Select(k=>k.Key)
    .FirstOrDefault(i=>i!=0&&(!eight||legal.Contains(i)));
  ball=target!=0?target:potted!=0?potted:legal.Contains(f.firstHit)?f.firstHit:0;
  hole=pocket>=0?pocket:ball>0?f.pocketCode[ball]-1:-1;
  int id=f.firstHit;
  if(id==0){distance=800;cut=double.NaN;}
  else{
   V touch=f.Frame(f.hitTime)[0];
   distance=(touch-table[0]).len();
   cut=f.cueRails==0?Engine.Separation(dir*100,(table[id]-touch).unit()):double.NaN;
  }
  var expected=new Dictionary<int,V>(table);
  if(ball>0)expected.Remove(ball);
  if(eight&&group<0&&ball>0)d.group=NineDuel.Colour(ball);
  choices=ball==0||ball==(eight?8:9)?new int[0]:d.Targets(expected,0).Where(expected.ContainsKey).ToArray();
  if(choices.Contains(next))suggested=next;
  else if(choices.Length==1)suggested=choices[0];
 }
 public NineDuel Match(){
  return new NineDuel{human=true,level=level,group=group,eight=eight,table=table,player=0,rack=1,stroke=1};
 }
}
struct StrokeSetting {
 public int power;
 public V tip;
 public StrokeSetting(int p,V t){power=Math.Max(1,Math.Min(100,p));tip=t;}
 public string Label {get{var s=new Shot{side=tip.x,spin=tip.y};return s.Stroke+(Math.Abs(tip.x)<.001?"":" · "+s.English);}}
}
struct LeaveOutcome {
 public V stop;
 public bool potted,kept,scratch,foul,won,invalid;
 public int next,hole,rails;
 public double cut,distance;
 public string Explain {
  get{
   if(invalid)return "球位异常";
   if(scratch)return "母球落袋";
   if(foul)return "本杆犯规";
   if(!potted)return "未按目标进球";
   if(won)return "本杆获胜";
   if(!kept)return "没留下合适直攻线";
   return "接 "+next+" 号"+Engine.names[hole]+" · "+Math.Round(cut)+"°";
  }
 }
}
sealed class PositionRun {
 public StrokeSetting setting;
 public Film film;
 public LeaveOutcome ideal;
 public LeaveOutcome[] results;
 public int pots,kept,scratches,fouls,invalid;
 public int lowPower,highPower;
 public double radius=double.NaN;
 public int Size {get{return results.Length;}}
 public string RadiusText {get{return double.IsNaN(radius)?"—":(radius/10).ToString("0.0")+" cm";}}
 public void Summarize(){
  var points=new List<V>();
  pots=kept=scratches=fouls=invalid=0;radius=double.NaN;
  foreach(var r in results){
   if(r.invalid)invalid++;
   if(r.kept)kept++;
   if(r.scratch)scratches++;
   if(r.foul)fouls++;
   if(r.potted){pots++;points.Add(r.stop);}
  }
  if(points.Count<10)return;
  var center=new V(points.Average(v=>v.x),points.Average(v=>v.y));
  radius=points.Select(v=>(v-center).len()).OrderBy(r=>r).ElementAt((int)Math.Ceiling(.8*pots)-1);
 }
}
sealed class PositionPair {
 public PositionRun a,b;
 public int onlyA,onlyB;
 public int Advantage {get{return onlyB-onlyA;}}
 public int Preferred {
  get{
   if(a.invalid+b.invalid>0)return 0;
   // With paired strokes only discordant outcomes count. Avoid bold
   // recommendations from a handful of differently classified shots.
   return Math.Abs(Advantage)>=Math.Max(6,2*Math.Sqrt(onlyA+onlyB))?Math.Sign(Advantage):0;
  }
 }
 public PositionPair(PositionRun one,PositionRun two){
  a=one;b=two;
  for(int k=0;k<a.Size;k++){
   if(a.results[k].kept&&!b.results[k].kept)onlyA++;
   if(!a.results[k].kept&&b.results[k].kept)onlyB++;
  }
 }
}

partial class Engine {
 // One independent draw per component, reused by both variants and
 // independent of the smaller sample used to search for alternatives.
 struct StrokeNoise {public double aim,power,side,spin;}
 static StrokeNoise[] LabNoise(int seed,int count){
  var rng=new Random(seed);var samples=new StrokeNoise[count];
  for(int i=0;i<count;i++)samples[i]=new StrokeNoise{aim=Gaussian(rng),power=Gaussian(rng),side=Gaussian(rng),spin=Gaussian(rng)};
  return samples;
 }
 static readonly StrokeNoise[] labTrials=LabNoise(82177,Trials),labPilot=LabNoise(12097,16);
 internal static Film PositionRoll(PositionCase c,StrokeSetting s,bool endOnly=false){
  return FreeRoll(c.table,c.dir,Launch(s.power),s.tip.y*(.60/.38),s.tip.x,false,null,endOnly,!c.classic);
 }
 // 0 regular, 1 power only, 2 less consistent pace, 3 unreliable draw, 4 unreliable sidespin.
 static Film PerturbedRoll(PositionCase c,StrokeSetting s,int profile,StrokeNoise noise){
  double length=Math.Max(40,c.distance);
  V tip=s.tip,dir=c.dir;
  double pace=profile==2?4:2;
  if(profile!=1){
   double draw=profile==3?Math.Min(1,Math.Max(0,-tip.y)/1.5):0;
   double side=profile==4?Math.Min(1,Math.Abs(tip.x)/1.5):0;
   double demand=CueDemand(length,tip.y,tip.x,s.power);
   double spread=Spread(c.table,dir,length,new Shot{spin=tip.y,side=tip.x,power=s.power});
   double angular=noise.aim*spread*(1+.45*draw+.55*side)/length;
   dir=(dir+new V(-dir.y,dir.x)*angular).unit();
   tip.x+=noise.side*.12*(1+1.25*side+.4*demand);
   tip.y+=noise.spin*.12*(1+1.25*draw+.4*demand);
   if(tip.len()>Math.Sqrt(8))tip=tip.unit()*Math.Sqrt(8);
   pace*=1+.32*demand+.3*draw;
  }
  double power=Math.Max(1,Math.Min(100,s.power+pace*noise.power));
  return FreeRoll(c.table,dir,Launch(1)*power,tip.y*(.60/.38),tip.x,false,null,true,!c.classic);
 }
 internal static LeaveOutcome PositionResult(PositionCase c,Film f,int next){
  var r=new LeaveOutcome{rails=f.positionRails,scratch=f.sunk.ContainsKey(0)};
  var d=c.Match();
  d.Resolve(new DuelStroke{film=f});
  if(!(f.duration>0&&f.duration<61)||d.table.Values.Any(v=>!OnCloth(v)||double.IsNaN(v.x)||double.IsNaN(v.y))){
   r.invalid=true;return r;
  }
  r.foul=d.wasFoul||d.over&&d.wins[0]==0;
  if(r.foul||d.player!=0)return r;
  if(c.ball>0&&(!f.sunk.ContainsKey(c.ball)||c.hole>=0&&f.pocketCode[c.ball]!=c.hole+1))return r;
  r.potted=true;r.stop=d.table[0];
  if(d.over){r.kept=r.won=true;return r;}
  int[] eligible=d.Targets(d.table,0);
  if(next>0){
   if(!eligible.Contains(next))return r;
   eligible=new[]{next};
  }
  var lane=DirectLooks(d.table,eligible,Math.Sqrt(.5)-1e-9).FirstOrDefault();
  if(lane==null)return r;
  r.next=lane.Item1;r.hole=lane.Item2;
  V obj=d.table[r.next],n=(FindEntry(obj,r.hole).aim-obj).unit();
  V approach=obj-n*D-r.stop;
  r.cut=Separation(approach,n);r.distance=approach.len();
  r.kept=true;return r;
 }
 internal static PositionRun Nominal(PositionCase c,StrokeSetting s,int next){
  var f=PositionRoll(c,s);
  return new PositionRun{setting=s,film=f,ideal=PositionResult(c,f,next)};
 }
 // The map is for the highlighted ball after the ideal stroke. Test
 // every direct pocket for it, including other viable pockets near a cut.
 internal static bool[,] PositionMap(Dictionary<int,V> b,int id){
  const int x0=105,y0=52;
  var map=new bool[x0*2+1,y0*2+1];
  if(id<=0||!b.ContainsKey(id))return map;
  V obj=b[id];
  for(int h=0;h<6;h++){
   var e=FindEntry(obj,h);
   if(e==null||!Clear(b,id,obj,e.aim))continue;
   V n=(e.aim-obj).unit(),ghost=obj-n*D;
   if(!OnCloth(ghost))continue;
   for(int y=-y0;y<=y0;y++)for(int x=-x0;x<=x0;x++){
    if(map[x+x0,y+y0])continue;
    V p=new V(W*.5+x*Cell,H*.5+y*Cell),line=ghost-p;
    if(line.dot(n)<=0||2*line.dot(n)*line.dot(n)<line.dot(line)||!Inside(p))continue;
    if(Clear(b,id,p,ghost)&&Sweep(p,line.unit(),line.len()).distance>=line.len()-.01)
     map[x+x0,y+y0]=true;
   }
  }
  return map;
 }
 static T WithLabSettings<T>(PositionCase c,CancellationToken token,Func<T> calculation){
  var old=breakToken;int level=AimLevel;
  try{breakToken=token;AimLevel=c.level;token.ThrowIfCancellationRequested();return calculation();}
  finally{breakToken=old;AimLevel=level;}
 }
 // Contiguous power window about the nominal stroke. Do not bridge a
 // failed step or count shots which switch pockets or rail routes.
 static void PowerWindow(PositionCase c,PositionRun run,CancellationToken token){
  var ideal=run.ideal;
  if(!ideal.kept)return;
  var s=run.setting;
  run.lowPower=run.highPower=s.power;
  for(int d=-1;d<=1;d+=2){
   for(int p=s.power+d;p>=1&&p<=100;p+=d){
    token.ThrowIfCancellationRequested();
    var f=PositionRoll(c,new StrokeSetting(p,s.tip),true);
    if(f.firstHit!=run.film.firstHit||f.cueRails!=run.film.cueRails||f.positionRails!=ideal.rails)break;
    if(c.ball>0&&f.pocketCode[c.ball]!=run.film.pocketCode[c.ball])break;
    var r=PositionResult(c,f,ideal.next);
    if(!r.kept||r.won!=ideal.won||r.next!=ideal.next||r.hole!=ideal.hole)break;
    if(d<0)run.lowPower=p;else run.highPower=p;
   }
  }
 }
 internal static PositionRun PositionTrials(PositionCase c,StrokeSetting s,int profile,int next,CancellationToken token,bool pilot=false){
  return WithLabSettings(c,token,()=>{
   var run=Nominal(c,s,next);
   var noise=pilot?labPilot:labTrials;
   var samples=run.results=new LeaveOutcome[noise.Length];
   var options=new ParallelOptions{CancellationToken=token,MaxDegreeOfParallelism=Math.Min(3,Math.Max(1,Environment.ProcessorCount-1))};
   Parallel.For(0,noise.Length,options,i=>{
    samples[i]=WithLabSettings(c,token,()=>PositionResult(c,PerturbedRoll(c,s,profile,noise[i]),next));
   });
   run.Summarize();
   if(!pilot)PowerWindow(c,run,token);
   return run;
  });
 }
 // Require the alternate to change the actual number of cue rails and
 // still pot the same ball, into the same pocket when one is specified.
 internal static StrokeSetting? OtherRail(PositionCase c,StrokeSetting a,bool locked,int profile,int next,CancellationToken token){
  return WithLabSettings<StrokeSetting?>(c,token,()=>{
   int desired=PositionRoll(c,a).positionRails==0?1:0;
   var tips=new List<V>{a.tip};
   if(!locked)tips.AddRange(new[]{new V(),new V(0,-1),new V(0,1),new V(0,-1.65),new V(0,1.65),new V(-1,0),new V(1,0)});
   var pool=new List<Tuple<double,StrokeSetting>>();
   foreach(V tip in tips.Distinct()){
    var powers=Enumerable.Range(0,20).Select(i=>14+4*i).Concat(new[]{a.power-2,a.power,a.power+2});
    foreach(int power in powers.Distinct()){
     token.ThrowIfCancellationRequested();
     if(power<1||power>100)continue;
     var s=new StrokeSetting(power,tip);
     var f=PositionRoll(c,s,true);
     if(f.positionRails!=desired||f.sunk.Count==0)continue;
     var outcome=PositionResult(c,f,next);
     if(!outcome.potted)continue;
     double cost=(outcome.kept?0:5)+outcome.cut/45+outcome.distance/2000+.12*tip.len()+.003*power;
     pool.Add(Tuple.Create(cost,s));
    }
   }
   StrokeSetting? best=null;double high=double.NegativeInfinity;
   foreach(var pick in pool.OrderBy(x=>x.Item1).Take(5)){
    var run=PositionTrials(c,pick.Item2,profile,next,token,true);
    double score=run.kept+.18*run.pots-.12*run.fouls-.4*pick.Item1;
    if(score>high){high=score;best=pick.Item2;}
   }
   return best;
  });
 }
}
