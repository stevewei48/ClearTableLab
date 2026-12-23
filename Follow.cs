using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

partial class Desk {
 class Part {
  public int first;
  public Route route;
  public Dictionary<int,V> start;
 }
 readonly List<Part> parts=new List<Part>();
 CancellationTokenSource followJob;
 string followError;
 Part CurrentPart {get{return parts.Last(p=>p.first<=playing);}}
 Shot CurrentStroke {get{var p=CurrentPart;return p.route.shots[playing-p.first];}}
 bool WaitingForNext {get{return followJob!=null&&playing+1==sequence.Length;}}
 void CancelFollow(){
  if(followJob!=null)followJob.Cancel();
  followJob=null;
 }
 void ReturnToStroke(){
  if(!tuning&&CurrentPart.first>0){
   var part=CurrentPart;
   ClosePlayer();ResetPlan();
   balls=part.start;plans=new List<Route>{part.route};step=playing-part.first;
  }else{step=playing;ClosePlayer();}
 }
 void SetContinuous(bool on){
  continuous=on;
  if(!on){CancelFollow();return;}
  if(Finished&&playing+1<sequence.Length)PlayShot(playing+1);
  else Follow();
 }
 async void Follow(){
  if((challenge&&(withErrors||Numbered))||!continuous||opening||(!challenge&&tuning)||followJob!=null||sequence==null||followError!=null)return;
  var last=sequence.Last();
  var start=last.Frame(last.duration);
  if(!start.ContainsKey(0)||!start.ContainsKey(8))return;
  var pose=(Rotation[])last.orientations.Clone();
  bool group=challenge?rackGroup:stripe;
  int level=Engine.AimLevel;
  var job=followJob=new CancellationTokenSource();
  Route tail=null;
  var clips=new List<Film>();
  try{
   await Task.Run(()=>{
    int old=Engine.AimLevel;var token=Engine.breakToken;
    try{
     Engine.AimLevel=level;Engine.breakToken=job.Token;
     job.Token.ThrowIfCancellationRequested();
     int left=start.Keys.Count(i=>i!=0&&i!=8&&(i>8)==group);
     tail=left<=4?Engine.FinishStudy(start,group):Engine.Solve(start,group).FirstOrDefault();
     if(tail==null||tail.shots.Count==0)tail=Engine.AttackAgain(start,group);
     if(tail==null)return;
     var table=start;
     foreach(var shot in tail.shots){
      job.Token.ThrowIfCancellationRequested();
      if(!shot.Special&&!Engine.MovingClear(table,shot))return;
      var f=Engine.Replay(table,shot,pose);
      var end=f.Frame(f.duration);
      var expected=Engine.After(table,shot);
      if(!end.ContainsKey(0)||end.ContainsKey(shot.ball)||end.Count!=expected.Count||
         expected.Any(k=>!end.ContainsKey(k.Key)||(end[k.Key]-k.Value).len()>.005))return;
      clips.Add(f);table=end;pose=f.orientations;
     }
    }finally{Engine.breakToken=token;Engine.AimLevel=old;}
   },job.Token);
  }catch(OperationCanceledException){return;}
  catch(Exception ex){System.Diagnostics.Trace.WriteLine(ex);if(job==followJob)followError="续算失败，可按停位重算";}
  finally{job.Dispose();}
  if(IsDisposed||job!=followJob)return;
  followJob=null;
  if(followError==null&&clips.Count>0&&clips.Count==tail.shots.Count){
   bool resume=Finished&&!paused&&playing+1==sequence.Length;
   parts.Add(new Part{first=sequence.Length,start=start,route=tail});
   sequence=sequence.Concat(clips).ToArray();
   if(resume)PlayShot(playing+1);
   else Follow();
  }else if(followError==null)followError="未找到可接续的路线";
  Invalidate();
 }
}

