using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;

partial class Engine {
 // Accumulate normal equations across batches. Keep the deployed coefficients
 // separate so an unsuccessful batch still supplies observations for later fits.
 const int Dim=13;
 internal class Model {
  internal long batches;
  internal double[,] gram=new double[Dim,Dim+1];
  internal double[] active;
  internal Model Copy(){return new Model{batches=batches,gram=(double[,])gram.Clone(),active=active};}
  internal void Observe(double[] x,double y){
   for(int i=0;i<Dim;i++){
    for(int j=0;j<Dim;j++)gram[i,j]+=x[i]*x[j];
    gram[i,Dim]+=x[i]*y;
   }
  }
  internal double[] Fit(){
   double[,] a=(double[,])gram.Clone();
   for(int i=0;i<Dim;i++)a[i,i]+=i==0?.001:2;
   for(int i=0;i<Dim;i++){
    double pivot=a[i,i];
    for(int k=i;k<=Dim;k++)a[i,k]/=pivot;
    for(int j=0;j<Dim;j++)if(j!=i){
     double m=a[j,i];
     for(int k=i;k<=Dim;k++)a[j,k]-=m*a[i,k];
    }
   }
   return Enumerable.Range(0,Dim).Select(i=>a[i,Dim]).ToArray();
  }
 }
 static readonly Model[] models=new Model[9];
 internal static string modelDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClearTableLab-Share-20261221");
 static string ModelFile(int level){return Path.Combine(modelDir,level>5?"rack-v1-"+(level-3)+".bin":"finish-v1-"+level+".bin");}
 internal static void ReloadModel(int level){lock(models)models[level]=null;}
 internal static Model Current(int level){
  lock(models){
   if(models[level]!=null)return models[level];
   var m=new Model();
   string path=ModelFile(level);
   Stream input=File.Exists(path)?File.OpenRead(path):level==5||level==8?typeof(Engine).Assembly.GetManifestResourceStream(level==8?"rack-v1.bin":"finish-v1.bin"):null;
   if(input!=null){
    using(var r=new BinaryReader(input)){
     m.batches=r.ReadInt64();
     for(int i=0;i<Dim;i++)for(int j=0;j<=Dim;j++)m.gram[i,j]=r.ReadDouble();
     if(r.ReadBoolean())m.active=Enumerable.Range(0,Dim).Select(i=>r.ReadDouble()).ToArray();
    }
   }
   return models[level]=m;
  }
 }
 internal static void SaveModel(int level,Model m){
  lock(models){
   Directory.CreateDirectory(modelDir);
   string path=ModelFile(level),tmp=path+".tmp";
   using(var w=new BinaryWriter(File.Create(tmp))){
    w.Write(m.batches);
    foreach(double v in m.gram)w.Write(v);
    w.Write(m.active!=null);
    if(m.active!=null)foreach(double v in m.active)w.Write(v);
   }
   if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
   models[level]=m;
  }
 }
 static double[] Features(Dictionary<int,V> table,Route r){
  double[] x=new double[Dim];x[0]=1;
  for(int i=0;i<r.shots.Count;i++){
   var s=r.shots[i];
   if(i>=r.shots.Count-3){
    int j=i-r.shots.Count+3;
    var u=(s.ghost-table[0]).unit();
    double speed=PocketSpeed(table[s.ball],s.entry,s.impact*u.dot(s.normal)*Transfer);
    double risk=Difficulty(table,s);
    x[1+j]=Math.Min(2,risk);
    x[4+j]=Math.Max(0,1-speed/820);
    x[7]+=s.angle/60;
    x[8]+=s.rails;
    x[9]+=Math.Abs(s.spin)+Math.Abs(s.side);
    x[10]+=Math.Pow(Math.Min(2,risk),2);
    x[11]+=s.power/100.0;
    if(j<2)x[12]+=(s.path.Last()-s.ghost).len()/1000;
   }
   table=After(table,s);
  }
  return x;
 }
 class OptionScore {public Route route;public double[] x;}
 static List<OptionScore> Alternatives(Dictionary<int,V> b,Route source){
  var options=new List<OptionScore>{new OptionScore{route=source,x=Features(b,source)}};
  for(int i=source.shots.Count-3;i<source.shots.Count;i++){
   foreach(int d in new[]{-8,-4,3,7,13,19,-1,1,-2,2}){
    Route alt=Variant(b,source,i,Math.Abs(d)>2?d:0,Math.Abs(d)<=2?d*.32:0,0);
    if(alt==null||alt.shots.Skip(i).Any(s=>s.angle>Math.Max(50,source.shots.Max(a=>a.angle)+4)))continue;
    alt.adjust=source.adjust;alt.policy=source.policy;
    options.Add(new OptionScore{route=alt,x=Features(b,alt)});
   }
  }
  return options;
 }
 static double Prediction(OptionScore a,double[] w){
  double v=0;for(int i=0;i<Dim;i++)v+=a.x[i]*w[i];return v;
 }
 static Route LearnedFinish(Dictionary<int,V> b,Route source){
  if(source.success==0||source.shots.Count<3||source.shots.Last().ball!=8||source.shots.Any(s=>s.Special)||source.success>=Trials*.98)return source;
  double[] w;
  try{w=Current(AimLevel).active;}catch(IOException){return source;}catch(UnauthorizedAccessException){return source;}
  if(w==null)return source;
  return SelectFinish(b,Alternatives(b,source),w);
 }
 static Route SelectFinish(Dictionary<int,V> b,List<OptionScore> options,double[] w){
  Route original=options[0].route;
  if(w==null)return original;
  var best=options.OrderByDescending(a=>Prediction(a,w)).First().route;
  if(best==original)return original;
  Evaluate(b,best,true);
  if(best.stable!=best.shots.Count||best.success<=original.success)return original;
  return best;
 }
}




