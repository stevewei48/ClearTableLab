using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Desk {
 PositionCase lab;
 StrokeSetting labA,labB,initialB;
 PositionRun leftRun,rightRun;
 PositionPair pair;
 StrokeSetting? applied;
 bool labPractice,labLocked=true,labDots=true,labSeeking,labLeave,fromLab;
 int labNext,labProfile,labDrag,labSpeed=1;
 string labNote="";
 CancellationTokenSource labJob;
 readonly double[] labRates={.25,.5,1,2};
 const float labStart=842,labBar=222,labTip=775,labFirstY=493,labSecondY=570;
 double labLength {get{return leftRun==null||rightRun==null?0:wind+Math.Max(leftRun.film.duration,rightRun.film.duration);}}
 static PositionCase RailExample(){
  var b=new Dictionary<int,V>{{1,new V(1270,375)},{2,new V(1840,915)},{8,new V(420,935)},
    {12,new V(600,345)},{9,new V(1460,850)}};
  double angle=32*Math.PI/180;
  V dir=new V(Math.Sin(angle),-Math.Cos(angle));
  b[0]=b[1]+new V(0,2*Engine.R)-dir*395;
  return new PositionCase(b,dir,new StrokeSetting(50,new V(0,-1)),true,0,Engine.AimLevel,1,1,2);
 }
 void DemoLab(){OpenLab(RailExample(),null,60);}
 void ManualLab(){
  if(moveWhite||opening||!aiming)return;
  var c=new PositionCase(setup,manualDir,new StrokeSetting(manualPower,manualTip),duel.eight,duel.group,duel.level);
  OpenLab(c,s=>{
   manualPower=s.power;manualTip=s.tip;
   aimWarning="";RefreshPreview();
  });
 }
 void HistoryLab(){
  var d=current.Restore();
  OpenLab(new PositionCase(setup,current.dir,new StrokeSetting(current.power,current.tip),d.eight,d.group,d.level,0,-1,0,current.classic),null);
 }
 void RouteLab(Route r,Shot shot){
  var start=Before();
  var input=new PositionCase(start,shot.ghost-start[0],new StrokeSetting(shot.power,new V(shot.side,shot.spin)),
      true,stripe?1:0,Engine.AimLevel,shot.ball,shot.hole,step+1<r.shots.Count?r.shots[step+1].ball:0);
  OpenLab(input,s=>{
   if(plans==null||plans[choice]!=r||step>=r.shots.Count||r.shots[step]!=shot)return;
   Tune(shot);high=s.tip.y;english=s.tip.x;strength=s.power;RefreshTrial();
  });
 }
 void OpenLab(PositionCase input,Action<StrokeSetting> use,int secondPower=0){
  bool resume=ticker.Enabled;ticker.Stop();Quiet();
  try{
   using(var panel=new Desk(false,true)){
    panel.Text="清台研习室 · 走位对比";
    panel.audible=audible;
    panel.InitLab(input,use==null,secondPower);
    panel.Shown+=(sender,e)=>panel.EvaluateLab(false,secondPower==0);
    panel.FormClosing+=(sender,e)=>panel.CancelLab();
    panel.ShowDialog(this);
    var chosen=panel.applied;
    if(use!=null&&chosen.HasValue)use(chosen.Value);
   }
  }finally{watch.Restart();if(resume)ticker.Start();SyncAudio();Invalidate();}
 }
 void InitLab(PositionCase input,bool practice,int secondPower){
  lab=input;labPractice=practice;labNext=lab.suggested;
  labA=lab.original;
  int p=secondPower>0?secondPower:labA.power>84?labA.power-10:labA.power+10;
  labB=initialB=new StrokeSetting(p,labA.tip);
 }
 void ResetLab(){
  labA=lab.original;labB=initialB;labLocked=true;labNext=lab.suggested;labProfile=0;
  EvaluateLab();
 }
 void TakeLab(StrokeSetting s){
  if(!labPractice){applied=s;Close();return;}
  // Isolated drills use a memory snapshot. The normal match and its save
  // are never touched, including when practicing a previous mistake.
  var lesson=new Lesson{data=Lesson.Snapshot(lab.Match()),eight=lab.eight,dir=lab.dir,cue=lab.table[0],
    power=s.power,tip=s.tip,note="走位对比 · "+s.power+"% "+s.Label+"||"};
  bool resume=ticker.Enabled;ticker.Stop();
  try{
   using(var panel=new Desk(false,true)){
    panel.Text="清台研习室 · 独立重练";panel.drill=panel.fromLab=true;panel.audible=audible;panel.current=lesson;
    panel.RestoreTurn(lesson);panel.ShowDialog(this);
   }
  }finally{watch.Restart();if(resume)ticker.Start();}
 }
 void CancelLab(){
  if(labJob!=null){labJob.Cancel();labJob=null;}
 }
 async void EvaluateLab(bool debounce=false,bool search=false){
  CancelLab();ticker.Stop();elapsed=0;labNote="";pair=null;labSeeking=search;labLeave=false;
  labZones.Clear();
  var c=lab;var a=labA;var b=labB;int profile=labProfile,next=labNext;bool locked=labLocked;
  var job=labJob=new CancellationTokenSource();var token=job.Token;
  leftRun=rightRun=null;
  Invalidate();
  try{
   if(debounce)await Task.Delay(42,token);
   var previews=await Task.Run(()=>{
    int old=Engine.AimLevel;var prior=Engine.breakToken;
    try{
     Engine.AimLevel=c.level;Engine.breakToken=token;
     return new[]{Engine.Nominal(c,a,next),Engine.Nominal(c,b,next)};
    }finally{Engine.AimLevel=old;Engine.breakToken=prior;}
   },token);
   if(job!=labJob||IsDisposed)return;
   leftRun=previews[0];rightRun=previews[1];Invalidate();
   if(search){
    var found=await Task.Run(()=>Engine.OtherRail(c,a,locked,profile,next,token),token);
    if(job!=labJob||IsDisposed)return;
    if(found.HasValue){
     b=labB=found.Value;
     rightRun=Engine.Nominal(c,b,next);
    }else labNote=locked?"同击点未找到对照路线，可切到自由击点再试。":"没找到同目标的对照路线，保留了 B 的设置。";
    labSeeking=false;Invalidate();
   }
   if(debounce)await Task.Delay(75,token);
   var result=await Task.Run(()=>{
    var one=Engine.PositionTrials(c,a,profile,next,token);
    var two=a.power==b.power&&a.tip.Equals(b.tip)?one:Engine.PositionTrials(c,b,profile,next,token);
    return new PositionPair(one,two);
   },token);
   if(job!=labJob||IsDisposed)return;
   pair=result;leftRun=pair.a;rightRun=pair.b;
  }catch(OperationCanceledException){}
  catch(Exception ex){
   if(job==labJob)labNote="计算未完成，请调整力度重试。";
   System.Diagnostics.Trace.WriteLine(ex);
  }finally{
   if(job==labJob){labJob=null;labSeeking=false;if(!IsDisposed)Invalidate();}
   job.Dispose();
  }
 }
 void TickLab(double dt){
  elapsed=Math.Min(labLength,elapsed+dt*labRates[labSpeed]);
  if(elapsed>=labLength)ticker.Stop();
  Invalidate();
 }
 void PlayLab(){
  if(labLength<=0||labSeeking)return;
  labLeave=false;
  if(ticker.Enabled)ticker.Stop();
  else{if(elapsed>=labLength)elapsed=0;watch.Restart();ticker.Start();}
  Invalidate();
 }
 void LabNextView(){
  if(labLength<=0||labSeeking)return;
  ticker.Stop();labLeave=!labLeave;
  elapsed=labLeave?labLength:0;
  if(labLeave)labZoom=false;
  Invalidate();
 }
 void ChooseNext(){
  if(lab.choices.Length<2)return;
  int index=Array.IndexOf(lab.choices,labNext)+1;
  labNext=index>=lab.choices.Length?0:lab.choices[index];
  EvaluateLab();
 }
 void LabLock(bool locked){
  if(locked==labLocked)return;
  labLocked=locked;
  if(locked&&!labB.tip.Equals(labA.tip)){labB.tip=labA.tip;EvaluateLab();}
  else Invalidate();
 }
 void LabPower(int row,int value){
  var setting=row==0?labA:labB;
  value=Math.Max(1,Math.Min(100,value));
  if(setting.power==value)return;
  if(row==0)labA.power=value;else labB.power=value;
  EvaluateLab(true);
 }
 int LabTarget(PointF p){
  if(p.X>=labStart-16&&p.X<=labStart+labBar+16){
   if(Math.Abs(p.Y-labFirstY)<=21)return 1;
   if(Math.Abs(p.Y-labSecondY)<=21)return 2;
  }
  if(InBall(p,labTip,labFirstY,35))return 3;
  if(InBall(p,labTip,labSecondY,35))return 4;
  if(!labSeeking&&labLength>0&&Math.Abs(p.Y-702)<22&&p.X>=728&&p.X<=954)return 5;
  return 0;
 }
 void LabDown(PointF p){
  labDrag=LabTarget(p);
  if(labDrag==0)return;
  Capture=true;
  if(labDrag==5){ticker.Stop();labLeave=false;}
  LabMove(p);
 }
 void LabMove(PointF p){
  if(labDrag==5){
   elapsed=labLength*Math.Max(0,Math.Min(1,(p.X-738)/208));Invalidate();return;
  }
  if(labDrag<=2){LabPower(labDrag-1,SliderValue(p.X,labStart,labBar,1));return;}
  V t=new V(p.X-labTip,(labDrag==3?labFirstY:labSecondY)-p.Y);
  t=t.len()<=2?new V():t*(TipLimit/Math.Max(25,t.len()));
  if(Math.Abs(t.x)<.08)t.x=0;if(Math.Abs(t.y)<.08)t.y=0;
  if((labDrag==3?labA:labB).tip.Equals(t))return;
  if(labLocked||labDrag==3)labA.tip=t;
  if(labLocked||labDrag==4)labB.tip=t;
  EvaluateLab(true);
 }
 void LabHover(PointF p){
  if(labDrag!=0){LabMove(p);return;}
  int t=LabTarget(p);
  var previous=hover;hover=p;
  bool hand=buttons.Any(b=>b.Item1.Contains(p));
  Cursor=t==3||t==4?Cursors.Cross:t!=0?Cursors.SizeWE:hand?Cursors.Hand:Cursors.Default;
  if(buttons.Any(b=>b.Item1.Contains(previous)!=b.Item1.Contains(p)))Invalidate();
 }
 bool LabKey(Keys k){
  if(k==Keys.Escape)Close();
  else if(k==Keys.Space||k==Keys.Enter)PlayLab();
  else if(k==Keys.Left||k==Keys.Right)LabPower(1,labB.power+(k==Keys.Left?-1:1));
  else if(k==Keys.Up||k==Keys.Down)LabPower(0,labA.power+(k==Keys.Up?1:-1));
  else if(k==Keys.Home){ticker.Stop();elapsed=0;labLeave=false;Invalidate();}
  else if(k==Keys.End){ticker.Stop();elapsed=labLength;Invalidate();}
  else return false;
  return true;
 }
}
