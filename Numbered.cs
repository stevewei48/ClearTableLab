using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

partial class Desk {
 static readonly int[] games={8,4,6,9};
 int discipline=8,rackSeed=42;
 bool numberedSingle,dryPractice;
 string roundIQ;
 const string GoldenNine="冲进 9 号 · 直接胜";
 bool Numbered {get{return discipline!=8;}}
 Dictionary<int,V> CurrentRack(){return Engine.NumberRack(cueSpot,discipline,rackSeed);}
 void SetDiscipline(int n){
  if(n==discipline)return;
  if((n==9)!=(discipline==9))SwapNineBreak();
  discipline=n;rackSeed=breakNoise.Next();
  completed=wins=streak=record=savedCompleted=savedWins=savedStreak=savedRecord=0;
  lastIQ=otherIQ=previousResult=savedResult=null;
  SyncScores(null,false,null,null);
 }
 void ShowRules(){
  MessageBox.Show(this,(discipline==9?"强力切冲：加大力度，优先把球堆打散，2 号的直攻机会会减少。控 1 走 2：偏侧切冲，争取 1 号进下中袋并留出 2 号直攻线。稳冲 1 号：减小力度，降低母球落袋风险。点选预设可恢复整套参数，实际落点随出杆误差变化。\n\n":"")+(discipline==4?"1、2、3、9 号，菱形，9 号在尾部。":discipline==6?"1 至 5 和 9 号，三角形，9 号在底排中间。":"1 至 9 号，菱形，9 号居中，2 号在尾部。")+
   "\n\n1 号在前。先碰最小号，可传进其他普通球，随后重新判断最小号，9 号收尾。母球落袋判失败。冲进 9 号直接胜，连清统计保持不变。"+
   "\n\n自动清台为单局练习，空冲也继续。连清挑战空冲后自动续打练习。空冲仍中断连清，续打清台不计炸清。练习不判过线、碰库数量或推球。","中式 "+discipline+" 球 · 单人练习");
 }
 string NumberFault(Dictionary<int,V> b){
  if(!b.ContainsKey(0))return "母球落袋";
  if(!b.ContainsKey(9))return GoldenNine;
  return null;
 }
}

partial class Engine {
 internal static Dictionary<int,V> NumberRack(V cue,int count,int seed){
  int[] rows=count==4?new[]{1,2,1}:count==6?new[]{1,2,3}:new[]{1,2,3,2,1};
  int[] ids=count==4?new[]{1,2,3,9}:count==6?new[]{1,2,3,4,9,5}:new[]{1,3,4,5,9,6,7,8,2};
  var free=Enumerable.Range(1,count-1).Where(i=>ids[i]!=9&&(count!=9||ids[i]!=2)).ToArray();
  var random=new Random(seed);
  for(int k=free.Length-1;k>0;k--){
   int a=free[k],b=free[random.Next(k+1)],tmp=ids[a];ids[a]=ids[b];ids[b]=tmp;
  }
  var rack=new Dictionary<int,V>{{0,cue}};
  int index=0;
  for(int i=0;i<rows.Length;i++)for(int j=0;j<rows[i];j++)
   rack.Add(ids[index++],new V(.75*W+(i-(count==9?2:0))*D*Math.Sqrt(.75),H/2+(j-.5*(rows[i]-1))*D));
  return rack;
 }
 static int MinimumBall(Dictionary<int,V> b){return b.Keys.Where(x=>x>0).Min();}
 static int CueZone(V p){return (int)(p.x/95)+32*(int)(p.y/95);}
 // Rank the next legal ball separately so its estimated cost is not charged twice.
 static Route OrderedPlan(Dictionary<int,V> table,int depth,int width){
  var best=new Route{balls=table};
  var beam=new List<Route>{best};
  var cache=new Dictionary<Tuple<V,int>,List<Entry>>();
  var direct=new Dictionary<Tuple<V,int>,Entry>();
  for(int step=0;step<depth;step++){

   var choices=new List<Tuple<double,Route,Shot,Route>>();
   foreach(var parent in beam){
    var b=parent.balls;
    int id=MinimumBall(b);
    var ordinary=Options(parent,false,false,Kind.Standard,false,0,cache,true,0,3.5,true,id);
    foreach(var s in ordinary.Concat(OrderedCombos(b,id)).Concat(JumpAttacks(b,id))){
     double cost=parent.cost+Difficulty(b,s)+s.angle*s.angle/3600+.11*s.rails+.07*Math.Abs(s.side)+(s.Special?.85:s.Bank?.5:0);
     var next=After(b,s);
     int found;
     double leave=s.ball==9?0:Lanes(next,false,direct,out found,MinimumBall(next));
     var child=new Route{balls=next,cost=cost};
     choices.Add(Tuple.Create(cost+1.5*leave,child,s,parent));
    }
   }
   var zones=new HashSet<int>();
   var nextBeam=new List<Route>();
   foreach(var pick in choices.OrderBy(x=>x.Item1)){
    var child=pick.Item2;
    int zone=CueZone(child.balls[0]);
    zone+=512*pick.Item3.ball;
    if(zones.Contains(zone))continue;
    var source=pick.Item4;
    if(!MovingClear(source.balls,pick.Item3))continue;
    zones.Add(zone);
    child.shots=new List<Shot>(source.shots){pick.Item3};
    nextBeam.Add(child);
    if(pick.Item3.ball==9||nextBeam.Count>=width)break;
   }
   if(nextBeam.Count==0)break;
   beam=nextBeam;best=beam[0];
   if(best.balls.Count==1)break;
  }
  return best;
 }
 internal static RackRun OrderedRun(Dictionary<int,V> table,bool realistic,int seed){
  var run=new RackRun();
  if(!realistic)run.line=OrderedPlan(table,table.Count-1,8);
  else{
   var noise=Samples(seed);
   run.line.balls=table;
   while(table.Count>1){
    var plan=OrderedPlan(table,Math.Min(3,table.Count-1),5);
    if(plan.shots.Count==0)break;
    var shot=Attempt(table,plan.shots[0],noise[run.line.shots.Count,0]);
    if(shot==null||!MovingClear(table,shot)){run.missed=true;run.reason="出杆偏差 · 未进球";return run;}
    run.line.shots.Add(shot);
    run.line.balls=table=After(table,shot);
   }
  }
  if(run.line.balls.Count>1)run.reason=MinimumBall(run.line.balls)+" 号暂无可行路线";
  return run;
 }
}
