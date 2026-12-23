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
 }
 // Count distinct reachable balls, not six pockets of one insurance ball.
 static double Lanes(Dictionary<int,V> b,bool group,Dictionary<Tuple<V,int>,Entry> cache,out int count,int required=0){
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
    found=true;best=Math.Min(best,risk+1.6*(1-cut)+u.len()/5000);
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
   if(!zones.Add(key))continue;
   if(!s.Special&&!MovingClear(b,s))continue;
   var after=After(b,s);
   int n=0;
   double lane=left==0?0:Lanes(after,group,entries,out n);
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
   pool.Add(new Move{shot=s,cost=cost,x=x});
  }
  var top=pool.OrderBy(a=>a.cost).Take(9).ToList();
  foreach(var a in top){
   int pass=0;double next=0;
   for(int i=0;i<6;i++){
    var actual=Attempt(b,a.shot,errors[i,0]);
    if(actual==null)continue;
    pass++;
    if(left>0){int n;next+=Lanes(After(b,actual),group,entries,out n)-.15*Math.Min(n,3);}
   }
   a.cost+=(6-pass)*.57+next/6;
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
