using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;

partial class Desk {
 readonly Random breakNoise=new Random();
 int actualPower;
 double actualOffset;
 V actualTip;
 Film RandomBreak(Random random){
  // Independent triangular errors, concentrated near the requested stroke.
  actualOffset=offset+2.4*(random.NextDouble()-random.NextDouble());
  actualPower=Math.Max(20,Math.Min(100,breakPower+(int)Math.Round(3*(random.NextDouble()-random.NextDouble()))));
  V tip=new V(breakSide+.12*(random.NextDouble()-random.NextDouble()),breakSpin+.12*(random.NextDouble()-random.NextDouble()));
  if(tip.len()>Math.Sqrt(8))tip=tip.unit()*Math.Sqrt(8);
  actualTip=tip;
  return Engine.Break(cueSpot,actualOffset,actualPower,tip.y,tip.x,hardBreak,Numbered?CurrentRack():null);
 }
 bool challenge,rackGroup,withErrors;
 int savedCompleted,savedWins,savedStreak,savedRecord;
 string savedResult;
 void SwitchMode(int mode){
  if(withErrors==(mode==1))return;
  withErrors=mode==1;
  string swap=lastIQ;lastIQ=otherIQ;otherIQ=swap;
  int a=completed,b=wins,c=streak,d=record;string e=previousResult;
  completed=savedCompleted;wins=savedWins;streak=savedStreak;record=savedRecord;previousResult=savedResult;
  savedCompleted=a;savedWins=b;savedStreak=c;savedRecord=d;savedResult=e;
  SyncScores(null,false,null,null);
 }
 Route rackRoute;
 Dictionary<int,V> rackStart;
 int completed,wins,streak,record;
 string outcome,previousResult,rackStop;
 readonly Stopwatch intermission=new Stopwatch();
 void EndChallenge(){
  BeginBreak();
 }
 void ResetStats(){
  if(useScores){SyncScores(null,true,null,null);return;}
  streak=record=completed=wins=0;previousResult=lastIQ=null;
 }
 void StartChallenge(){
  SyncScores(null,false,null,null);
  outcome=null;challenge=true;NextRack();
 }
 void NextRack(){
  if(Numbered&&outcome!=null)rackSeed=breakNoise.Next();
  ClearPlayback();
  dryPractice=false;opening=true;outcome=null;intermission.Reset();
  StartFilm(RandomBreak(breakNoise));
 }
 void ScoreRack(bool won,string reason){
  if(outcome!=null)return;
  if(numberedSingle||Numbered&&!dryPractice&&(reason==GoldenNine||reason==EarlyNine)){
   outcome=reason;roundIQ=reason==GoldenNine?"开球直接胜":reason==EarlyNine?"合法进 9 号":PlaybackIQ(won,rackGroup,out iqHint);
   if(reason==GoldenNine||reason==EarlyNine)iqHint="本局不计入连清统计";
   intermission.Restart();return;
  }
  lastIQ=PlaybackIQ(won,rackGroup,out iqHint);
  if(dryPractice){
   reason=won?"空冲后清台 · 不计炸清":reason==EarlyNine?"空冲后拼进 9 号":"空冲续打 · "+reason;
   won=false;
  }
  completed++;
  if(won){wins++;record=Math.Max(record,++streak);}else streak=0;
  previousResult=outcome=reason;
  SyncScores(won,false,reason,lastIQ);
  intermission.Restart();
 }
 static string BreakFault(Dictionary<int,V> end){
  if(!end.ContainsKey(0))return "母球落袋";
  if(!end.ContainsKey(8))return "冲球黑八落袋";
  return end.Count==16?"冲球未进球":null;
 }
 void ChallengeTick(){
  if(!challenge||paused||!Finished)return;
  if(outcome!=null){
   if(!numberedSingle&&intermission.ElapsedMilliseconds>=3200)NextRack();
   return;
  }
  var end=movie.Frame(movie.duration);
  if(opening){
   dryPractice=Numbered&&!numberedSingle&&end.Count==discipline+1;
   string fault=Numbered?NumberFault(end):BreakFault(end);
   if(fault!=null){ScoreRack(false,fault);return;}
   var job=reviewing;
   if(job==null||job.failed){ScoreRack(false,Numbered?"路线分析失败":"定色分析失败");return;}
   if(job.run==null){
    if(job.rescuing||job.lines==null)return;
    int pick=job.pick;
    if(pick<0){ScoreRack(false,"两组均无可靠首杆");return;}
    job.run=new Engine.RackRun{line=job.lines[pick].top,group=pick==1};
   }
   executionMiss=job.run.missed;rackStop=job.run.reason;
   if(job.run.line.shots.Count==0){
    rackGroup=job.run.group;
    if(!executionMiss&&TryAttack(end,true))return;
    ScoreRack(false,rackStop??"无可行首杆");return;
   }
   ClearPlayback();
   rackRoute=job.run.line;rackStart=job.table;rackGroup=job.run.group;
   PlayShot(0);
   return;
  }
  if(playing+1<sequence.Length){PlayShot(playing+1);return;}
  if(WaitingForNext)return;
  if(CurrentStroke.live!=null){FinishAttack(end);return;}
  bool clear=Numbered?CurrentStroke.ball==9&&end.Count==1&&end.ContainsKey(0):CurrentStroke.ball==8&&end.ContainsKey(0)&&!end.ContainsKey(8)
    &&!end.Keys.Any(id=>id!=0&&(id>8)==rackGroup);
  if(!clear&&!executionMiss&&TryAttack(end,false))return;
  ScoreRack(clear,clear?(numberedSingle?"清台成功":"炸清成功"):rackStop??followError??"未清台");
 }
 void DrawChallenge(Shot shot){
  T(Numbered?discipline+" 球 · "+(numberedSingle?"自动清台":"连清挑战"):withErrors?"误差挑战":"路线连清",946,151,20,ink,true);
  if(!numberedSingle)T("第 "+(completed+(outcome==null?1:0))+" 局",1150,151,14,muted,false,true);
  T("当前连清",995,209,14,muted,false,true);
  T("最高连清",1135,209,14,muted,false,true);
  T(streak.ToString(),995,251,34,blue,true,true);
  T(record.ToString(),1135,251,34,ink,true,true);
  Divider(946,296,241);
  T("炸清 "+wins+" / "+completed,946,332,16,ink,true);
  T(completed==0?"—":(100.0*wins/completed).ToString("0.0")+"%",1153,332,16,green,true,true);
  T(dryPractice?"空冲续打练习 · 本局不计炸清":numberedSingle?"单局练习 · 本局不计入连清":withErrors?"逐杆重选 · 含出杆误差和冲球失败":"理想走位 · 含高风险试走和冲球失败",946,366,13,muted);
  Divider(946,400,241);
  string phase=opening?(Finished?(Numbered?"正在规划路线":"正在自动定色"):"随机冲球"):(Numbered?"顺序清台":rackGroup?"花色":"全色")+"  ·  第 "+(playing+1)+" 杆";
  T(outcome??phase,946,445,17,ink,true);
  if(outcome!=null)T((numberedSingle||outcome==GoldenNine||outcome==EarlyNine)?roundIQ:lastIQ,946,485,18,green,true);
  else T(opening?"力度 "+actualPower+"%   偏移 "+actualOffset.ToString("0.0")+" mm":shot.Description,946,485,15,muted);
  if(!opening&&outcome==null)T((CurrentPart.route.practice?"高风险试走  ·  ":"")+shot.Stroke+"  "+shot.power+"%",946,523,14,CurrentPart.route.practice?orange:muted);
  if(outcome!=null){
   T(iqHint,946,524,14,muted);
   T(numberedSingle?"练习结束":"即将自动开球",946,575,14,muted);
  }else if(previousResult!=null){
   T("上一局  ·  "+previousResult,946,557,13,muted);
   T(lastIQ,946,583,14,green,true);
  }
  if(Numbered)Word(scoreWarning??"先碰最小号 · 9 号收尾",946,625,242,ShowRules);
  else Word(scoreWarning??AutoBadge(),946,625,242,OpenTraining);
  if(numberedSingle&&outcome!=null){Btn("返回摆球",946,661,242,BeginBreak,true,47);return;}
  Btn(paused?"继续挑战":"暂停挑战",946,661,242,TogglePlayer,true,47);
 }
}


