using System;
using System.Collections.Generic;
using System.Threading;
using System.Linq;
partial class Engine {
 internal class RackBatch {
  public Model model;
  public int before,candidate,locked,eligible,miss,blocked,practice,practiceWins;
  public bool improved {get{return candidate>before;}}
 }
 internal static double[] RackWeights(int level){
  try{return Current(level+3).active;}catch(System.IO.IOException){return null;}catch(UnauthorizedAccessException){return null;}
 }
 internal static RackBatch TrainRack(int level,int seed,CancellationToken token,Action<int> progress){
  int prev=AimLevel;var old=breakToken;
  try{
   AimLevel=level;breakToken=token;
   var r=new RackBatch{model=Current(level+3).Copy()};
   double[] w=r.model.active,fit=null;
   var rng=new Random(seed);var explore=new Random(seed^7123);
   for(int i=0;i<192;i++){
    token.ThrowIfCancellationRequested();
    var f=Break(new V(550,rng.Next(315,956)),rng.NextDouble()*20-10,rng.Next(85,101),rng.NextDouble()-.5,0,i%2==0);
    var b=f.Frame(f.duration);
    if(i==128)fit=r.model.Fit();
    if(b.Count<16&&b.ContainsKey(8)&&b.ContainsKey(0)){
     if(i<128){
      r.practice++;
      var game=PlayRack(b,rng.Next(),w,false,explore);
      if(game.won)r.practiceWins++;
      else if(game.history.Count>game.line.shots.Count)r.miss++;else r.blocked++;
      for(int j=0;j<game.history.Count;j++){
       int remaining=game.line.shots.Count-j;
       double reward=game.won?1:.60*(1-Math.Pow(.72,remaining));
       r.model.Observe(game.history[j],reward);
      }
     }else{
      r.eligible++;
      int error=rng.Next();
      if(PlayRack(b,error,w,true).won)r.locked++;
      if(PlayRack(b,error,w).won)r.before++;
      if(PlayRack(b,error,fit).won)r.candidate++;
     }
    }
    progress(i+1);
   }
   r.model.batches++;
   if(r.improved)r.model.active=fit;
   return r;
  }finally{AimLevel=prev;breakToken=old;}
 }
}
