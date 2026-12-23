using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

partial class Desk {
 volatile string duelTraining="等待自我对战";
 double duelBias;
 static string PolicyPath {get{return Path.Combine(Engine.modelDir,"nine-policy.txt");}}
 static double ReadBias(){
  double value;
  try{
   if(double.TryParse(File.ReadAllText(PolicyPath),System.Globalization.NumberStyles.Float,
      System.Globalization.CultureInfo.InvariantCulture,out value)&&Math.Abs(value)<=.36)return value;
  }catch(IOException){}catch(UnauthorizedAccessException){}
  return 0;
 }
 // Identical opening, opponent and noise sequence for both strategies.
 // Alternate which side uses the candidate to avoid favouring either style.
 internal static int PracticeRack(int seed,int side,double candidate,double reference,CancellationToken token){
  token.ThrowIfCancellationRequested();
  var rng=new Random(seed);
  var d=new NineDuel{rack=rng.Next(40)};
  d.Begin();d.Resolve(DuelBreak(rng));
  for(int i=0;!d.over&&i<64;i++){
   token.ThrowIfCancellationRequested();
   var policy=new MatchPlan(d,d.player==side?candidate:reference);
   var t=Engine.DuelPlay(d.table,d.player==1,d.hand,rng.Next(1,int.MaxValue),d.escapeStreak,policy);
   if(!ValidDuelFrame(t.film))throw new InvalidDataException();
   d.Resolve(t);
  }
  if(!d.over)throw new InvalidDataException();
  return d.score[side]-d.score[1-side];
 }
 int ComparePolicy(int seed,int pairs,double next,CancellationToken token){
  int gain=0;
  for(int i=0;i<pairs;i++){
   trainingGate.Wait(token);
   duelTraining=(pairs==8?"自我对战":"独立复测")+" "+(i+1)+" / "+pairs;
   int original=PracticeRack(seed+i,i%2,duelBias,duelBias,token);
   int trial=PracticeRack(seed+i,i%2,next,duelBias,token);
   gain+=trial-original;
  }
  return gain;
 }
 void TrainDuel(CancellationToken token){
  using(var mutex=new Mutex(false,"Local\\ClearTableLab.DuelTrain.v1")){
   try{if(!mutex.WaitOne(0))return;}catch(AbandonedMutexException){}
   int oldLevel=Engine.AimLevel;var oldToken=Engine.breakToken;
   try{
    Engine.breakToken=token;Engine.AimLevel=5;
    duelBias=ReadBias();
    var rng=new Random(Guid.NewGuid().GetHashCode());
    double next=duelBias+(rng.Next(2)==0?-.12:.12);
    if(Math.Abs(next)>.36)next=duelBias-Math.Sign(duelBias)*.12;
    if(ComparePolicy(rng.Next(1,900000000),8,next,token)<=0){duelTraining="对照未提升，保留原策略";return;}
    int gain=ComparePolicy(rng.Next(1000000000,2000000000),16,next,token);
    if(gain<=0){duelTraining="复测未提升，保留原策略";return;}
    token.ThrowIfCancellationRequested();
    Directory.CreateDirectory(Engine.modelDir);
    File.WriteAllText(PolicyPath+".tmp",next.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
    if(File.Exists(PolicyPath))File.Replace(PolicyPath+".tmp",PolicyPath,null);else File.Move(PolicyPath+".tmp",PolicyPath);
    duelBias=next;duelTraining="16 组复测净增 "+gain+" 分，下场生效";
   }finally{Engine.AimLevel=oldLevel;Engine.breakToken=oldToken;mutex.ReleaseMutex();}
  }
 }
 async void TrainDuelLoop(){
  var token=trainingLife.Token;
  while(!token.IsCancellationRequested){
   try{
    if(trainingGate.IsSet)await Task.Factory.StartNew(()=>{
     Thread.CurrentThread.Priority=ThreadPriority.BelowNormal;TrainDuel(token);
    },token,TaskCreationOptions.LongRunning,TaskScheduler.Default);
   }catch(OperationCanceledException){return;}
   catch(Exception ex){duelTraining="训练稍后重试";System.Diagnostics.Trace.WriteLine(ex);if(token.IsCancellationRequested)return;}
   try{await Task.Delay(30000,token);}catch(OperationCanceledException){return;}
  }
 }
}
