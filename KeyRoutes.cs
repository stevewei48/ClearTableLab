using System;
using System.Linq;
using System.Collections.Generic;

partial class Engine {
 // Preserve separate beams for each possible key ball. A tempting shot
 // in the middle of the run must not eliminate a better finish on the eight.
 static List<Route> KeyRoutes(Dictionary<int,V> start,bool stripe,Dictionary<Tuple<V,int>,List<Entry>> cache){
  var ids=start.Keys.Where(k=>k!=0&&k!=8&&(k>8)==stripe).ToList();
  var entries=new Dictionary<Tuple<V,int>,Entry>();
  var pool=new List<Route>();
  foreach(int key in ids){
   var beam=new List<Leave>{new Leave{line=new Route{balls=start},outcomes=Enumerable.Repeat(start,Probes).ToArray(),count=Probes}};
   for(int depth=0;depth<=ids.Count&&beam.Count>0;depth++){
    int left=ids.Count-depth;
    var candidates=new List<Leave>();
    foreach(var prior in beam){
     var r=prior.line;
     int problems=RailProblems(r.balls,stripe);
     int precision=left==0?0:depth==0&&left<=2?3:left==1||depth==0?2:1;
     var local=new List<Leave>();
     foreach(var shot in Options(r,stripe,false,Kind.Standard,depth==0,problems,cache,true,precision,1.30,true)){
      if(left>1&&shot.ball==key)continue;
      if(left==0&&(shot.rails>1||shot.side!=0))continue;
      double risk=Difficulty(r.balls,shot);
      if(risk>1.30)continue;
      var b=After(r.balls,shot);
      var n=new Leave{parent=prior};
      int required=left==3?ids.First(id=>id!=key&&id!=shot.ball):left==2?key:0;
      double next=left==0?0:NextShot(n,b,stripe,entries,left-1,required);
      if(next>=5)continue;
      if(!shot.Special)shot.freed=Freed(r.balls,b,shot,problems);
      V p=b[0];
      n.zone=(int)(p.x/50)*32+(int)(p.y/50)+2048*shot.ball;
      n.line=new Route{shots=new List<Shot>(r.shots){shot},balls=b,cost=r.cost+shot.cost+2*risk*risk};
      n.next=next;
      n.score=next+risk*risk+.08*shot.cost+.1*shot.rails+.15*shot.moved.Count;
      local.Add(n);
     }
     // Include different cuts and landing areas even for the same pocket.
     var sorted=local.OrderBy(n=>n.score).ToList();
     var angles=sorted.GroupBy(n=>new {n.zone,band=n.line.shots[depth].power/15})
      .Select(g=>g.First()).Take(depth==0?180:18);
     candidates.AddRange(sorted.GroupBy(n=>n.zone).Take(depth==0?160:14)
       .SelectMany(g=>g.Take(depth==0?4:2)).Concat(angles).Concat(sorted.Take(left==0?5:10)).Distinct());
    }
    foreach(var n in candidates){
     int entered=n.parent.count;
     Probe(n,depth);
     if(n.count<entered*.60)n.score+=6;
    }
    var good=candidates.Where(n=>n.count>=4).OrderBy(n=>n.score).ToList();
    if(left==0){
     pool.AddRange(good.GroupBy(n=>n.line.shots[depth-1]).Take(18).Select(g=>g.First().line));
     break;
    }
    var cuts=good.GroupBy(n=>n.zone).Select(g=>g.First()).Take(16);
    beam=cuts.Concat(good.GroupBy(n=>n.zone).SelectMany(g=>g.Take(2)).OrderBy(n=>n.score)).Distinct().Take(34).ToList();
   }
  }
  if(pool.Count==0)return pool;
  return Rank(start,pool,new List<Route>(),false,true).Where(r=>r.stable>0).ToList();
 }
}
