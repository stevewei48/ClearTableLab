using System;
using System.Collections.Generic;
using System.Linq;

partial class Engine {
 // A second beam keeps positions with an open next shot. Probe outcomes are
 // propagated from the parent, so a bad leave is visible before the final rank.
 const int Probes=20;
 class Leave {
  public Route line;
  public Leave parent;
  public Dictionary<int,V>[] outcomes;
  public double score, next, loss, opened, area;
  public int count, zone,id,hole;
 }
 static double NextShot(Leave move,Dictionary<int,V> b,bool stripe,Dictionary<Tuple<V,int>,Entry> entries,int remaining=-1,int required=0){
  V cue=b[0];
  bool black=true;
  foreach(var k in b)if(k.Key!=0&&k.Key!=8&&(k.Key>8)==stripe){black=false;break;}
  double best=5;
  foreach(var k in b){
   int id=k.Key;
   if(required!=0&&id!=required)continue;
   if(black?id!=8:id==0||id==8||(id>8)!=stripe)continue;
   V obj=k.Value,delta=obj-cue;
   double length=delta.len();
   for(int h=0;h<6;h++){
    V target=mouths[h].drop-obj;
    if(delta.dot(target)<(CutLimit-.03)*length*target.len())continue;
    Entry e;
    var key=Tuple.Create(obj,h);
    if(!entries.TryGetValue(key,out e))entries[key]=e=FindEntry(obj,h);
    if(e==null||e.margin<1)continue;
    V n=(e.aim-obj).unit(),g=obj-n*D,u=(g-cue).unit();
    double cut=u.dot(n),distance=(g-cue).len();
    if(cut<CutLimit||distance<8)continue;
    double risk=AimSigma(distance)*(e.aim-obj).len()/(D*cut*e.margin);
    double cost=2*risk*risk+.7*(1-cut)+Math.Max(0,130-distance)/180;
    if(b.ContainsKey(8)&&id!=8&&remaining<=1){
     V goal=b[8]-g;
     V tangent=u-n*cut;
     double alignment=tangent.dot(goal.unit());
     cost+=Math.Min(1.5,goal.len()/1400)*(.62-.8*alignment);
    }
    if(cost>=best||!OnCloth(g)||!Clear(b,id,cue,g)||!Clear(b,id,obj,e.aim))continue;
    best=cost;move.id=id;move.hole=h;
   }
  }
  return best;
 }
 // Estimate whether the same next pocket is still available from the disturbed lie.
 static double Follow(Leave node,Dictionary<int,V> b,Entry e){
  int id=node.id;
  V cue=b[0],obj=b[id];
  if((obj-node.line.balls[id]).len()>.001)e=FindEntry(obj,node.hole);
  if(e==null)return 0;
  V n=(e.aim-obj).unit(),g=obj-n*D,u=(g-cue).unit();
  double cut=u.dot(n),length=(g-cue).len();
  if(cut<CutLimit||length<5||!Clear(b,id,cue,g)||!Clear(b,id,obj,e.aim))return 0;
  double miss=AimSigma(length)*(e.aim-obj).len()/(D*cut*Math.Max(.1,e.margin));
  V ideal=(g-node.line.balls[0]).unit();
  double transverse=Math.Abs(ideal.x*u.y-ideal.y*u.x);
  double angleLoss=Math.Min(1,Math.Max(0,Math.Sqrt(.5)-cut)*3);
  return (1-.13*Math.Min(1,transverse*3.5)-.18*angleLoss)/(1+.47*miss*miss);
 }
 static void Probe(Leave node,int depth){
  var shot=node.line.shots[depth];
  node.outcomes=new Dictionary<int,V>[Probes];
  // Screen only shortlisted strokes. Full route trials still verify each actual contact.
  if(!shot.Special&&!MovingClear(node.parent.line.balls,shot))return;
  for(int i=0;i<Probes;i++){
   var b=node.parent.outcomes[i];
   if(b==null)continue;
   var actual=Attempt(b,shot,errors[i,depth],true);
   if(actual==null)continue;
   node.outcomes[i]=After(b,actual);node.count++;
   if(shot.freed>0&&Freed(b,node.outcomes[i],actual,1<<shot.freed)>0)node.opened++;
  }
  if(node.id>0&&node.count>0){
   Entry e=FindEntry(node.line.balls[node.id],node.hole);
   double future=0;
   foreach(var b in node.outcomes)if(b!=null)future+=Follow(node,b,e);
   node.next=.5*node.next+5*(1-future/node.count);
  }
  double pass=node.count/(double)node.parent.count;
  node.loss=node.parent.loss+Math.Max(0,.80-pass)*7;
  node.score=node.loss+6*(1-node.count/(double)Probes)+node.next+.065*node.line.cost;
  if(node.count>0)node.opened/=node.count;
  node.parent=null;
 }
 static double Robustness(Route r){
  double worst=1;
  int count=r.samples;
  foreach(int hits in r.through.Take(r.shots.Count)){
   if(count==0)return 0;
   worst=Math.Min(worst,(double)hits/count);
   count=hits;
  }
  return r.success/(double)r.samples+1.4*Math.Min(.77,worst);
 }
 static Route Polish(Dictionary<int,V> start,Route line){
  const int size=72;
  Route best=line;
  Evaluate(start,best,false,size);
  for(int pass=0;pass<2;pass++){
   for(int i=best.shots.Count-2;i>=0;i--){
    var basis=best;
    for(int j=0;j<(basis.shots[i].rails==0?6:8);j++){
     int d=j%2==0?1:-1;
     var test=Variant(start,basis,i,j<2?d*(pass==0?4:2):j<4?d:0,
      j==4||j==5?d*(pass==0?.28:.12):0,j>=6?d*(pass==0?.5:.2):0);
     if(test==null)continue;
     Evaluate(start,test,false,size);
     if(Robustness(test)>Robustness(best))best=test;
    }
   }
  }
  if(best!=line)Evaluate(start,line);
  Evaluate(start,best);
  return best;
 }
 static List<Route> Explore(Dictionary<int,V> start,bool stripe,Dictionary<Tuple<V,int>,List<Entry>> cache,Kind mode,bool finish=false,bool zonesMode=false,bool shape=false){
  int length=1+start.Keys.Count(id=>id!=0&&id!=8&&(id>8)==stripe);
  var entries=new Dictionary<Tuple<V,int>,Entry>();
  var seed=new Leave{line=new Route{balls=start},outcomes=Enumerable.Repeat(start,Probes).ToArray(),count=Probes};
  var beam=new List<Leave>{seed};
  var pool=new List<Route>();
  int width=shape?24:zonesMode?(length>5?24:22):finish?(length<=4?30:18):length>5?20:64;
  for(int depth=0;depth<length;depth++){
   var choices=new List<Leave>();
   int left=length-depth-1;
   bool breakout=finish&&left>=2&&beam.Any(l=>RailProblems(l.line.balls,stripe)!=0);
   int precision=!finish||left==0?0:depth==0&&left<=2?3:left==1?2:1;
   foreach(var prior in beam){
    var r=prior.line;
    int problems=RailProblems(r.balls,stripe);
    int detail=zonesMode?(left==0?0:1):breakout&&problems!=0&&depth==0?Math.Max(precision,2):precision;
    foreach(var shot in Options(r,stripe,false,depth==0?mode:Kind.Standard,depth==0,problems,cache,true,detail,1.30,true)){
     if(shape&&shot.angle>35)continue;
     double risk=Difficulty(r.balls,shot);
     if(risk>1.30)continue;
     if(zonesMode&&left==0&&shot.rails>1)continue;
     if(finish&&left==0&&(shot.rails>1||shot.side!=0))continue;
     var b=After(r.balls,shot);
     var end=b[0];
     var node=new Leave{parent=prior};
     double next=shot.ball==8?0:NextShot(node,b,stripe,entries,finish||zonesMode?left-1:-1);
     if(finish&&left>0&&next>=5)continue;
     if((finish||zonesMode)&&left>=2&&left<=4)next+=KeyBallCost(b,stripe,entries);
     if(!shot.Special)shot.freed=Freed(r.balls,b,shot,problems);
     double cost=r.cost+shot.cost+2*risk*risk-(shot.freed>0?1.5:0);
     int mask=0;
     foreach(int id in b.Keys)if(id!=0)mask|=1<<id;
     int zone=mask*2048+(int)(end.x/60)*32+(int)(end.y/60);
     var line=new Route{shots=new List<Shot>(r.shots){shot},balls=b,cost=cost};
     double score=prior.loss+5*(1-prior.count/(double)Probes)+next+1.7*risk*risk+.10*cost;
     if(shape)score+=.7*CutCost(shot)+.20*shot.rails+.08*Math.Abs(shot.side);
     if(zonesMode){
      score+=.45*prior.area+.22*shot.rails+.22*shot.moved.Count;
      if(shot.freed>0)score-=1;
     }
     node.line=line;node.score=score;node.next=next;node.zone=zone;choices.Add(node);
    }
   }
   if(choices.Count==0)break;
   var zones=new Dictionary<int,int>();
   var parents=new Dictionary<Leave,int>();
   var selected=choices.OrderBy(n=>n.score).OrderBy(n=>{
    int repeats;parents.TryGetValue(n.parent,out repeats);parents[n.parent]=repeats+1;
    int visits;zones.TryGetValue(n.zone,out visits);zones[n.zone]=visits+1;
    return n.score+visits*.28+repeats*.12;
   }).Take(width*(zonesMode?11:depth==length-2?22:9)).ToList();
   if(finish&&depth>0){
    var support=choices.Where(n=>n.parent.opened>=.65).GroupBy(n=>n.parent)
     .SelectMany(g=>g.OrderBy(n=>n.score).Take(10));
    selected=selected.Concat(support).Distinct().ToList();
   }
   if(breakout){
    var openings=choices.Where(n=>n.line.shots[depth].freed!=0).OrderBy(n=>n.score)
      .GroupBy(n=>n.zone).Select(g=>g.First()).Take(width*5);
    selected=selected.Concat(openings).Distinct().ToList();
   }
   foreach(var n in selected){
    var parent=n.parent;
    Probe(n,depth);
    if(zonesMode&&n.count>=3&&n.id!=0&&n.count>=.55*parent.count)ScoreArea(n,parent,depth,stripe,entries);
    if(shape&&n.count>0){
     var current=n.line.shots[depth];
     n.area=.55*parent.area+CutCost(current)+.14*current.rails+.08*Math.Abs(current.side);
     n.score+=.8*n.area+.8*ShapeCost(n.line,stripe,entries)-2*n.opened;
    }
    if(breakout)n.score-=4*n.opened;
   }
   var ordered=selected.Where(n=>n.count>=3).OrderBy(n=>n.score).ToList();
   if(ordered.Count==0)break;
   if(finish){
    var freed=ordered.Where(n=>n.line.shots[0].freed>0).GroupBy(n=>n.line.shots[0]).Take(6);
    pool.AddRange(freed.Select(g=>g.First().line));
   }
   pool.AddRange(ordered.GroupBy(n=>depth==length-1?n.line.shots[depth-1]:n.line.shots[depth]).Take(depth==length-1?32:zonesMode?15:6).Select(n=>n.First().line));
   if(zonesMode||shape){
    beam=SpreadChoices(ordered.Where(n=>n.id!=0).ToList(),width);
    continue;
   }
   if(finish){
    if(breakout){
     var paths=ordered.Where(n=>n.opened>=.5).Take(6);
     pool.AddRange(paths.Select(n=>n.line));
    }
    beam=SpreadChoices(ordered,width);
    if(breakout){
     var rescue=ordered.Where(n=>n.opened>=.65).GroupBy(n=>n.zone).Select(g=>g.First()).Take(8);
     beam=beam.Concat(rescue).Distinct().ToList();
    }
    continue;
   }
   var groups=new Dictionary<int,int>();beam=ordered.GroupBy(n=>n.zone).Select(group=>group.First()).OrderBy(n=>{int t; groups.TryGetValue(n.id,out t);groups[n.id]=t+1;return n.score+t*.08;}).Take(width).ToList();
  }
  if(pool.Count==0)return pool;
  return Rank(start,pool,new List<Route>(),false,true).Where(r=>r.stable>0).ToList();
 }
}





