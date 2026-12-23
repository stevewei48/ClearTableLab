using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;

partial class Engine {
 // A combo pots the second ball. The first stays live at its simulated stop.
 static IEnumerable<Shot> OrderedCombos(Dictionary<int,V> b,int first,bool nineOnly=false){
  foreach(int target in b.Keys){
   if(target==0||target==first||(target==9)!=nineOnly||(b[target]-b[first]).len()>640)continue;
   for(int h=0;h<6;h++){
    breakToken.ThrowIfCancellationRequested();
    var e=FindEntry(b[target],h);
    if(e==null)continue;
    var mouth=mouths[h];
    foreach(int offset in new[]{0,-12,12,-8,8,-4,4,-14,14}){
     V aim=offset==0?e.aim:mouth.drop+mouth.across*offset;
     V line=(aim-b[target]).unit(),leg=b[target]-line*D-b[first];
     if(leg.unit().dot(line)<.32||!Clear(b,target,b[target],aim))continue;
     V ghost=b[first]-leg.unit()*D;
     if((ghost-b[0]).unit().dot(leg.unit())<.48||!Clear(b,first,b[0],ghost))continue;
     var entry=new Entry{aim=aim,style=Kind.Combo,other=first};
     foreach(int power in new[]{20,24,28,32,37,43,50,58,68,80,94})
     foreach(int spin in new[]{0,-1,1}){
      var s=Checked(b,target,h,spin,0,power,entry);
      if(s!=null)yield return s;
     }
    }
   }
  }
 }
 // Sweep launch angles and speeds only for a blocked or very narrow approach.
 static IEnumerable<Shot> JumpAttacks(Dictionary<int,V> b,int id){
  for(int h=0;h<6;h++){
   var e=FindEntry(b[id],h);
   if(e==null||!Clear(b,id,b[id],e.aim))continue;
   var n=(e.aim-b[id]).unit();
   V ghost=b[id]-n*D;
   if(n.dot((ghost-b[0]).unit())<.48||!b.Any(k=>k.Key!=0&&k.Key!=id&&Gap(b[0],ghost,k.Value)<D+15))continue;
   foreach(int pitch in new[]{22,25,28,31,34,37,40,43,46,49}){
    breakToken.ThrowIfCancellationRequested();
    var entry=Spec(e,Kind.Jump,0,pitch);
    for(int p=36;p<=98;p++){
     var speed=Launch(p);
     double range=speed*speed*Math.Sin(pitch*Math.PI/90)/9810;
     if(range>(ghost-b[0]).len()-85)break;
     foreach(int spin in new[]{0,1,-1}){
      var shot=Checked(b,id,h,spin,0,p,entry);
      if(shot!=null)yield return shot;
     }
    }
   }
  }
 }
 // A verified single pot is useful even when no complete finish survives.
 internal static Route AttackAgain(Dictionary<int,V> b,bool group){
  var ids=b.Keys.Where(k=>k!=0&&k!=8&&(k>8)==group).ToList();
  if(ids.Count==0)ids.Add(8);
  var cache=new Dictionary<Tuple<V,int>,List<Entry>>();
  var entries=new Dictionary<Tuple<V,int>,Entry>();
  var moves=Options(new Route{balls=b},group,false,Kind.Standard,true,0,cache,true,3,double.MaxValue,true)
    .Concat(ids.SelectMany(id=>JumpAttacks(b,id)));
  Route best=null;
  foreach(var s in moves){
   double cost=Math.Log(1+Difficulty(b,s))+.09*s.cost+.07*s.rails;
   if(best!=null&&cost>=best.cost)continue;
   var next=After(b,s);
   int count;
   if(s.ball!=8)cost+=.8*Lanes(next,group,entries,out count);
   if(best!=null&&cost>=best.cost||!MovingClear(b,s))continue;
   best=new Route{balls=next,shots=new List<Shot>{s},practice=true,cost=cost};
  }
  return best;
 }
 internal static RackRun RescueOpening(Dictionary<int,V> table,int level,CancellationToken token){
  var old=breakToken;int saved=AimLevel;
  try{
   breakToken=token;AimLevel=level;
   var a=AttackAgain(table,false);var b=AttackAgain(table,true);
   bool group=b!=null&&(a==null||b.cost<a.cost);
   return new RackRun{group=group,line=(group?b:a)??new Route()};
  }finally{breakToken=old;AimLevel=saved;}
 }
}

partial class Engine {
 internal static Shot ResumeAttack(Dictionary<int,V> b,bool ordered,bool group,int seed){
  var line=ordered?OrderedPlan(b,1,1):AttackAgain(b,group);
  if(line==null||line.shots.Count==0)return null;
  var shot=line.shots[0];
  return seed==0?shot:Attempt(b,shot,Samples(seed)[0,0]);
 }
 // Choose before rolling. A failed attempt is never replaced by a lucky retry.
 internal static Shot LastAttack(Dictionary<int,V> b,bool ordered,bool group,Rotation[] pose,int seed,double scatter=1){
  var ids=ordered?new[]{MinimumBall(b)}:b.Keys.Where(i=>i>0&&i!=8&&(i>8)==group).DefaultIfEmpty(8).ToArray();
  V cue=b[0],best=new V();
  int target=0;double score=double.MaxValue;
  foreach(int id in ids){
   if(!b.ContainsKey(id))continue;
   V obj=b[id],axis=(obj-cue).unit();
   for(int i=-24;i<=24;i++){
    double lateral=i*.041;
    V n=axis*Math.Sqrt(1-lateral*lateral)+new V(-axis.y,axis.x)*lateral;
    V g=obj-n*D,u=(g-cue).unit();
    double length=(g-cue).len();
    if(u.dot(n)<.08||!OnCloth(g)||Sweep(cue,u,length).distance<length-.001||
       b.Any(k=>k.Key!=0&&k.Key!=id&&Gap(cue,g,k.Value)<D+.1))continue;
    var wall=Sweep(obj,n,4000);
    double miss=mouths.Min(m=>Gap(obj,obj+n*wall.distance,m.drop));
    double cost=miss+length*.02+60*(1-u.dot(n));
    if(b.Any(k=>k.Key!=0&&k.Key!=id&&Gap(obj,obj+n*wall.distance,k.Value)<D))cost+=180;
    if(cost<score){score=cost;best=u;target=id;}
   }
  }
  // When completely screened, look for a one-cushion escape.
  if(target==0)for(int i=0;i<1440;i++){
   double theta=i*Math.PI/720;
   V u=new V(Math.Cos(theta),Math.Sin(theta));
   var wall=Sweep(cue,u,4000);
   if(wall.hole>=0||wall.jaw||wall.distance<1)continue;
   V p=cue+u*wall.distance;
   if(b.Any(k=>k.Key!=0&&Gap(cue,p,k.Value)<D+.1))continue;
   V v=(u*.94-wall.normal*(1.71*u.dot(wall.normal))).unit();
   double limit=Sweep(p+v*.01,v,4000).distance;
   foreach(int id in ids){
    double d;
    if(!Contact(p,v,b[id],out d)||d>=limit)continue;
    V g=p+v*d,n=(b[id]-g).unit();
    if(b.Any(k=>k.Key!=0&&k.Key!=id&&Gap(p,g,k.Value)<D+.1))continue;
    double cost=mouths.Min(m=>Gap(b[id],b[id]+n*3000,m.drop))+.02*(wall.distance+d);
    if(cost<score){score=cost;best=u;target=id;}
   }
  }
  if(target==0)return null;
  int power=76;
  if(seed!=0){
   var err=Samples(seed)[0,0];
   best=(best+new V(-best.y,best.x)*(.001*err.aim*scatter)).unit();
   power=Math.Max(1,Math.Min(100,power+err.power));
  }
  var f=FreeRoll(b,best,Launch(power),0,0,false,pose);
  return new Shot{ball=target,power=power,live=f};
 }
}

partial class Desk {
 const string EarlyNine="拼进 9 号 · 直接胜";
 bool executionMiss,continuingAttack;
 bool TryAttack(Dictionary<int,V> b,bool first){
  if(!b.ContainsKey(0)||!b.ContainsKey(Numbered?9:8))return false;
  int seed=withErrors?breakNoise.Next(1,int.MaxValue):0;
  Shot shot=null;
  if(!first&&continuingAttack){
   shot=Engine.ResumeAttack(b,Numbered,rackGroup,seed);
   if(shot==null&&seed!=0){rackStop="接续进攻失误";return false;}
  }
  if(shot==null)shot=Engine.LastAttack(b,Numbered,rackGroup,movie.orientations,seed);
  if(shot==null)return false;
  if(first){
   ClearPlayback();sequence=new Film[0];rackStart=b;
   rackRoute=new Route{balls=b};prepared=rackRoute;
  }
  var film=shot.live??Engine.Replay(b,shot,movie.orientations);
  var line=new Route{practice=true,shots=new List<Shot>{shot}};
  parts.Add(new Part{first=sequence.Length,start=b,route=line});
  playing=sequence.Length;sequence=sequence.Concat(new[]{film}).ToArray();
  StartFilm(film);
  return true;
 }
 void FinishAttack(Dictionary<int,V> end){
  var b=CurrentPart.start;
  int win=Numbered?9:8;
  if(movie.firstHit!=CurrentStroke.ball){ScoreRack(false,"拼球未先碰目标球");return;}
  if(!end.ContainsKey(0)){ScoreRack(false,"拼球母球落袋");return;}
  if(!end.ContainsKey(win)){
   bool ok=CurrentStroke.ball==win;
   if(Numbered&&!ok){ScoreRack(false,EarlyNine);return;}
   ScoreRack(ok,ok?"拼球清台":"提前打进黑八");return;
  }
  if(!movie.sunk.Keys.Any(i=>Numbered||(i>8)==rackGroup)){ScoreRack(false,"拼球未进");return;}
  continuingAttack=true;
  if(!TryAttack(end,false))ScoreRack(false,withErrors?"接续进攻失误":"无可行解球线路");
 }
}
