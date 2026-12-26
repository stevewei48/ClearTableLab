using System;
using System.Collections.Generic;
using System.Linq;

class Film {
 public List<Impact> sounds;
 public void Sound(double time,int kind,double speed){
  if(positionsOnly||speed<50)return;
  if(sounds==null)sounds=new List<Impact>();
  sounds.Add(new Impact{time=time,kind=kind,speed=speed});
 }
 public struct Key {
  public double time;
  public V pos;
  public Rotation rotation; public Key(double t,V p){time=t;pos=p;rotation=Rotation.Identity;}
 }
 public Dictionary<int,List<Key>> tracks=new Dictionary<int,List<Key>>();
 public Dictionary<int,double> sunk=new Dictionary<int,double>();
 public int firstHit,cueRails;
 // cueRails counts escapes before contact. Only a full cushion after
 // contact is a position rail. Pocket facings do not count as a rail route.
 public int positionRails;
 public List<V> contactMarks;
 public readonly int[] pocketCode=new int[16]; // 0 = still up, otherwise pocket index + 1
 public double hitTime;
 public bool railAfterHit;
 public double duration,flightTime,peak;
 public V direction; public double sideRate; public Rotation[] orientations=new Rotation[16];
 readonly bool positionsOnly;
 public Film(Dictionary<int,V> start,V aim,Rotation[] previous=null,bool positionsOnly=false){
  this.positionsOnly=positionsOnly;
  direction=aim.unit();
  foreach(var b in start){var key=new Key(0,b.Value);if(previous!=null)key.rotation=previous[b.Key];tracks[b.Key]=new List<Key>{key};}
 }
 public void Add(int id,double time,V p,V? roll=null){
  var list=tracks[id];var last=list[list.Count-1];
  var k=new Key(time,p);
  if(positionsOnly){list.Add(k);duration=Math.Max(duration,time);return;}
  double twist=id==0?sideRate*(Math.Exp(-last.time)-Math.Exp(-time)):0;
  k.rotation=last.rotation.Advance(roll??(p-last.pos),twist);
  list.Add(k);duration=Math.Max(duration,time);
 }
 public void Segment(int id,double t,V a,V velocity,V acc,double dt,V end,V spin,V spinAcc){
  Add(id,t,a,new V());
  double prev=0;
  for(double u=.012;u<dt;u+=.012){
   Add(id,t+u,a+velocity*u+acc*(.5*u*u),(spin+spinAcc*(.5*(u+prev)))*(u-prev));
   prev=u;
  }
  Add(id,t+dt,end,(spin+spinAcc*(.5*(dt+prev)))*(dt-prev));
 } public readonly int[] cursor=new int[16]; public Dictionary<int,V> Frame(double t){
  var result=new Dictionary<int,V>();
  foreach(var pair in tracks){
   double when;
   if(sunk.TryGetValue(pair.Key,out when)&&t>=when)continue;
   var keys=pair.Value;int lo=0,hi=keys.Count;
   while(hi-lo>1){int m=(lo+hi)/2;if(keys[m].time<=t)lo=m;else hi=m;}
   cursor[pair.Key]=lo; var k=keys[lo];V p=k.pos;
   if(hi<keys.Count&&t>k.time)p=p+(keys[hi].pos-p)*((t-k.time)/(keys[hi].time-k.time));
   orientations[pair.Key]=hi<keys.Count&&t>k.time?k.rotation.Blend(keys[hi].rotation,(t-k.time)/(keys[hi].time-k.time)):k.rotation; result.Add(pair.Key,p);
  }
  return result;
 }
}

partial class Engine {
 // Pre-impact cue motion and target-ball motion use the same friction law as Travel.
 static double Straight(Film f,int id,V a,V b,double speed,double q,double time,bool timingOnly=false){
  V d=(b-a).unit();
  double length=(b-a).len();
  double acc=Math.Sign(q-speed)*Slide,dt=Math.Abs(q-speed)/(3.5*Slide);
  double slideLength=(speed+.5*acc*dt)*dt;
  if(length<=slideLength){
   dt=2*length/(speed+Math.Sqrt(Math.Max(0,speed*speed+2*acc*length)));
   if(!timingOnly)f.Segment(id,time,a,d*speed,d*acc,dt,b,d*q,d*(-2.5*acc));return time+dt;
  }
  V mid=a+d*slideLength;
  if(!timingOnly)f.Segment(id,time,a,d*speed,d*acc,dt,mid,d*q,d*(-2.5*acc));
  speed+=acc*dt;time+=dt;length-=slideLength;
  dt=2*length/(speed+Math.Sqrt(Math.Max(0,speed*speed-2*Roll*length)));
  if(!timingOnly)f.Segment(id,time,mid,d*speed,d*(-Roll),dt,b,d*speed,d*(-Roll));
  return time+dt;
 }
 [ThreadStatic] static Film scratch;
 public static Film Replay(Dictionary<int,V> start,Shot shot,Rotation[] previous=null){
  return Replay(start,shot,previous,false);
 }
 static Film Replay(Dictionary<int,V> start,Shot shot,Rotation[] previous,bool positionsOnly){
  V u=(shot.ghost-start[0]).unit();
  Film film;
  if(positionsOnly){
   if(scratch==null)scratch=new Film(Rack(new V()),u,null,true);
   film=scratch;film.duration=0;film.sunk.Clear();film.direction=u;
   foreach(var item in start){
    var track=film.tracks[item.Key];
    track.Clear();track.Add(new Film.Key(0,item.Value));
   }
  }else film=new Film(start,u,previous);
  film.Sound(0,0,Launch(shot.power));
  if(shot.Special){Trick(start,shot.ball,shot.hole,shot.spin,shot.side,shot.power,shot.entry,new ErrorSample{aim=shot.aimError,rail=shot.railError},film);return film;}
  double speed=Launch(shot.power);film.sideRate=-shot.side*.5*speed/R;
  double impactTime=Straight(film,0,start[0],shot.ghost,speed,speed*shot.spin*.6,0);
  var trace=new Shot{ball=shot.ball,normal=shot.normal,ghost=shot.ghost};
  double transfer=shot.impact*u.dot(shot.normal)*Transfer;
  film.Sound(impactTime,1,transfer);
  double arrival=Straight(film,shot.ball,start[shot.ball],shot.entry.First,transfer,0,impactTime);
  if(shot.Bank){
   double dummy;
   double speedAfter=Travel(transfer,0,(start[shot.ball]-shot.entry.bounce).len(),out dummy)*shot.entry.retention;
   film.Sound(arrival,2,speedAfter);
   arrival=Straight(film,shot.ball,shot.entry.bounce,shot.aim,speedAfter,speedAfter,arrival);
  }
  film.sunk[shot.ball]=arrival;
  if(!positionsOnly)film.Sound(arrival,3,PocketSpeed(start[shot.ball],shot.entry,transfer));
  Trace(start,trace,0,shot.ghost,u*shot.impact-shot.normal*transfer,u*(shot.ratio*shot.impact),shot.side*.5*Math.Exp(-(shot.ghost-start[0]).len()/2800),film,impactTime);
  return film;
 }
 public static Dictionary<int,V> Rack(V cue,bool tight=false){
  int[] order={1,10,3,6,8,13,12,7,15,2,5,9,4,11,14};
  var b=new Dictionary<int,V>{{0,cue}};
  int i=0;double spacing=2*R+(tight?0:.04);
  for(int row=0;row<5;row++)for(int j=0;j<=row;j++)
   b[order[i++]]=new V(.75*W+row*spacing*Math.Sqrt(.75),H/2+(j-.5*row)*spacing);
  return b;
 }
 public static V Aim(Dictionary<int,V> rack,double offset,bool aligned=false){
  if(aligned){
   V axis=(rack[1]-rack[0]).unit();
   return rack[1]-axis*Math.Sqrt(D*D-offset*offset)+new V(-axis.y,axis.x)*offset;
  }
  return rack[1]+new V(-Math.Sqrt(4*R*R-offset*offset),offset);
 }
 public static double BreakSpeed(int power,bool hard){
  return power*(hard?145.0:105.0);
 }
 // Integrate compression and release across the whole rack. Accumulate all
 // equal-and-opposite impulses before advancing any ball, independent of IDs.
 static void RackImpact(V[] p,V[] v,bool[] gone,double interval){
  int steps=(int)Math.Ceiling(interval*80000);
  double dt=interval/steps;
  var delta=new V[16];
  const double omega=14000;
  double damping=-Math.Log(2*Transfer-1)*omega/Math.PI;
  for(int k=0;k<steps;k++){
   Array.Clear(delta,0,16);
   for(int i=0;i<15;i++)if(!gone[i])for(int j=i+1;j<16;j++)if(!gone[j]){
    V gap=p[j]-p[i];
    if(gap.dot(gap)>=D*D)continue;
    double len=gap.len();
    V normal=gap*(1/len);
    double closing=(v[i]-v[j]).dot(normal);
    double force=.5*omega*omega*(D-len)+damping*closing;
    if(force<=0)continue;
    V kick=normal*(dt*force);
    delta[i]=delta[i]-kick;delta[j]=delta[j]+kick;
   }
   for(int i=0;i<16;i++){
    v[i]=v[i]+delta[i];
    p[i]=p[i]+v[i]*dt;
   }
  }
 }
 public static Film Break(V cue,double offset,int power,double spin,double side=0,bool hard=false,Dictionary<int,V> custom=null){
  var rack=custom??Rack(cue,hard);
  return FreeRoll(rack,Aim(rack,offset,hard)-cue,BreakSpeed(power,hard),spin,side,hard,null);
 }
 // Overlap corrections must respect rails and jaws just like velocity steps.
 static V ConstrainShift(V start,V shift){
  V end=start+shift;
  if(Inside(start)&&Inside(end))return end;
  double len=shift.len();
  if(len<1e-10)return start;
  V dir=shift*(1/len);
  var hit=Sweep(start,dir,len+.00001);
  if(hit.distance>len)return end;
  return start+dir*Math.Max(0,hit.distance-.00001);
 }
 static void SeparateAtRail(V[] positions,int i,int j,V shift){
  V a=positions[i],b=positions[j];
  if(Inside(a-shift)&&Inside(b+shift)){positions[i]=a-shift;positions[j]=b+shift;return;}
  V left=ConstrainShift(a,shift*(-1)),right=ConstrainShift(b,shift);
  // Resolve a blocked displacement on the ball with room to move.
  V remainder=shift*2-((right-b)+(a-left));
  if(remainder.dot(remainder)>1e-14){
   if((a-left).len()<(right-b).len())right=ConstrainShift(right,remainder);
   else left=ConstrainShift(left,remainder*(-1));
  }
  positions[i]=left;positions[j]=right;
 }
 // Before a normal stroke's first collision only the cue is moving.
 // Solve the closest contact on its ray, including intervening balls.
 // A discrete overlap would change the cut as a function of frame phase.
 static void FirstContact(Film f,V[] p,V[] v,V[] q,bool[] gone,double speed,double spin,ref double english,bool endOnly){
  V u=f.direction;
  double distance=Sweep(p[0],u,W+H).distance;
  int id=0;
  for(int i=1;i<16;i++)if(!gone[i]){
   V delta=p[i]-p[0];double along=delta.dot(u);
   double disc=D*D-delta.dot(delta)+along*along;
   if(along<=0||disc<=1e-8)continue;
   double at=Math.Max(0,along-Math.Sqrt(disc));
   if(at<distance){distance=at;id=i;}
  }
  if(id==0||distance<.0001)return;
  double rotation,hit=Travel(speed,spin,distance,out rotation);
  if(hit<=1)return;
  V contact=p[0]+u*distance,n=(p[id]-contact).unit();
  V impulse=n*(Transfer*hit*u.dot(n));
  f.hitTime=Straight(f,0,p[0],contact,speed,spin,0,endOnly);
  f.firstHit=id;f.Sound(f.hitTime,1,impulse.len());
  if(!endOnly)f.Add(id,f.hitTime,p[id]);
  p[0]=contact;v[0]=u*hit-impulse;v[id]=impulse;q[0]=u*rotation;
  english*=Math.Exp(-distance/2800);
 }
 internal static Film FreeRoll(Dictionary<int,V> rack,V direction,double speed0,double spin,double side,bool hard,Rotation[] previousPose,bool endOnly=false,bool precise=false){
  var f=new Film(rack,direction,previousPose,endOnly);
  V[] p=new V[16],v=new V[16],q=new V[16];
  bool[] gone=new bool[16];
  for(int i=0;i<16;i++)gone[i]=!rack.TryGetValue(i,out p[i]);
  v[0]=f.direction*speed0;q[0]=v[0]*(spin*.38);
  double english=side*.5;f.sideRate=-english*v[0].len()/R; V[] rotationStep=new V[16];
  int hz=hard?2400:1200;
  double dt=1.0/hz;
  f.Sound(0,0,v[0].len());
  if(precise&&!hard)FirstContact(f,p,v,q,gone,speed0,spin*.38*speed0,ref english,endOnly);
  double offset=f.hitTime;
  bool packed=hard;
  for(int tick=1;tick<=hz*60;tick++){
   if((tick&255)==0)breakToken.ThrowIfCancellationRequested();
   double time=offset+tick*dt;
   int head=0;
   if(packed&&!gone[0]){
    double reach=D+v[0].len()*dt;
    for(int j=1;j<16;j++)if(!gone[j]&&(p[j]-p[0]).len()<=reach){head=j;break;}
   }
   if(head!=0){
    packed=false;
    int window=hz/300;
    double begin=(tick-1)*dt;
    for(int i=0;i<16;i++){
     if(gone[i])continue;
     if(f.tracks[i].Last().time<begin)f.Add(i,begin,p[i],rotationStep[i]);
     rotationStep[i]=new V();
    }
    f.Sound(begin,4,v[0].len());
    f.firstHit=head;f.hitTime=begin;
    RackImpact(p,v,gone,window*dt);
    english*=.72;
    tick+=window-1;
    for(int i=0;i<16;i++)if(!gone[i])f.Add(i,tick*dt,p[i],q[i]*(window*dt));
    continue;
   }
   for(int i=0;i<16;i++){
    if(gone[i]||(endOnly&&v[i].dot(v[i])==0&&q[i].dot(q[i])==0))continue;
    V previous=p[i],oldQ=q[i]; V slip=v[i]-q[i];double speed=v[i].len();
    double t=Math.Min(dt,slip.len()/(3.5*Slide));
    V dv=slip.unit()*(-Slide*t);
    p[i]=p[i]+(v[i]+dv*.5)*t;v[i]=v[i]+dv;q[i]=q[i]-dv*2.5;
    if(t<dt){
     speed=v[i].len();
     double roll=Math.Min(dt-t,speed/Roll);
     dv=v[i].unit()*(-Roll*roll);
     p[i]=p[i]+(v[i]+dv*.5)*roll;
     q[i]=v[i]=speed<=Roll*(dt-t)?new V():v[i]+dv;
    }
    rotationStep[i]=rotationStep[i]+(oldQ+q[i])*(dt*.5); if(i==0&&english!=0)english*=Math.Exp(-(p[i]-previous).len()/1600); if(!Inside(p[i])||!Inside(previous)){
     V move=p[i]-previous;double length=move.len();
     var wall=Sweep(previous,move.unit(),length);
     if(wall.distance<length){
      p[i]=previous+move.unit()*wall.distance;
      if(wall.hole>=0){f.Sound(time,3,v[i].len());gone[i]=true;f.sunk[i]=time;f.pocketCode[i]=wall.hole+1;f.Add(i,time,p[i]);continue;}
      V n=wall.normal;
      if(v[i].dot(n)<0){
       if(f.firstHit!=0)f.railAfterHit=true;else if(i==0)f.cueRails++;
       if(i==0&&f.firstHit!=0&&!wall.jaw){
        f.positionRails++;
        if(!endOnly&&precise){
         if(f.contactMarks==null)f.contactMarks=new List<V>();
         f.contactMarks.Add(p[0]);
         f.Add(0,time,p[0],rotationStep[0]);rotationStep[0]=new V();
        }
       }
       f.Sound(time,2,-v[i].dot(n));
       if(precise&&!hard){
        // Match the planner's normal shots and one-cushion bank model.
        v[i]=CushionVelocity(v[i],n,i==0?english:0);
        q[i]=i==0?q[i]*.62:v[i];
        if(i==0)english*=.45;
       }else{
        double incoming=v[i].len();
        v[i]=v[i]*.94-n*(1.71*v[i].dot(n));q[i]=q[i]*.62;
        if(i==0&&english!=0){
         v[i]=v[i]-new V(-n.y,n.x)*(english*Math.Min(incoming,850)*.27);
         english*=.45;
        }
       }
       p[i]=p[i]+n*.0001;
      }
     }
    }
   }
   bool eventFrame=false;
   if(!packed)for(int pass=0;pass<8;pass++){
    bool contact=false;
    for(int i=0;i<15;i++)if(!gone[i])for(int j=i+1;j<16;j++)if(!gone[j]){
     V gap=p[j]-p[i];if(gap.dot(gap)>=4*R*R)continue;
     V n=gap.unit(),shift=n*((2*R-gap.len()+.0001)*.5);
     SeparateAtRail(p,i,j,shift);
     double rel=(v[i]-v[j]).dot(n);
     if(rel>120)f.Sound(time,1,rel);
     if(rel>0){if(i==0&&f.firstHit==0){f.firstHit=j;f.hitTime=time;}if(i==0)english*=.72;V impulse=n*(rel*Transfer);v[i]=v[i]-impulse;v[j]=v[j]+impulse;}
     eventFrame=contact=true;
    }
    if(!contact)break;
   }
   // Separate residual compression for display without adding spurious
   // impulses to the next integration step in a dense rack.
   V[] frame=p;
   if(eventFrame){
    frame=(V[])p.Clone();
    for(int pass=0;pass<10;pass++){
     bool changed=false;
     for(int i=0;i<15;i++)if(!gone[i])for(int j=i+1;j<16;j++)if(!gone[j]){
      V gap=frame[j]-frame[i];
      if(gap.dot(gap)>=D*D)continue;
      V shift=gap.unit()*((D-gap.len()+.0001)*.5);
      SeparateAtRail(frame,i,j,shift);changed=true;
     }
     if(!changed)break;
    }
   }
   if(eventFrame||tick%(hz/120)==0){
    bool moving=false;
    for(int i=0;i<16;i++)if(!gone[i]&&(v[i].len()>1||q[i].len()>1)){moving=true;break;}
    if(!endOnly||!moving||tick==hz*60)
     for(int i=0;i<16;i++)if(!gone[i]){
      f.Add(i,time,frame[i],rotationStep[i]);rotationStep[i]=new V();
     }
    if(!moving)break;
   }
  }
  return f;
 }
}










