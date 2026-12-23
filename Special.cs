using System;
using System.Collections.Generic;
using System.Linq;

enum Kind { Standard, Combo, Kiss, Jump }

partial class Engine {
 const double D=2*R;
 static bool Contact(V from,V dir,V center,out double distance){
  V offset=center-from;
  double along=offset.dot(dir),disc=D*D-offset.dot(offset)+along*along;
  distance=along-Math.Sqrt(Math.Max(0,disc));
  return along>0&&disc>0&&distance>1;
 }
 static bool Fly(Dictionary<int,V> balls,int id,Shot s,V u,double length,double speed,
                 double degrees,Film film,out double impact,out double q,out double time){
  impact=q=time=0;
  double pitch=degrees*Math.PI/180,vx=speed*Math.Cos(pitch),vz=speed*Math.Sin(pitch);
  double flight=2*vz/9810,range=vx*flight;
  V cue=balls[0];s.landing=cue+u*range;s.height=vz*vz/19620;
  if(range<160||range>length-85||s.height>200||!Inside(s.landing)||RailGap(cue)<15)return false;
  bool obstacle=false;
  foreach(var k in balls){
   if(k.Key==0||k.Key==id)continue;
   V delta=k.Value-cue;
   if(Gap(cue,s.ghost,k.Value)>=D+2)continue;
   obstacle=true;
   double projection=delta.dot(u);
   if(projection<85||projection>range-65)return false;
   // Test 3D center distance around each obstruction, allowing a small margin.
   for(double x=projection-60;x<=projection+60;x+=2){
    double z=4*s.height*(x/range)*(1-x/range);
    V gap=delta-u*x;
    if(gap.dot(gap)+z*z<(D+3)*(D+3))return false;
   }
  }
  if(!obstacle&&!balls.Any(k=>k.Key!=0&&k.Key!=id&&Gap(cue,s.landing,k.Value)<D+15))return false;
  if(!Clear(balls,id,s.landing,s.ghost))return false;
  double landed=vx*.80,roll=landed*(.16+.22*s.spin);
  impact=Travel(landed,roll,length-range,out q);
  if(impact<=0)return false;
  if(film!=null){
   film.flightTime=flight;film.peak=s.height;
   film.Segment(0,0,cue,u*vx,new V(),flight,s.landing,u*roll,new V());
   time=Straight(film,0,s.landing,s.ghost,landed,roll,flight);
  }
  return true;
 }
 static Shot Trick(Dictionary<int,V> b,int id,int h,double spin,double side,int power,Entry e,ErrorSample err,Film film=null){
  bool combo=e.style==Kind.Combo,jump=e.style==Kind.Jump;
  int first=combo?e.other:id,second=combo?id:e.other;
  V cue=b[0],obj=b[first],n;
  if(jump)n=(e.aim-obj).unit();
  else if(combo){
   V target=b[id]-(e.aim-b[id]).unit()*D;
   n=(target-obj).unit();
  }else{
   V line=b[second]-obj;
   double offset=e.setting*D/line.len();
   V axis=line.unit();
   n=axis*Math.Sqrt(Math.Max(0,1-offset*offset))+new V(-axis.y,axis.x)*offset;
  }
  V ghost=obj-n*D,u=(ghost-cue).unit();
  double approach=(ghost-cue).len();
  if(approach<5||u.dot(n)<.48)return null;
  var s=new Shot{aimError=err.aim,railError=err.rail,entry=e,ball=id,hole=h,power=power,spin=spin,side=side,aim=e.aim,margin=e.margin};
  if(err.aim!=0){
   double deviation=Spread(b,u,approach,s)*err.aim*(jump?1.85:1)/approach;
   u=(u+new V(-u.y,u.x)*deviation).unit();
   if(!Contact(cue,u,obj,out approach))return null;
   ghost=cue+u*approach;n=(obj-ghost).unit();
  }
  if(!OnCloth(ghost)||u.dot(n)<.48||Sweep(cue,u,approach).distance<approach-.001)return null;
  s.ghost=ghost;s.normal=n;
  double speed=Launch(power),impact,q,time=0;
  if(film!=null)film.sideRate=-side*.5*speed/R;
  if(jump){
   if(!Fly(b,id,s,u,approach,speed,e.setting+err.rail*48,film,out impact,out q,out time))return null;
  }else{
   if(!Clear(b,first,cue,ghost))return null;
   impact=Travel(speed,speed*spin*.60,approach,out q);
   if(impact<=0)return null;
   if(film!=null)time=Straight(film,0,cue,ghost,speed,speed*spin*.60,0);
  }
  double transfer=impact*u.dot(n)*Transfer;
  if(film!=null)film.Sound(time,1,transfer);
  V retained=u*impact-n*transfer;
  s.impact=impact;s.ratio=q/impact;
  s.angle=Math.Acos(Math.Min(1,u.dot(n)))*180/Math.PI;
  s.initial=Separation(retained,n);
  var fixedBalls=new Dictionary<int,V>(b);fixedBalls.Remove(first);fixedBalls.Remove(second);
  if(jump){
   if(!Trace(fixedBalls,s,id,obj,n*transfer,new V(),0,film,time,h))return null;
  }else{
   V other=b[second];double dist;
   if(!Contact(obj,n,other,out dist)||dist>650||Sweep(obj,n,dist).distance<dist-.001)return null;
   V point=obj+n*dist,contact=(other-point).unit();
   double objectSpin,arrive=Travel(transfer,0,dist,out objectSpin);
   if(arrive<160||!Clear(fixedBalls,first,obj,point))return null;
   if(film!=null)time=Straight(film,first,obj,point,transfer,0,time);
   V transmitted=contact*(arrive*n.dot(contact)*Transfer),remaining=n*arrive-transmitted;
   if(film!=null)film.Sound(time,1,transmitted.len());
   if(combo){
    if(!Trace(fixedBalls,s,id,other,transmitted,new V(),0,film,time,h))return null;
    if(!Trace(fixedBalls,s,first,point,remaining,n*objectSpin,0,film,time))return null;
    s.moved[first].Insert(0,obj);
   }else{
    if(!Trace(fixedBalls,s,id,point,remaining,n*objectSpin,0,film,time,h))return null;
    if(!Trace(fixedBalls,s,second,other,transmitted,new V(),0,film,time))return null;
    s.objectPath.Insert(0,obj);
   }
  }
  // The cue starts its post-impact motion at the first collision.
  double cueTime=film==null?0:film.tracks[0].Last().time;
  if(!Trace(fixedBalls,s,0,ghost,retained,u*q,side*.5*Math.Exp(-approach/2800),film,cueTime))return null;
  if(!jump&&(s.path.Last()-s.moved[e.other].Last()).len()<D)return null;
  if(film!=null&&!Separate(film,id,e.other))return null;
  s.aim=s.objectPath.Last();
  var mouth=mouths[h];
  double clearance=double.MaxValue;
  for(int i=1;i<s.objectPath.Count;i++){
   V a=s.objectPath[i-1],z=s.objectPath[i];
   clearance=Math.Min(clearance,Math.Min(Gap(a,z,mouth.left),Gap(a,z,mouth.right))-R-mouth.radius);
  }
  s.margin=clearance;
  s.cost=2.7+approach/1200+s.angle*s.angle/1200+power/60.0+s.rails*.35+(jump?1.2:0);
  return s;
 }
 // Check for unmodelled second contacts between moving balls on the replay timeline.
 static bool Separate(Film f,int id,int other){
  int[] all=other==0?new[]{0,id}:new[]{0,id,other};
  for(int i=0;i<all.Length;i++)for(int j=i+1;j<all.Length;j++){
   if(!SeparatedPair(f,all[i],all[j]))return false;
  }
  return true;
 }
 static bool SeparatedPair(Film f,int first,int second){
   var a=f.tracks[first];var b=f.tracks[second];
   double end=f.duration,t1,t2;
   if(f.sunk.TryGetValue(first,out t1))end=t1;
   if(f.sunk.TryGetValue(second,out t2))end=Math.Min(end,t2);
   int m=0,k=0;
   V previous=a[0].pos-b[0].pos;
   while(m<a.Count-1||k<b.Count-1){
    double t=Math.Min(m+1<a.Count?a[m+1].time:double.MaxValue,k+1<b.Count?b[k+1].time:double.MaxValue);
    if(t>end)break;
    V gap=Position(a,ref m,t)-Position(b,ref k,t);
    if(Gap(previous,gap,new V())<D-.01)return false;
    previous=gap;
   }
  return true;
 }
 // The fast shot trace stops tracking a displaced ball after its first
 // impulse. Reject secondary contacts that it cannot resolve consistently.
 internal static bool MovingClear(Dictionary<int,V> table,Shot s){
  var f=Replay(table,s,null,true);
  if(!SeparatedPair(f,0,s.ball))return false;
  foreach(var a in s.moved.Keys){
   if(!SeparatedPair(f,0,a)||!SeparatedPair(f,s.ball,a))return false;
   foreach(var b in s.moved.Keys)if(b>a&&!SeparatedPair(f,a,b))return false;
  }
  return true;
 }
 static V Position(List<Film.Key> keys,ref int i,double t){
  while(i+1<keys.Count&&keys[i+1].time<=t)i++;
  if(i+1==keys.Count)return keys[i].pos;
  return keys[i].pos+(keys[i+1].pos-keys[i].pos)*((t-keys[i].time)/(keys[i+1].time-keys[i].time));
 }
 static Shot Checked(Dictionary<int,V> b,int id,int h,double spin,double side,int power,Entry e){
  var s=Trick(b,id,h,spin,side,power,e,new ErrorSample());
  if(s==null)return null;
  return Trick(b,id,h,spin,side,power,e,new ErrorSample(),new Film(b,s.ghost-b[0],null,true));
 }
 static Entry Spec(Entry baseEntry,Kind type,int other,double setting){
  return new Entry{aim=baseEntry.aim,margin=baseEntry.margin,style=type,other=other,setting=setting};
 }
 static IEnumerable<Shot> Extras(Dictionary<int,V> b,List<int> ids,Kind mode,bool deep){
  foreach(int id in ids)for(int h=0;h<6;h++){
   V obj=b[id];
   var e=FindEntry(obj,h);
   bool direct=e!=null;
   if(!direct)e=new Entry{aim=mouths[h].drop};
   V ghost=obj-(e.aim-obj).unit()*D;
   if(direct&&(mode==Kind.Jump||mode==Kind.Standard)){
    if(!Clear(b,id,b[0],ghost)&&Clear(b,id,obj,e.aim)&&OnCloth(ghost)){
     foreach(int degrees in new[]{25,32,39})foreach(int p in new[]{36,42,48,54,60,66,72,78,84}){
      var s=Checked(b,id,h,0,0,p,Spec(e,Kind.Jump,0,degrees));
      if(s!=null)yield return s;
     }
    }
   }
   if(mode==Kind.Jump)continue;
   if(direct&&(mode==Kind.Combo||mode==Kind.Standard)&&id!=8&&Clear(b,id,obj,e.aim)){
    foreach(int first in ids){
     if(first==id||(b[first]-ghost).len()>580||(ghost-b[first]).unit().dot((e.aim-obj).unit())<.60)continue;
     var combo=Spec(e,Kind.Combo,first,0);
     foreach(int p in new[]{23,29,35,39,42,46,50,54,60,72})foreach(int spin in new[]{0,-1,1}){
      var s=Checked(b,id,h,spin,0,p,combo);
      if(s!=null)yield return s;
     }
    }
   }
   if(mode==Kind.Combo)continue;
   foreach(var k in b){
    if(k.Key==0||k.Key==8||k.Key==id)continue;
    V leg=k.Value-obj,exit=e.aim-k.Value;
    if(leg.len()<D+3||leg.len()>580||exit.len()<70||leg.unit().dot(exit.unit())<.35)continue;
    if((obj-b[0]).unit().dot(leg.unit())<.1)continue;
    double cross=leg.x*exit.y-leg.y*exit.x;
    int count=0;
    foreach(int p in new[]{30,38,46,55,67,79}){
     for(int j=0;j<48;j++){
      double tangent=(cross<0?-1:1)*(.977-j*.018);
      var s=Checked(b,id,h,0,0,p,Spec(e,Kind.Kiss,k.Key,tangent));
      if(s!=null){yield return s;count++;break;}
     }
     if(count>=(deep?3:1))break;
    }
   }
  }
 }
}
