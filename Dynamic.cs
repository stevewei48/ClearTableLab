using System;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
partial class Engine {
 internal class RackRun {
  public Route line=new Route();
  public bool group,missed;
  public string reason;
  public bool won {get{return line.shots.Count>0&&line.shots.Last().ball==8;}}
  public List<double[]> history=new List<double[]>();
 }
 class Move {
  public Shot shot; public double cost;public double[] x;
  public Approach approach;
 }
 // Measure how much the angle into the next ball changes. A long
 // slide along its line is usually less harmful than crossing the line.
 struct Approach {
  public int id,hole;
  public V axis;
  public bool easy;
  public double Drift(Approach sample){
   if(sample.id==0)return 1;
   if(id!=sample.id||hole!=sample.hole)return sample.easy?.15:.55;
   double transverse=Math.Abs(axis.x*sample.axis.y-axis.y*sample.axis.x);
   return Math.Min(1,transverse*3.5);
  }
 }
 // Count distinct reachable balls, not six pockets of one insurance ball.
 static double Lanes(Dictionary<int,V> b,bool group,Dictionary<Tuple<V,int>,Entry> cache,out int count,int required=0){
  Approach unused;return Lanes(b,group,cache,out count,out unused,required);
 }
 static double Lanes(Dictionary<int,V> b,bool group,Dictionary<Tuple<V,int>,Entry> cache,out int count,out Approach next,int required=0){
  next=new Approach();
  count=0;double best=4;
  bool black=!b.Keys.Any(i=>i!=0&&i!=8&&(i>8)==group);
  foreach(int id in b.Keys){
   if(required!=0?id!=required:black?id!=8:id==0||id==8||(id>8)!=group)continue;
   bool found=false;V obj=b[id],v=obj-b[0];
   for(int h=0;h<6;h++){
    V rough=mouths[h].drop-obj;
    if(rough.dot(v)<.25*v.len()*rough.len())continue;
    var key=Tuple.Create(obj,h);Entry e;
    if(!cache.TryGetValue(key,out e))cache[key]=e=FindEntry(obj,h);
    if(e==null||e.margin<1)continue;
    V n=(e.aim-obj).unit(),g=obj-n*D,u=g-b[0];
    double cut=n.dot(u.unit());
    if(cut<CutLimit||!OnCloth(g)||!Clear(b,id,b[0],g)||!Clear(b,id,obj,e.aim))continue;
    double risk=AimSigma(u.len())*(e.aim-obj).len()/(D*cut*e.margin);
    if(risk>1.3)continue;
    found=true;double cost=risk+1.6*(1-cut)+u.len()/5000;
    if(cut>=Math.Sqrt(.5))next.easy=true;
    if(cost<best){best=cost;next.id=id;next.hole=h;next.axis=u.unit();}
   }
   if(found)count++;
  }
  return best;
 }
 static Move Choose(Dictionary<int,V> b,bool group,double[] w,Random explore,List<Move> branches=null){
  int mask=RailProblems(b,group);
  int left=b.Keys.Count(i=>i!=0&&i!=8&&(i>8)==group);
  var entries=new Dictionary<Tuple<V,int>,Entry>();
  var pool=new List<Move>();
  var zones=new HashSet<long>();
  foreach(var s in Options(new Route{balls=b},group,false,Kind.Standard,false,mask,new Dictionary<Tuple<V,int>,List<Entry>>(),false,0,1.30,true)){
   double risk=Difficulty(b,s);
   if(risk>1.30)continue;
   V stop=s.path.Last();
   long key=(((s.ball*6+s.hole)*64+(int)(stop.x/60))*32+(int)(stop.y/60))*4+s.moved.Count;
   // A no-rail stroke and a one-rail stroke can finish at the same
   // nominal point but occupy different parts of the table under error.
   key=key*3+Math.Min(2,s.rails);
   if(zones.Contains(key))continue;
   if(!s.Special&&!MovingClear(b,s))continue;
   zones.Add(key);
   var after=After(b,s);
   int n=0;
   var approach=new Approach();
   double lane=left==0?0:Lanes(after,group,entries,out n,out approach);
   s.freed=s.Special?0:Freed(b,after,s,mask);
   int freed=s.freed>0?1:0;
   double reserve=s.Special?400:PocketSpeed(b[s.ball],s.entry,s.impact*s.normal.dot((s.ghost-b[0]).unit())*Transfer);
   double weak=Math.Max(0,500-reserve)/500;
   double cost=2.1*risk*risk+.23*s.cost+.65*CutCost(s)+1.35*lane-.24*Math.Min(3,n)
    +weak+.19*s.moved.Count-freed*(n>1?2.3:1.25);
   if(left==1&&n>0)cost+=lane*.6;
   double[] x={1,left/7.0,risk,risk*risk,s.angle/60.0,weak,s.rails,s.moved.Count,freed,lane,Math.Min(3,n),s.power/100.0,s.cost};
   if(w!=null){
    double v=0;for(int j=0;j<x.Length;j++)v+=w[j]*x[j];
    cost-=Math.Max(-2,Math.Min(2,v*2));
   }
   pool.Add(new Move{shot=s,cost=cost,x=x,approach=approach});
  }
  var top=pool.OrderBy(a=>a.cost).Take(9).ToList();
  if(left>0&&top.Count>0){
   var first=top[0].shot;
   int rails=first.rails==0?1:0;
   var other=pool.Where(a=>a.shot.ball==first.ball&&a.shot.hole==first.hole&&
    a.shot.rails==rails&&a.cost<=top[0].cost+1.2).OrderBy(a=>a.cost).FirstOrDefault();
   if(other!=null&&!top.Contains(other))top.Add(other);
  }
  foreach(var a in top){
   int pass=0;double next=0,drift=0;
   int probes=left==0||a.shot.Special?6:8;
   for(int i=0;i<probes;i++){
    var error=i<6?errors[i,0]:new ErrorSample{power=i==6?-3:3};
    var actual=Attempt(b,a.shot,error);
    if(actual==null)continue;
    pass++;
    if(left>0){
     int n;Approach sample;
     next+=Lanes(After(b,actual),group,entries,out n,out sample)-.15*Math.Min(n,3);
     drift+=a.approach.Drift(sample)*(n>1?.5:1)+(sample.easy?0:.65);
    }
   }
   a.cost+=(3.42*(probes-pass)+next+.45*drift)/probes;
   if(explore!=null)a.cost+=explore.NextDouble()*.8;
  }
  if(branches!=null){
   var ranked=pool.OrderBy(m=>m.cost+(top.Contains(m)?0:2)).ToList();
   var diverse=ranked.GroupBy(m=>m.shot.ball*6+m.shot.hole).Select(g=>g.First());
   branches.AddRange(ranked.Take(2).Concat(diverse).Concat(ranked).Distinct().Take(8));
  }
  var chosen=top.OrderBy(a=>a.cost).FirstOrDefault();
  if(left==0&&chosen!=null)chosen.shot=StraightEight(b,chosen.shot);
  return chosen;
 }
 // Choosing the move never inspects the execution error for this stroke.
 internal static RackRun PlayRack(Dictionary<int,V> start,int seed,double[] w,bool fixedOrder=false,Random explore=null,bool? force=null,bool ideal=false,bool allowRescue=false){
  var run=new RackRun();var b=start;var shadow=start;
  var samples=Samples(seed);
  for(int j=0;j<8;j++){
   breakToken.ThrowIfCancellationRequested();
   var observed=fixedOrder?shadow:b;
   Move m;
   if(j==0&&!force.HasValue){
    var plain=Choose(observed,false,w,explore);var band=Choose(observed,true,w,explore);
    run.group=plain==null||band!=null&&band.cost<plain.cost;
    m=run.group?band:plain;
   }else{
    if(j==0)run.group=force.Value;
    m=Choose(observed,run.group,w,explore);
   }
   if(m==null&&!fixedOrder&&explore==null&&allowRescue){
    var rescue=AttackAgain(observed,run.group);
    if(rescue!=null)m=new Move{shot=rescue.shots[0]};
   }
   if(m==null){run.reason="无可行进攻路线";break;}
   run.history.Add(m.x);
   var a=ideal?m.shot:Attempt(b,m.shot,samples[0,j]);
   if(a==null||!a.Special&&!MovingClear(b,a)){run.missed=true;run.reason="第 "+(j+1)+" 杆模拟失误";break;}
   if(fixedOrder)shadow=After(shadow,m.shot);
   run.line.shots.Add(a);b=After(b,a);
   if(a.ball==8)break;
  }
  run.line.balls=b;
  return run;
 }
}
