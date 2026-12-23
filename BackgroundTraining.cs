using System;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
partial class Desk {
 readonly CancellationTokenSource trainingLife=new CancellationTokenSource();
 readonly ManualResetEventSlim trainingGate=new ManualResetEventSlim(true);
 readonly string[] trainingReports=new string[9];
 readonly string[] lastGain=new string[6];
 readonly long[] trainedCount=new long[9];
 volatile int requestedLevel=5,trainingProgress;
 int trainingSlot;
 string trainingIssue;
 bool trainingStarted;
 readonly object trainingSave=new object();
 readonly int[] generations=new int[9];
 void InstallTraining(){
  Shown+=(s,e)=>{StartTrainingLoop();TrainDuelLoop();};
  Disposed+=(s,e)=>{trainingLife.Cancel();trainingGate.Set();};
 }
 void ToggleTraining(){
  if(trainingGate.IsSet)trainingGate.Reset();else trainingGate.Set();
  Invalidate();
 }
 void ProgressTraining(int n){
  trainingLife.Token.ThrowIfCancellationRequested();
  trainingGate.Wait(trainingLife.Token);
  trainingProgress=n;
  if(trainingLife.Token.WaitHandle.WaitOne(8))trainingLife.Token.ThrowIfCancellationRequested();
 }
 // Only one instance writes models. Acquire and release on the same worker.
 bool TrainPairPart(int level,bool rack){
  var token=trainingLife.Token;
  var thread=Thread.CurrentThread;
  var old=thread.Priority;
  try{
   thread.Priority=ThreadPriority.BelowNormal;
   using(var mutex=new Mutex(false,"Local\\ClearTableLab.AutoTraining.v1")){
    bool owns;
    try{owns=mutex.WaitOne(0);}catch(AbandonedMutexException){owns=true;}
    if(!owns)return false;
    try{
     int slot=rack?level+3:level;
     int generation=Volatile.Read(ref generations[slot]);
     Engine.ReloadModel(slot);
     var seed=Guid.NewGuid().GetHashCode();
     if(rack){
      var t=Engine.TrainRack(level,seed,token,ProgressTraining);
      token.ThrowIfCancellationRequested();
      lock(trainingSave){
      if(generation!=generations[slot])return true;
      Engine.SaveModel(slot,t.model);
      int delta=Math.Max(0,t.candidate-t.before);
      string gain="多清 "+delta+" 局  ·  +"+(100.0*delta/64).ToString("F2")+" 个百分点";
      if(t.improved)lastGain[level]=DateTime.Now.ToString("HH:mm")+" 复测多清 "+delta+" 局";
      trainedCount[slot]=t.model.batches*128;
      trainingReports[slot]=(t.improved?"已更新，下一局生效":"保留当前策略")+"    "+gain+
       "\n复测 64 局    训练前 "+t.before+"    候选 "+t.candidate+"    固定顺序 "+t.locked+
       "\n训练 128 局    炸清 "+t.practiceWins+"    冲球失败 "+(128-t.practice)+
       "\n出杆失误 "+t.miss+"    无进攻路线 "+t.blocked;
      }
     }else{
      var t=Engine.Train(seed,level,token,ProgressTraining);
      token.ThrowIfCancellationRequested();
      lock(trainingSave){
      if(generation!=generations[slot])return true;
      Engine.SaveModel(slot,t.model);
      trainedCount[slot]=t.model.batches*10000;
      trainingReports[slot]=(t.Better?"已更新，下次分析生效":"保留当前策略")+"    候选改变选杆 "+t.changed+" / 25\n"+Gain(t)+
       "\n复测 1250 次    当前 "+t.oldWins+"    候选 "+t.newWins+"    原版 "+t.controlWins+
       "\n原路线受阻 "+t.stops[0]+"    首杆 "+t.stops[1]+"    第二杆 "+t.stops[2]+"    黑八 "+t.stops[3];
     }
     }
     return true;
    }finally{mutex.ReleaseMutex();}
   }
  }finally{thread.Priority=old;}
 }
 async void StartTrainingLoop(){
  if(trainingStarted)return;
  trainingStarted=true;
  bool rack=true;
  var token=trainingLife.Token;
  while(!token.IsCancellationRequested){
   try{
    if(!trainingGate.IsSet){await Task.Delay(350,token);continue;}
    int level=requestedLevel;
    trainingSlot=rack?level+3:level;trainingProgress=0;trainingIssue=null;
    bool ran=await Task.Factory.StartNew(()=>TrainPairPart(level,rack),token,TaskCreationOptions.LongRunning,TaskScheduler.Default);
    if(token.IsCancellationRequested)return;
    if(ran)rack=level!=requestedLevel||!rack;
    else trainingIssue="另一个窗口正在训练，稍后自动重试";
    Invalidate();
    await Task.Delay(ran?1200:6500,token);
   }catch(OperationCanceledException){return;}
   catch(Exception ex){
    trainingIssue="训练暂缓，自动重试 · "+ex.Message;
   }
   if(trainingIssue!=null){
    try{await Task.Delay(10000,token);}catch(OperationCanceledException){return;}
   }
  }
 }
 string AutoBadge(){
  if(!trainingGate.IsSet)return "后台训练已暂停";
  if(trainingIssue!=null)return "后台训练等待重试";
  string gain=lastGain[Engine.AimLevel];
  if(gain!=null)return "已更新  ·  "+gain;
  return trainingSlot>5?"整局训练  "+trainingProgress+" / 192":"收尾训练  "+trainingProgress+" / 13750";
 }
}


