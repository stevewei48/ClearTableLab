using System;
using System.Collections.Generic;
using System.Linq;

partial class Engine {
 // Retain playable but fragile finishes separately from the safe prefix.
 // A route must pot every ball in the physical model, including the eight.
 public static Route FinishStudy(Dictionary<int,V> start,bool stripe){
  int length=1+start.Keys.Count(id=>id!=0&&id!=8&&(id>8)==stripe);
  if(length>5||!start.ContainsKey(0)||!start.ContainsKey(8))return null;
  var cache=new Dictionary<Tuple<V,int>,List<Entry>>();
  var entries=new Dictionary<Tuple<V,int>,Entry>();
  var beam=new List<Route>{new Route{balls=start}};
  for(int i=0;i<length;i++){
   var next=new List<Route>();
   int left=length-i-1;
   foreach(var r in beam){
    var local=new List<Route>();
    foreach(var s in Options(r,stripe,false,Kind.Standard,i==0,0,cache,true,i==0?3:left==0?0:1,3.5)){
     if(left==0&&(s.rails>1||s.side!=0))continue;
     double risk=Difficulty(r.balls,s);
     if(risk>3.5)continue;
     var b=After(r.balls,s);
     var pick=new Leave();
     double forecast=left==0?0:NextShot(pick,b,stripe,entries,left-1);
     double cost=r.cost+Math.Log(1+risk*risk)+.08*s.cost+.18*s.moved.Count+.10*s.rails;
     local.Add(new Route{shots=new List<Shot>(r.shots){s},balls=b,cost=cost,continuation=forecast});
    }
    next.AddRange(local.OrderBy(l=>l.cost+.27*l.continuation)
     .GroupBy(l=>new {l.shots[i].ball,x=(int)(l.balls[0].x/52),y=(int)(l.balls[0].y/52)})
     .Take(i==0?500:left==0?4:42).Select(g=>g.First()));
   }
   if(next.Count==0)return null;
   foreach(var line in next)Evaluate(start,line,false,32);
   var sorted=next.OrderBy(l=>l.cost*.4+.27*l.continuation-4.0*l.through[i]/32-.16*l.stable).ToList();
   var varied=sorted.GroupBy(l=>string.Join("/",l.shots.Select(s=>s.ball))).SelectMany(g=>g.Take(22));
   beam=varied.Concat(sorted).Distinct().Take(118).ToList();
  }
  foreach(var line in beam)Evaluate(start,line);
  var finalists=beam.OrderByDescending(l=>l.success).GroupBy(l=>string.Join("/",l.shots.Select(s=>s.ball))).Select(g=>g.First()).Take(5).ToList();
  foreach(var line in finalists){
   var refined=line;
   // Search the speed and tip around the most promising complete strokes.
   for(int pass=0;pass<2;pass++)for(int i=length-1;i>=0;i--){
    var basis=refined;
    for(int k=0;k<12;k++){
     int sign=k%2==0?1:-1;
     int speed=k<2?8:k<4?4:k<6?2:0;
     var v=Variant(start,basis,i,sign*speed/(pass+1),k>=6&&k<10?sign*(k<8?.4:.2)/(pass+1):0,k>=10?sign*.5/(pass+1):0);
     breakToken.ThrowIfCancellationRequested();
     if(v==null)continue;
     Evaluate(start,v);
     if(v.success>refined.success||v.success==refined.success&&v.potted>refined.potted)refined=v;
    }
   }
   if(refined!=line)beam.Add(refined);
  }
  var best=beam.OrderByDescending(l=>l.success).ThenByDescending(l=>l.potted).ThenBy(l=>l.cost).First();
  Evaluate(start,best,true);
  CheckLastPocket(start,best);
  best.practice=best.stable<length;
  best.continuation=-1;
  return best;
 }
}

partial class Desk {
 bool CanStudy(Dictionary<int,V> b){
  int n=b.Keys.Count(id=>id!=0&&id!=8&&(id>8)==stripe);
  return n>0&&n<=4&&b.ContainsKey(0)&&b.ContainsKey(8);
 }
 void StudyFinish(){
  var start=new Dictionary<int,V>(balls);
  bool group=stripe;
  var previous=plans;
  ResetPlan();
  Compute(()=>{
   var line=Engine.FinishStudy(start,group);
   if(line==null){
    var fallback=previous??Engine.Solve(start,group);
    return fallback.Select(p=>p.NoFinish()).ToList();
   }
   var result=new List<Route>{line};
   if(previous!=null)result.AddRange(previous.Where(p=>!p.practice&&p.shots.Count>0).Take(2));
   return result;
  });
 }
}
