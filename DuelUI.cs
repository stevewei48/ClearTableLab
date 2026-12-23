using System;
using System.Threading;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Desk {
 NineDuel duel;
 DuelStroke duelTurn;
 Task<DuelStroke> duelJob;
 CancellationTokenSource duelCancel;
 bool duelFast,settled;
 int invalidTurns;
 readonly System.Diagnostics.Stopwatch duelClock=new System.Diagnostics.Stopwatch();
 int shooter;
 double waitDuel;
 string duelError,highlightLabel;
 bool autoSlow=true,slow;
 double slowTime,slowEnd;
 void SlowSwitch(){
  autoSlow=!autoSlow;
  if(!autoSlow){slow=false;if(duel.Done)ticker.Stop();}
 }
 void SlowMoment(){
  if(duelFast||!autoSlow||highlightLabel==null)return;
  double moment=movie.duration;
  if(movie.sunk.Count>0){
   moment=0;foreach(var t in movie.sunk.Values)moment=Math.Max(moment,t);
  }
  slowEnd=Math.Min(movie.duration,moment+.22);
  slowTime=Math.Max(0,moment-1.05);slow=true;
 }
 static DuelStroke DuelBreak(Random rng){
  var preset=nineDefault;
  var rack=Engine.NumberRack(preset.cue,9,rng.Next());
  double shift=preset.shift+2.4*(rng.NextDouble()-rng.NextDouble());
  int power=preset.power+(int)Math.Round(3*(rng.NextDouble()-rng.NextDouble()));
  double side=preset.side+.12*(rng.NextDouble()-rng.NextDouble());
  double spin=preset.spin+.12*(rng.NextDouble()-rng.NextDouble());
  return new DuelStroke{power=power,action="控 1 走 2",film=Engine.Break(preset.cue,shift,power,spin,side,true,rack)};
 }
 void BeginDuel(){
  ClosePlayer();drag=-1;adjust=Adjust.None;duelError=null;
  clipFailure=false;invalidTurns=0;duel=new NineDuel{level=Engine.AimLevel,bias=ReadBias()};duelCancel=new CancellationTokenSource();
  StartDuelRack();
 }
 void StopDuel(){
  if(duelCancel!=null){duelCancel.Cancel();duelCancel.Dispose();duelCancel=null;}
  StopAnalysis();CancelPreview();aiming=lobby=false;aimDrag=0;slow=false;highlightLabel=null;duel=null;duelTurn=null;duelJob=null;duelFast=false;
 }
 DuelStroke MatchBreak(){
  var rng=new Random(duel.seed);
  if(!duel.eight)return DuelBreak(rng);
  var cue=new V(580,570+rng.Next(131));
  return new DuelStroke{power=92,action="中八开球",reason="正面冲散球堆",film=Engine.Break(cue,rng.NextDouble()*5-2.5,92,.25,0,true)};
 }
 void StartDuelRack(){
  duel.Begin();duel.seed=breakNoise.Next(1,int.MaxValue);Checkpoint();if(HumanTurn){PrepareHuman();return;}StartTurn(MatchBreak());
 }
 void StartTurn(DuelStroke s){
  slow=false;highlightLabel=null;duelTurn=s;shooter=duel.player;settled=false;waitDuel=0;
  opening=duel.stroke==0;StartFilm(s.film);
 }
 void QueueDuel(){
  var b=duel.table;bool defend=!duel.Attack(duel.player),hand=duel.hand;
  int streak=duel.escapeStreak;
  var token=duelCancel.Token;int seed=duel.seed,level=duel.level;
  var plan=new MatchPlan(duel,duel.bias);var current=duel;
  duelClock.Restart();
  duelJob=Task.Run(()=>{
   int old=Engine.AimLevel;var prev=Engine.breakToken;
   try{
    Engine.AimLevel=level;Engine.breakToken=token;
    token.ThrowIfCancellationRequested();
    if(current.eight)return Engine.EightPlay(current);
    return Engine.DuelPlay(b,defend,hand,seed,streak,plan);
   }finally{Engine.AimLevel=old;Engine.breakToken=prev;}
  },token);
 }
 static bool ValidDuelFrame(Film f){
  if(double.IsNaN(f.duration)||double.IsInfinity(f.duration)||f.duration<=0)return false;
  foreach(var p in f.Frame(f.duration).Values)
   if(double.IsNaN(p.x)||double.IsNaN(p.y)||!Engine.OnCloth(p))return false;
  return true;
 }
 void RetryDuelTurn(){
  duelError=null;duel.seed=breakNoise.Next(1,int.MaxValue);Checkpoint();
  if(HumanTurn){PrepareHuman();return;}
  if(duel.stroke==0)StartTurn(MatchBreak());
  else{settled=true;waitDuel=0;QueueDuel();ticker.Start();}
 }
 void DuelTick(double dt){
  if(aiming||paused||duelError!=null||drill&&settled)return;
  if(slow){
   slowTime+=dt*.5;
   if(duelFast||slowTime>=slowEnd){slow=false;if(duel.Done)ticker.Stop();}
   return;
  }
  if(duel.Done)return;
  if(!settled){
   elapsed=duelFast?wind+movie.duration:elapsed+dt*rate;
   if(!Finished&&!double.IsNaN(movie.duration)&&!double.IsInfinity(movie.duration))return;
   // Reject a broken simulation before awarding a foul or changing the table.
   if(!ValidDuelFrame(movie)){
    Quiet();
    if(++invalidTurns==1){RetryDuelTurn();return;}
    duelError="球位异常 · 本杆未计分";ticker.Stop();return;
   }
   var snapshot=duel.human&&shooter==0&&!drill?Lesson.Snapshot(duel):null;
   invalidTurns=0;settled=true;duel.Resolve(duelTurn);Quiet();
   if(duel.human&&shooter==0)ReviewHuman();
   if(drill){FinishDrill();return;}
   if(snapshot!=null)SaveLesson(snapshot);
   duel.seed=breakNoise.Next(1,int.MaxValue);KeepHighlight();Checkpoint();SlowMoment();
   if(duel.Done){if(!slow)ticker.Stop();return;}
   if(!duel.over&&!HumanTurn)QueueDuel();
   if(slow)return;
  }
  waitDuel+=dt;
  if(!duelFast&&waitDuel<(duel.over?1.8:.52)/Math.Min(2,rate))return;
  if(duel.over){StartDuelRack();return;}
  if(HumanTurn){PrepareHuman();return;}
  if(!duelJob.IsCompleted){
   if(duelClock.Elapsed.TotalSeconds>8){
    duelCancel.Cancel();duelCancel.Dispose();duelCancel=new CancellationTokenSource();
    duelError="本杆计算超时 · 可重试";ticker.Stop();
   }
   return;
  }
  if(duelJob.IsFaulted||duelJob.IsCanceled){
   System.Diagnostics.Trace.WriteLine(duelJob.Exception);
   duelError="计算中断，点击重试";ticker.Stop();return;
  }
  StartTurn(duelJob.Result);duelJob=null;
 }
 void PauseDuel(){
  if((duel.Done&&!slow)||duelError!=null)return;
  paused=!paused;watch.Restart();SyncAudio();
 }
 void DuelHeader(){
  if(drill){DrillHeader();return;}
  T(duel.eight?"中八人机对战":duel.human?"九球人机对战":"九球 AI 对战",35,41,23,ink,true);
  T("第 "+duel.rack+" / "+duel.rounds+" 局",213,42,16,muted);
  T(slow?"精彩慢放 · ½×":duel.Done?"全场结束":paused?"已暂停":duelFast?"快速模拟中":aiming?"轮到你了":duel.human&&duel.stroke>0?duel.Name(duel.player)+" 上手":duel.Name((duel.rack-1)%2)+" 开球",duel.human?329:380,42,14,blue,true);
  if(duel.human)Word(saveError?"存档异常":"思路点评",555,41,115,CoachLog);
  else Word(saveError?"存档异常":"九球训练",555,41,115,()=>DuelDialog((saveError?"自动存档失败，请检查本地目录。\n":"")+(trainingGate.IsSet?duelTraining:"训练已暂停")+"\n\n五档 AI 使用相同开球和误差序列，轮换攻防角色。8 组自我对战筛选攻守阈值，另用 16 组复测。总净胜分提高才在下场应用。本场阈值修正 "+duel.bias.ToString("+0.00;-0.00;0.00")+"。","九球自我对战"));
  if(duel.human)Word(lessonError?"复盘未存":"复盘训练",455,41,102,()=>OpenStudy(false));
  Word(clipFailure?"回放保存失败":"精彩回放",686,41,120,OpenHighlights);
  Word("计分规则",814,41,106,ShowDuelRules);
  Word(audible?"音效 开":"音效 关",951,41,90,()=>{audible=!audible;SyncAudio();});
  Word(duel.Done?"返回首页":"退出对战",1090,41,113,ClosePlayer);
  Divider(30,82,1180);
 }
 void DuelDialog(string text,string title){
  bool resume=ticker.Enabled;
  ticker.Stop();Quiet();
  try{MessageBox.Show(this,text,title);}finally{watch.Restart();if(resume)ticker.Start();SyncAudio();}
 }
 void ShowDuelRules(){
  if(duel.eight){
   DuelDialog("本模式采用休闲规则，按胜局数决胜，轮流开球。开球有进继续，黑八复位，开球不定色。之后合法进球按首颗入袋球定色。\n\n先碰本组球，进本组球继续。母球落袋、首碰错误、没碰球或碰球后无进球也没碰库，对手获自由球。\n\n清完本组后另打一杆黑八，任意袋有效。提前进黑八或进黑八同时犯规判负。","中八人机对战 · 规则");return;
  }
  DuelDialog("共 "+duel.rounds+" 局，双方轮流开球。总分高者胜，同分为平局。\n\n大金 +10    开球进球后连续清完，最后打进 9 号。\n小金 +7    接手时 1 号仍在台，连续清到 9 号。开球进球后连续进攻提前传进 9 号也算小金。\n冲进 9 号 +7    合法开球直接进 9 号，单独统计。\n普胜 +4    其他合法打进 9 号的情况。\n\n先碰最小号。母球落袋、先碰错球、未碰球或碰球后既没进球也没碰库，每人每局累计前两犯各送对手 1 分和自由球。第三犯对手只得 2 分，本局结束，不再加普胜分。犯规进 9 号要复位。空冲换手，不判过线或推球。\n\n强攻 AI 连续解球从第 2 次起增加瞄准误差，正常出杆或换局重置。精彩回放在本机保存。","九球 AI 对战 · 计分规则");
 }
 void DuelLog(){
  using(var dialog=new Form{Text="逐局战报 · "+duel.Name(0)+" 在前，"+duel.Name(1)+" 在后",Width=535,Height=560,StartPosition=FormStartPosition.CenterParent})
  using(var list=new ListBox{Dock=DockStyle.Fill,Font=Font}){
   list.Items.AddRange(duel.history.ToArray());dialog.Controls.Add(list);
   bool resume=ticker.Enabled;ticker.Stop();Quiet();
   try{dialog.ShowDialog(this);}finally{watch.Restart();if(resume)ticker.Start();SyncAudio();}
  }
 }
 void DrawDuel(){
  if(drill){DrawDrill();return;}
  var d=duel;
  T(d.Name(0),988,156,17,blue,true,true);T(d.Name(1),1146,156,17,green,true,true);
  T(d.score[0].ToString(),988,207,38,blue,true,true);T(":",1066,205,25,muted,true,true);
  T(d.score[1].ToString(),1146,207,38,green,true,true);
  Divider(946,250,241);
  string[] labels={"胜局","普胜  +4","小金  +7","大金  +10","冲进 9 号  +7","三犯获胜  +2","犯规次数","防守杆数","本局犯规"};
  if(d.eight)labels=new[]{"胜局","球组","本组剩余","累计犯规","防守杆数","本局犯规"};
  for(int row=0;row<labels.Length;row++){
   int y=269+row*30;
   T(labels[row],1066,y,14,muted,false,true);
   for(int i=0;i<2;i++){
    if(d.eight){
     string value8=row==0?d.wins[i].ToString():row==1?d.GroupName(i):row==2?(d.group<0||d.table==null?"—":d.table.Keys.Count(k=>NineDuel.Colour(k)==d.GroupOf(i)).ToString()):row==3?d.fouls[i].ToString():row==4?d.defences[i].ToString():d.rackFouls[i].ToString();
     T(value8,973+186*i,y,15,ink,true,true);continue;
    }
    int value=row==0?d.wins[i]:row==6?d.fouls[i]:row==7?d.defences[i]:row==8?d.rackFouls[i]:d.counts[i,row-1];
    T(value.ToString(),966+200*i,y,16,row==8&&value>=2?"C33228":ink,true,true);
   }
  }
  if(d.eight&&d.notes.Count>0){T("上杆点评",949,457,14,green,true);Word("查看详情",1080,457,100,CoachLog);T(lastThought,949,493,14,ink);}
  Divider(946,530,241);
  T(d.Done?d.Verdict:d.over?"本局结束":settled&&HumanTurn?"准备上手":d.Name(settled?d.player:shooter)+(settled?"  思考中":"  出杆"),1066,566,19,ink,true,true);
  T(d.last==""?"共 "+d.rounds+" 局 · "+(d.rounds==1?"你先开球":"轮流开球"):d.last,1066,609,13,muted,false,true);
  if(d.history.Count>0)Word("逐局战报",945,641,110,DuelLog);
  Word(autoSlow?"慢放 开":"慢放 关",1060,641,118,SlowSwitch);
  if(d.Done)Btn("再战 "+d.rounds+" 局",946,669,241,()=>{if(d.human)HumanLobby();else BeginDuel();},true,46);
  else if(duelError!=null)Btn("重试本杆",946,669,241,RetryDuelTurn,true,46);
  else{
   Btn(paused?"继续":"暂停",946,669,94,PauseDuel,false,46);
   if(d.human)Btn(slow?"跳过慢放":settled?"继续比赛":"跳过本杆",1049,669,138,SkipStroke,true,46);
   else Btn(duelFast?"恢复动画":"快进至终场",1049,669,138,()=>{duelFast=!duelFast;paused=false;watch.Restart();SyncAudio();},true,46);
  }
  T(duelError??(slow?highlightLabel+" · 慢放":settled?d.report:(d.hand?"自由球 · ":d.Attack(shooter)&&duelTurn.escape&&d.escapeStreak>0?"连续解球 ×"+(d.escapeStreak+1)+" · ":"")+duelTurn.action),38,657,21,ink,true);
  T("第 "+(d.stroke+(settled?0:1))+" 杆   ·   "+d.Name(shooter)+"   ·   力度 "+duelTurn.power+"%",38,704,15,muted);
  string caption=duelTurn.reason??"控 1 走 2，争取留下直攻线路";
  if(settled&&d.eight&&d.over)caption=d.report;
  else if(settled&&duel.wasFoul)caption=d.over?"累计三犯，本局结束":"对方获得自由球";
  else if(settled&&highlightLabel!=null)caption=highlightLabel+(clipFailure?" · 回放保存失败":" · 已收录精彩回放");
  else if(settled&&d.over)caption=d.Done?d.Verdict:"本局结束，下一局轮换开球";
  T(caption,38,737,14,green);
  if(!d.Done){
   T("播放速度",540,657,14,muted);
   double[] speeds={.5,1,2,4,8};
   Segments(536,682,350,new[]{"½×","1×","2×","4×","8×"},duelFast?-1:Array.IndexOf(speeds,rate),i=>{duelFast=false;rate=speeds[i];SyncAudio();},38);
  }else T(d.rounds+" 局完赛   ·   "+d.Verdict,548,686,21,blue,true);
 }
}
