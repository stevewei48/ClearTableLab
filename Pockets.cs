using System;
using System.Collections.Generic;

partial class Engine {
 // CBSA competition table specification 4.3 (2025). Radii and shelf depths
 // below are model assumptions, not dimensions supplied by the standard.
 public const double CornerWidth=84,MiddleWidth=87;
 public class Mouth {
  public V center,outward,across,left,right,drop;
  public double radius,width;
  public bool middle;
  public Mouth(int index){
   middle=index%3==1;
   width=middle?MiddleWidth:CornerWidth;
   radius=middle?20:25;
   V origin=pockets[index];
   outward=new V(index%3-1,index<3?-1:1).unit();
   across=new V(-outward.y,outward.x);
   double half=width*.5+radius;
   center=origin+outward*(middle?radius:Math.Sqrt(2)*radius-half);
   left=center-across*half;right=center+across*half;
   drop=center+outward*(middle?2:4);
  }
 }
 public static readonly Mouth[] mouths=MakeMouths();
 static Mouth[] MakeMouths(){
  var m=new Mouth[6];for(int i=0;i<6;i++)m[i]=new Mouth(i);return m;
 }
 static double CornerEnd {get{return (CornerWidth*.5+25)*Math.Sqrt(2)-25;}}
 static bool FullRail(double x,bool horizontal){
  return x>=CornerEnd&&x<=(horizontal?W:H)-CornerEnd&&(!horizontal||Math.Abs(x-W/2)>=MiddleWidth*.5+20);
 }
 public static bool OnCloth(V p){
  if(Inside(p))return true;
  if(p.x< -30||p.x>W+30||p.y< -30||p.y>H+30)return false;
  if((p.x<R-.0001||p.x>W-R+.0001)&&FullRail(p.y,false))return false;
  if((p.y<R-.0001||p.y>H-R+.0001)&&FullRail(p.x,true))return false;
  foreach(var m in mouths){
   if((p-m.left).len()<m.radius+R-.0001||(p-m.right).len()<m.radius+R-.0001)return false;
   if((p-m.drop).dot(m.outward)>=0&&Math.Abs((p-m.drop).dot(m.across))<=m.width/2)return false;
  }
  return true;
 }
 public struct Boundary {
  public double distance;
  public V normal;
  public int hole;
  public bool jaw;
 }
 static void RoundEnd(V a,V d,V center,double r,ref Boundary hit){
  V delta=center-a;
  double along=d.dot(delta);
  if(along<=0||along>hit.distance+r)return;
  double disc=r*r-delta.dot(delta)+along*along;
  if(disc<=1e-7)return;
  double t=Math.Max(0,along-Math.Sqrt(disc));
  if(t>=hit.distance)return;
  hit=new Boundary{distance=t,normal=(a+d*t-center).unit(),hole=-1,jaw=true};
 }
 // Sweep the ball center against finite rail faces, expanded jaw arcs and drop lines.
 public static Boundary Sweep(V a,V d,double length){
  var hit=new Boundary{distance=length,hole=-1};
  V end=a+d*length;
  if(Inside(a)&&Inside(end))return hit;
  if(Math.Abs(d.x)>1e-10){
   double t=((d.x>0?W-R:R)-a.x)/d.x;
   if(t>=-.00001&&t<hit.distance&&FullRail(a.y+t*d.y,false)){
    hit.distance=Math.Max(0,t);hit.normal=new V(d.x>0?-1:1,0);
   }
  }
  if(Math.Abs(d.y)>1e-10){
   double t=((d.y>0?H-R:R)-a.y)/d.y;
   if(t>=-.00001&&t<hit.distance&&FullRail(a.x+t*d.x,true)){
    hit.distance=Math.Max(0,t);hit.normal=new V(0,d.y>0?-1:1);
   }
  }
  for(int i=0;i<6;i++){
   var m=mouths[i];
   if(Math.Abs(a.x-m.center.x)>hit.distance+130||Math.Abs(a.y-m.center.y)>hit.distance+130)continue;
   RoundEnd(a,d,m.left,m.radius+R,ref hit);
   RoundEnd(a,d,m.right,m.radius+R,ref hit);
   double rate=d.dot(m.outward);
   if(rate<=1e-9)continue;
   double t=(m.drop-a).dot(m.outward)/rate;
   if(t>=0&&t<hit.distance&&Math.Abs((a+d*t-m.drop).dot(m.across))<=m.width*.5)
    hit=new Boundary{distance=t,hole=i};
  }
  return hit;
 }
 public class Entry {
  public Kind style; public int other; public double setting;
  public V aim,bounce;
  public double retention;
  public int rail=-1;
  public bool Bank {get{return rail>=0;}}
  public V First {get{return Bank?bounce:aim;}}
  public double margin;
 }
 // Test several lines through the throat, preferring clearance at both jaws.
 public static Entry FindEntry(V obj,int h){
  var m=mouths[h];
  Entry best=null;
  int density=!m.middle && Math.Min(Math.Min(obj.x,W-obj.x),Math.Min(obj.y,H-obj.y))<R+5?8:1; for(int j=0;j<=14*density;j++){
   double offset=(j%2==0?j:-(j+1))/(double)density;
   V p=m.drop+m.across*offset,d=(p-obj).unit();
   if(d.dot(m.outward)<=0)continue;
   double margin=Math.Min(Gap(obj,p,m.left),Gap(obj,p,m.right))-R-m.radius;
   if(margin<.01||best!=null&&margin<=best.margin+.01)continue;
   if(Sweep(obj,d,(obj-p).len()+.01).hole!=h)continue;
   best=new Entry{aim=p,margin=margin};
   if(margin>m.width*.5-R-.1)break;
  }
  if(best!=null&&AimLevel>3){
   // Refine the coarse 2 mm grid near the best line. Every candidate must
   // still clear both rounded jaws and cross the physical drop line.
   V center=best.aim;
   for(int j=-7;j<=7;j++){
    if(j==0)continue;
    V p=center+m.across*(j*.25),d=(p-obj).unit();
    double margin=Math.Min(Gap(obj,p,m.left),Gap(obj,p,m.right))-R-m.radius;
    if(margin>best.margin+.001&&d.dot(m.outward)>0&&Sweep(obj,d,(p-obj).len()+.01).hole==h)
     best=new Entry{aim=p,margin=margin};
   }
  }
  return best;
 }
}



