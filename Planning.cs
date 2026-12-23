using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

partial class Engine {
 // Penalise thin cuts much more than the small angle used for natural shape.
 static double CutCost(Shot s){
  double angle=Math.Max(0,s.angle-12);
  return angle*angle/760+Math.Max(0,s.angle-35)*.055;
 }
 static double DecisionScore(Route r){
  double effort=0;
  foreach(var s in r.shots.Take(r.stable))
   effort+=CutCost(s)+.16*s.rails+.12*Math.Abs(s.side)+.10*Math.Max(0,s.power-75)/10;
  return Priority(r)-Math.Min(10,2.6*effort);
 }
 // Check several reachable pockets from this leave. A second distinct
 // object ball is useful insurance, particularly after a breakout.
 static double ShapeCost(Route line,bool stripe,Dictionary<Tuple<V,int>,Entry> entries){
  var b=line.balls;
  if(!b.ContainsKey(8))return 0;
  bool black=!b.Keys.Any(id=>id!=0&&id!=8&&(id>8)==stripe);
  int easy=0;
  double best=4;
  foreach(var pair in b){
   int id=pair.Key;
   if(black?id!=8:id==0||id==8||(id>8)!=stripe)continue;
   bool open=false;
   for(int h=0;h<6;h++){
    V obj=pair.Value,delta=obj-b[0],to=mouths[h].drop-obj;
    if(delta.dot(to)<CutLimit*delta.len()*to.len())continue;
    Entry e;
    var key=Tuple.Create(obj,h);
    if(!entries.TryGetValue(key,out e))entries[key]=e=FindEntry(obj,h);
    if(e==null||e.margin<1)continue;
    V axis=(e.aim-obj).unit(),g=obj-axis*D,ray=g-b[0];
    double cut=ray.unit().dot(axis);
    if(cut<CutLimit||ray.len()<5||!OnCloth(g)||!Clear(b,id,b[0],g)||!Clear(b,id,obj,e.aim))continue;
    double risk=AimSigma(ray.len())*(e.aim-obj).len()/(D*cut*e.margin);
    double cost=3.6*(1-cut)+risk*risk+.25*ray.len()/1000;
    best=Math.Min(best,cost);
    if(cost<1.1)open=true;
   }
   if(open)easy++;
  }
  return best-(easy>=2?(line.shots.Last().moved.Count>0?.85:.4):0);
 }
 static List<Route> ComparePlans(Dictionary<int,V> start,bool stripe){
  int count=start.Keys.Count(k=>k!=0&&k!=8&&(k>8)==stripe);
  int level=AimLevel;
  var token=breakToken;
  var results=new List<Route>[4];
  // Each search owns its physics cache. Keep deterministic merge order even
  // when the two colour groups are also being analysed concurrently.
  var options=new ParallelOptions{MaxDegreeOfParallelism=Math.Min(3,Math.Max(1,Environment.ProcessorCount/2)),CancellationToken=token};
  Parallel.For(0,4,options,i=>{
   int oldLevel=AimLevel;var oldToken=breakToken;var oldStore=prefixes;
   try{
    AimLevel=level;breakToken=token;prefixes=new PrefixStore(start);
    var cache=new Dictionary<Tuple<V,int>,List<Entry>>();
    if(i==0&&count>=2)results[i]=Explore(start,stripe,cache,Kind.Standard,false,true);
    if(i==1){
     results[i]=Explore(start,stripe,cache,Kind.Standard);
     if(!results[i].Any(r=>r.success>0))
      results[i].AddRange(Explore(start,stripe,cache,Kind.Standard,true));
    }
    if(i==2)results[i]=Plan(start,stripe,false,false,Kind.Standard,true);
    if(i==3)results[i]=count<=3?KeyRoutes(start,stripe,cache):Explore(start,stripe,cache,Kind.Standard,false,false,true);
   }finally{AimLevel=oldLevel;breakToken=oldToken;prefixes=oldStore;}
  });
  var all=results.Where(l=>l!=null).SelectMany(l=>l).Where(r=>r.stable>0)
   .OrderByDescending(RouteValue).ThenByDescending(DecisionScore)
   .ThenByDescending(r=>r.success>0?Robustness(r):0).ThenBy(r=>r.cost)
   .GroupBy(Signature).Select(g=>g.First()).Take(3).ToList();
  // Keep the full search as a safety net. A dynamic candidate must pass
  // the same independent shot gates as every other published recommendation.
  var dynamicLine=PlayRack(start,0,RackWeights(level),false,null,stripe,true).line;
  if(dynamicLine.shots.Count>0){
   Evaluate(start,dynamicLine,true);
   if(dynamicLine.stable>0){
    var extra=AssessLeave(start,Limit(start,dynamicLine));
    all=all.Concat(new[]{extra}).OrderByDescending(RouteValue).ThenByDescending(DecisionScore)
     .GroupBy(Signature).Select(g=>g.First()).Take(3).ToList();
   }
  }
  if(all.Count==0)return results[2];
  if(!all[0].adjust)all[0]=Straighten(start,all[0]);
  if(all[0].success>0&&all[0].success<Trials*.98){
   for(int i=0;i<all.Count;i++){
    if(all[i].success>0&&all[i].success>=all[0].success-24)all[i]=Feedback(start,all[i]);
   }
   all=all.OrderByDescending(r=>r.success>0).ThenByDescending(DecisionScore).ToList();
  }
  all[0]=LearnedFinish(start,all[0]);return all;
 }
 static double Effort(Route r){
  return r.shots.Sum(s=>CutCost(s)+.022*s.angle+.18*s.rails+.13*Math.Abs(s.side)+.05*Math.Abs(s.spin))
    +.09*Math.Max(0,r.shots.Max(s=>s.angle)-36);
 }
 // Improve each leave in reverse order. Recompute every later contact and
 // reject changes which lose the safety ball or spoil an intended breakout.
 static Route Straighten(Dictionary<int,V> start,Route original){
  int n=original.shots.Count;
  if(n<2||original.practice||original.shots.Any(s=>s.Special)||
    (original.success>=Trials*.95&&original.shots.All(s=>s.angle<=25)))return original;
  var keep=prefixes;prefixes=new PrefixStore(start);
  try{
   Route best=original;
   double initial=Effort(original);
   var shortList=new List<Route>();
   var baseline=new Route{shots=original.shots,balls=original.balls};
   Evaluate(start,baseline,false,80);
   double score=baseline.through[n-1]-3*initial;
   for(int i=n-2;i>=0;i--){
    if(best.shots[i+1].angle<10)continue;
    var basis=best;
    var changes=new List<Route>();
    foreach(int sign in new[]{-1,1}){
     foreach(int dp in new[]{1,2,4,7,12,18})changes.Add(Variant(start,basis,i,dp*sign,0,0));
     foreach(double tip in new[]{.1,.25,.5,.9}){
      changes.Add(Variant(start,basis,i,0,tip*sign,0));
      if(basis.shots[i].rails>0)changes.Add(Variant(start,basis,i,0,0,tip*sign));
     }
    }
    if(basis.shots[i+1].angle>26){
     // A small trim of both power and spin can keep the approach on
     // the correct side of a blocker while improving the cut.
     foreach(int dp in new[]{-6,-3,-1,1,3,6})foreach(double tip in new[]{-.35,-.14,.14,.35})
      changes.Add(Variant(start,basis,i,dp,tip,0));
    }
    double limit=Effort(basis)-.04;
    foreach(var candidate in changes.Where(c=>c!=null&&Effort(c)<limit).OrderBy(Effort).Take(24)){
     Evaluate(start,candidate,false,80);
     if(candidate.stable<n-1)continue;
     shortList.Add(candidate);
     double rank=candidate.through[n-1]-3*Effort(candidate);
     if(rank>score){best=candidate;score=rank;}
    }
   }
   best=original;
   double bestScore=Priority(original)-6*initial;
   foreach(var line in shortList.OrderByDescending(c=>c.through[n-1]-3*Effort(c)).Take(24)){
    Evaluate(start,line,true);
    if(line.stable!=n||Reached(line)<Reached(original)-3||Effort(line)>=initial)continue;
    line.stopReason=original.stopReason;
    AssessLeave(start,line);
    if(RouteValue(line)+.01<RouteValue(original)||line.continuation+.1<original.continuation)continue;
    double rank=Priority(line)-6*Effort(line);
    if(rank>bestScore){best=line;bestScore=rank;}
   }
   // After changing the approach angle, tune pace once more for the
   // new entry line, without bringing back a steeper cut.
   if(best!=original&&best.success>0){
    var copy=new Route{shots=best.shots,balls=best.balls,cost=best.cost};
    Evaluate(start,copy);
    var tuned=Refine(start,copy);
    Evaluate(start,tuned,true);
    if(tuned.stable==n&&tuned.success>=best.success&&Effort(tuned)<=Effort(best)+.15&&
       tuned.shots.Max(s=>s.angle)<=best.shots.Max(s=>s.angle)+1)best=tuned;
   }
   return best;
  }finally{prefixes=keep;}
 }
 // Each worker only shares simulations inside one solve. Validation never
 // reads training outcomes, and any change to an earlier stroke breaks reuse.
 [ThreadStatic] static PrefixStore prefixes;
 class PrefixStore {
  public readonly Dictionary<int,V> start;
  public Dictionary<Shot,Prefix>[] sets={new Dictionary<Shot,Prefix>(),new Dictionary<Shot,Prefix>()};
  public PrefixStore(Dictionary<int,V> b){start=b;}
 }
 class Prefix {
  public Prefix previous;
  public Dictionary<int,V>[] tables;
  public int passed,freed;
 }
 static void SimulateShared(Route r,bool check,int attempts){
  var set=prefixes.sets[check?1:0];
  var samples=check?validation:errors;
  if(set.Count>96)set.Clear();
  Prefix last=null;
  for(int j=0;j<r.shots.Count;j++){
   breakToken.ThrowIfCancellationRequested();
   var s=r.shots[j];
   Prefix current;
   if(!set.TryGetValue(s,out current)||current.previous!=last||current.tables.Length!=attempts){
    current=new Prefix{previous=last,tables=new Dictionary<int,V>[attempts]};
    for(int i=0;i<attempts;i++){
     var b=last==null?prefixes.start:last.tables[i];
     if(b==null)continue;
     var actual=Attempt(b,s,samples[i,j]);
     if(actual==null)continue;
     current.passed++;
     if(s.ball==8)continue;
     var after=After(b,actual);
     current.tables[i]=after;
     if(s.freed>0&&Freed(b,after,actual,1<<s.freed)>0)current.freed++;
    }
    if(j+1<r.shots.Count)set[s]=current;
   }
   r.through[j]=current.passed;r.opened[j]=current.freed;
   r.potted+=current.passed;
   if(s.ball==8){r.success=current.passed;break;}
   if(current.passed==0)break;
   last=current;
  }
 }
}

