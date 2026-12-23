using System;
using System.Collections.Generic;
using System.Linq;

partial class Engine {
 static readonly double[] standardTips={0,1,-1,2,-2};
 static readonly double[] variedTips={0,.6,-.6,1.4,-1.4,2.2,-2.2,-2.8};
 static readonly double[] closingTips=Enumerable.Range(-7,14).Select(n=>n*.4).ToArray();
 static readonly double[] fineTips=Enumerable.Range(-14,27).Select(n=>n*.2).ToArray();
 static readonly int[] ordinaryPowers={0,4,14,32,50},railPowers={0,4,9,14,21,27,32,40,50,60},
  probePowers={6,10,15,21,27,35,43,53,65},variedPowers={4,8,12,18,24,30,38,48,60,72},
  closingPowers=Enumerable.Range(1,19).Select(n=>n*4).ToArray(),
  finePowers=Enumerable.Range(2,84).ToArray();
 static double[] StrokeHeights(int level){
  return level==3?fineTips:level==2?closingTips:level==1?variedTips:standardTips;
 }
 static int[] StrokePowers(int level,bool explore,int problems){
  if(level>0)return level==3?finePowers:level==2?closingPowers:variedPowers;
  return explore?probePowers:problems==0?ordinaryPowers:railPowers;
 }
 // Rank possible key balls against open approaches to the eight. Only the
 // opponent's balls are permanent obstacles once our other balls are gone.
 static double KeyBallCost(Dictionary<int,V> b,bool stripe,Dictionary<Tuple<V,int>,Entry> cache){
  if(!b.ContainsKey(8))return 0;
  V eight=b[8];
  double best=1.8;
  for(int h=0;h<6;h++){
   var key=Tuple.Create(eight,h);
   Entry e;
   if(!cache.TryGetValue(key,out e))cache[key]=e=FindEntry(eight,h);
   if(e==null||e.margin<2)continue;
   V axis=(e.aim-eight).unit(),ghost=eight-axis*D;
   if(!OnCloth(ghost))continue;
   bool blocked=false;
   foreach(var k in b)if(k.Key!=8&&k.Key!=0&&(k.Key>8)!=stripe&&Gap(ghost,e.aim,k.Value)<D+2){blocked=true;break;}
   if(blocked)continue;
   foreach(var k in b){
    if(k.Key==0||k.Key==8||(k.Key>8)!=stripe)continue;
    // Distance from this ball to a short, nearly straight final approach.
    double distance=Gap(ghost-axis*160,ghost-axis*660,k.Value);
    double value=distance/920+Math.Max(0,105-RailGap(k.Value))/190+Math.Max(0,9-e.margin)/18;
    if(value>=best)continue;
    for(int j=0;j<6;j++){
     var target=Tuple.Create(k.Value,j);
     Entry outLine;
     if(!cache.TryGetValue(target,out outLine))cache[target]=outLine=FindEntry(k.Value,j);
     if(outLine==null||outLine.margin<3)continue;
     V behind=k.Value-(outLine.aim-k.Value).unit()*D;
     if(!OnCloth(behind))continue;
     bool open=true;
     foreach(var p in b)if(p.Key!=0&&(p.Key==8||(p.Key>8)!=stripe)&&Gap(behind,outLine.aim,p.Value)<D+2){open=false;break;}
     if(open)best=Math.Min(best,value+(k.Value-outLine.aim).len()/2800);
    }
   }
  }
  return best;
 }
 // Keep different opening shots and routes to the key ball alive even when
 // many neighboring tip settings happen to have the same nominal score.
 static List<Leave> SpreadChoices(List<Leave> ordered,int width){
  var unique=ordered.GroupBy(n=>n.zone).Select(g=>g.First()).ToList();
  var representatives=unique.GroupBy(n=>new {first=n.line.shots[0].ball,next=n.id})
    .Select(g=>g.First()).Take(width/3);
  return representatives.Concat(unique).Distinct().Take(width).ToList();
 }
 // Completed routes always lead. An unresolved rail ball with no viable
 // leave should not win just because its easy supporting balls went first.
 static double RouteValue(Route r){
  if(r.stable==0)return 0;
  if(r.shots[r.stable-1].ball==8)return 10;
  double score=r.stable;
  score-=Math.Min(r.stable-.25,r.trappedPenalty);
  for(int i=0;i<r.stable;i++){
   if(r.shots[i].freed==0||r.opened[i]<.65*r.through[i])continue;
   score+=.8*r.opened[i]/r.through[i]/(1+i*.3);
   break;
  }
  return score;
 }
 // A stable prefix can end with no playable continuation. Check where the
 // cue actually comes to rest under error, without crediting a hypothetical pot.
 static Route AssessLeave(Dictionary<int,V> start,Route r){
  if(r.stable==0||r.shots.Last().ball==8||r.practice)return r;
  bool stripe=r.shots.First().ball>8;
  var cache=new Dictionary<Tuple<V,int>,Entry>();
  int reached=0;double total=0;
  for(int i=0;i<Trials&&reached<32;i++){
   var b=start;
   int j=0;
   foreach(var planned in r.shots){
    var actual=Attempt(b,planned,validation[i,j++]);
    if(actual==null){b=null;break;}
    b=After(b,actual);
   }
   if(b==null)continue;
   reached++;
   var move=new Leave();
   var cost=NextShot(move,b,stripe,cache,2);
   if(move.id>0)total+=Math.Max(0,1-cost/4);
  }
  r.continuation=reached==0?0:total/reached;
  int trapped=RailProblems(r.balls,stripe);
  if(trapped!=0){
   int support=r.balls.Keys.Count(i=>i!=0&&i!=8&&(i>8)==stripe&&(trapped&(1<<i))==0);
   // With only one support ball left there is only one chance to break out.
   r.trappedPenalty=support==0?2.5:support==1?.9:.25;
   if(support<=1)r.stopReason="仍有贴库难球，后续路线不稳";
  }
  if(r.shots.Count==1&&r.continuation<.35&&r.shots[0].freed==0)
   r.stopReason="进球后难接下一杆，建议考虑防守";
  return r;
 }
}
