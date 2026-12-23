using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;

partial class Engine {
 public static int LearnedPolicy {get{return AimLevel==5?2:0;}}
 public class Batch {
  public int[] stops=new int[4];
  public int oldWins,newWins,controlWins,changed;
  internal Model model;
  public bool Better {get{return newWins>oldWins&&newWins>=controlWins;}}
 }
 // Generate a playable three-stroke exercise without selecting on noisy outcomes.
 static Route Exercise(Dictionary<int,V> start,Random rng){
  var cache=new Dictionary<Tuple<V,int>,List<Entry>>();
  var beam=new List<Route>{new Route{balls=start}};
  for(int j=0;j<3;j++){
   var next=new List<Route>();
   foreach(var r in beam){
    var shots=Options(r,false,false,Kind.Standard,false,0,cache)
     .Where(s=>!s.Special&&!s.Bank&&s.moved.Count==0&&s.angle<56&&s.rails<=2&&Difficulty(r.balls,s)<1.15)
     .OrderBy(s=>s.cost+rng.NextDouble()*.8)
     .GroupBy(s=>new {s.ball,x=(int)(s.path.Last().x/150),y=(int)(s.path.Last().y/150)})
     .Take(6).Select(g=>g.First());
    foreach(var shot in shots){
     if(!MovingClear(r.balls,shot))continue;
     var child=new Route{shots=new List<Shot>(r.shots){shot},balls=After(r.balls,shot),adjust=true};
     if(j==2)return child;
     next.Add(child);
    }
   }
   beam=next.OrderBy(r=>rng.Next()).Take(6).ToList();
   if(beam.Count==0)break;
  }
  return null;
 }
 public static Batch Train(int seed,int level,CancellationToken token,Action<int> progress){
  var old=breakToken;int prev=AimLevel;
  try{
   breakToken=token;AimLevel=level;
   var model=Current(level).Copy();
   var result=new Batch{model=model};
   var rng=new Random(seed);
   double[] fit=null;
   for(int layout=0;layout<75;layout++){
    Route r=null;Dictionary<int,V> b=null;
    for(int attempt=0;r==null;attempt++){
     token.ThrowIfCancellationRequested();
     if(attempt>=500)throw new InvalidOperationException("无法生成练习球形");
     b=new Dictionary<int,V>();
     foreach(int id in new[]{0,1,2,8,10,11}){
      V p;
      do{p=new V(rng.Next(100,2440),rng.Next(100,1170));}while(b.Values.Any(v=>(v-p).len()<D+10));
      b[id]=p;
     }
     r=Exercise(b,rng);
    }
    r.policy=LearnedPolicy;
    bool test=layout>=50;
    var options=Alternatives(b,r);
    var noise=Samples(rng.Next());
    Route[] candidates=null;
    if(test){
     Evaluate(b,r,true);
     candidates=new[]{SelectFinish(b,options,model.active),SelectFinish(b,options,fit),r};
     if(candidates[0]!=candidates[1])result.changed++;
    }else options=options.OrderBy(a=>rng.Next()).ToList();
    for(int k=0;k<(test?3:10);k++){
     var opt=options[k%options.Count];
     var line=test?candidates[k]:opt.route;
     int won=0;
     for(int i=0;i<(test?50:20);i++){
      token.ThrowIfCancellationRequested();
      var table=b;
      for(int j=0;j<3;j++){
       Shot a=Execute(table,line,j,noise[i,j]);
       if(a==null){
        if(!test)result.stops[Execute(table,line,j,new ErrorSample())==null?0:j+1]++;
        break;
       }
       if(a.ball==8){won++;break;}
       table=After(table,a);
      }
     }
     if(!test)model.Observe(opt.x,won/20.0);
     else if(k==0)result.oldWins+=won;else if(k==1)result.newWins+=won;else result.controlWins+=won;
    }
    if(layout==49)fit=model.Fit();
    progress(test?10000+(layout-49)*150:(layout+1)*200);
   }
   model.batches++;
   if(result.Better)model.active=fit;
   return result;
  }finally{breakToken=old;AimLevel=prev;}
 }
}
