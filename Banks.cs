using System;
using System.Collections.Generic;

partial class Engine {
 public static readonly string[] RailNames={"上库","下库","左库","右库"};
 const double BankNormal=.73,BankTangent=.87;
 static readonly V[] normals={new V(0,1),new V(0,-1),new V(1,0),new V(-1,0)};
 static readonly V[] planes={new V(0,R),new V(0,H-R),new V(R,0),new V(W-R,0)};
 // Use the center contact plane and different normal/tangential restitution.
 public static Entry BankEntry(V obj,int h,int rail){
  V normal=normals[rail],basePoint=planes[rail];
  var m=mouths[h];
  double a=(obj-basePoint).dot(normal);
  if(a<2*R||(m.drop-basePoint).dot(normal)<2*R)return null;
  Entry best=null;
  for(int i=0;i<15;i++){
   V aim=m.drop+m.across*(i%2==0?i:-i-1);
   double b=(aim-basePoint).dot(normal);
   V tangent=aim-obj-normal*(b-a);
   V bounce=obj-normal*a+tangent*(a/(a+b*BankTangent/BankNormal));
   V first=(bounce-obj).unit(),last=(aim-bounce).unit();
   if(last.dot(m.outward)<=0||first.dot(normal)>-.22)continue;
   double margin=Math.Min(Gap(bounce,aim,m.left),Gap(bounce,aim,m.right))-m.radius-R;
   if(margin<.25||best!=null&&margin<=best.margin+.01)continue;
   double leg=(bounce-obj).len();
   var hit=Sweep(obj,first,leg+.05);
   if(hit.jaw||hit.hole>=0||hit.normal.dot(normal)<.999||Math.Abs(hit.distance-leg)>.01)continue;
   if(Sweep(bounce,last,(aim-bounce).len()+.05).hole!=h)continue;
   double vn=first.dot(normal);
   best=new Entry{rail=rail,bounce=bounce,aim=aim,margin=margin,
    retention=Math.Sqrt(vn*vn*BankNormal*BankNormal+(1-vn*vn)*BankTangent*BankTangent)};
  }
  return best;
 }
 // Check both balls in the same time interval on the return leg.
 static void SetReturn(Shot shot,V obj,double speed){
  double v,q;
  double length=(shot.entry.bounce-obj).len();
  v=Travel(speed,0,length,out q);
  double slideTime=speed/(3.5*Slide),slideLength=(speed-.5*Slide*slideTime)*slideTime;
  shot.bankTime=length<=slideLength?2*length/(speed+v):slideTime+2*(length-slideLength)/(speed-Slide*slideTime+v);
  shot.rebound=v*shot.entry.retention;
  double run=(shot.aim-shot.entry.bounce).len();
  shot.dropTime=shot.bankTime+2*run/(shot.rebound+Math.Sqrt(Math.Max(0,shot.rebound*shot.rebound-2*Roll*run)));
 }
 static bool Recollision(Shot shot,V a,V vel,V acc,double start,double duration){
  double lo=Math.Max(start,shot.bankTime),hi=Math.Min(start+duration,shot.dropTime);
  if(hi<=lo)return false;
  V outDir=(shot.aim-shot.entry.bounce).unit();
  V prev=new V();
  int steps=Math.Max(1,(int)Math.Ceiling((hi-lo)/.04));
  for(int i=0;i<=steps;i++){
   double t=lo+(hi-lo)*i/steps,u=t-start,b=t-shot.bankTime;
   V relative=a+vel*u+acc*(.5*u*u)-shot.entry.bounce-outDir*(b*(shot.rebound-.5*Roll*b));
   if(i>0&&Gap(prev,relative,new V())<2*R+.5)return true;
   prev=relative;
  }
  return false;
 }
 static double PocketSpeed(V obj,Entry e,double speed){
  double q;
  if(speed<=0)return 0;
  double first=Travel(speed,0,(obj-e.First).len(),out q);
  if(!e.Bank||first<=0)return first;
  double rebound=first*e.retention;
  return Travel(rebound,rebound,(e.aim-e.bounce).len(),out q);
 }
 static IEnumerable<Entry> Lines(V obj,int h,bool onlyBank,Dictionary<Tuple<V,int>,List<Entry>> cache){
  var key=Tuple.Create(obj,h);
  List<Entry> list;
  if(!cache.TryGetValue(key,out list)){
   list=new List<Entry>();
   var entry=FindEntry(obj,h);
   if(entry!=null)list.Add(entry);
   for(int rail=0;rail<4;rail++){
    entry=BankEntry(obj,h,rail);
    if(entry!=null)list.Add(entry);
   }
   cache.Add(key,list);
  }
  foreach(var e in list)if(e.Bank||!onlyBank)yield return e;
 }
}

