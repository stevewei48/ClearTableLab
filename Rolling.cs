using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

// Unit quaternion from the ball's initial local frame into the screen frame.
struct Rotation {
 public double w,x,y,z;
 public static Rotation Identity {get{return new Rotation{w=1};}}
 public Rotation Advance(V rollingDistance,double twist){
  double a=-rollingDistance.y/Engine.R,b=rollingDistance.x/Engine.R,c=twist;
  double radians=Math.Sqrt(a*a+b*b+c*c);
  if(radians<1e-10)return this;
  double s=Math.Sin(radians*.5)/radians,h=Math.Cos(radians*.5);
  a*=s;b*=s;c*=s;
  return new Rotation{w=h*w-a*x-b*y-c*z,x=h*x+a*w+b*z-c*y,y=h*y-a*z+b*w+c*x,z=h*z+a*y-b*x+c*w};
 }
 public Rotation Blend(Rotation r,double f){
  double g=1-f;if(w*r.w+x*r.x+y*r.y+z*r.z<0)f=-f;
  double a=w*g+r.w*f,b=x*g+r.x*f,c=y*g+r.y*f,d=z*g+r.z*f;
  double k=1/Math.Sqrt(a*a+b*b+c*c+d*d);
  return new Rotation{w=a*k,x=b*k,y=c*k,z=d*k};
 }
}

partial class Desk {
 const int Pixels=36;
 static readonly int[] dyes={0xfffaf0,0xf7b925,0x275bb4,0xe83f32,0x8440ab,0xf47d20,0x168660,0x97343c,0x141922};
 static readonly bool[][] numbers=new bool[16][];
 static bool[] NumberMask(int id){
  if(numbers[id]!=null)return numbers[id];
  var mask=new bool[64*64];
  using(var b=new Bitmap(64,64))using(var graphics=Graphics.FromImage(b))
  using(var font=new Font("Arial",id<10?55:40,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
   graphics.DrawString(id.ToString(),font,Brushes.White,32,32,format);
   for(int j=0;j<mask.Length;j++)mask[j]=b.GetPixel(j%64,j/64).A>100;
  }
  return numbers[id]=mask;
 }
 readonly int[] pixels=new int[Pixels*Pixels];
 readonly Bitmap[] surfaces=new Bitmap[16];
 readonly Rotation[] lastPose=new Rotation[16];
 static readonly double[] depth=new double[Pixels*Pixels],shading=new double[Pixels*Pixels];
 static readonly int[] highlights=new int[Pixels*Pixels];
 static Desk(){
  for(int j=0;j<depth.Length;j++){
   double x=((j%Pixels)+.5)*2/Pixels-1,y=((j/Pixels)+.5)*2/Pixels-1;
   double z=Math.Sqrt(Math.Max(0,1-x*x-y*y));
   depth[j]=z;shading[j]=.65+.35*z-.11*x-.13*y;
   highlights[j]=(int)(100*Math.Pow(Math.Max(0,-.35*x-.46*y+.815*z),55));
  }
 }
 void RollingBall(int id,PointF p,Rotation r,float lift=0){
  Rotation old=lastPose[id];
  if(surfaces[id]==null||Math.Abs(old.w*r.w+old.x*r.x+old.y*r.y+old.z*r.z)<.999999){
   if(surfaces[id]==null)surfaces[id]=new Bitmap(Pixels,Pixels,PixelFormat.Format32bppArgb);
   Bake(id,r);lastPose[id]=r;
  }
  if(lift>0){
   using(var shade=new SolidBrush(Color.FromArgb(90,C("102D2A"))))g.FillEllipse(shade,p.X-9,p.Y-7,19,16);
   p.Y-=lift;
  }
  float rBall=(float)Engine.R*K+lift*.044f;
  g.DrawImage(surfaces[id],p.X-rBall,p.Y-rBall,2*rBall,2*rBall);
 }
 void Bake(int id,Rotation r){
  double xx=1-2*(r.y*r.y+r.z*r.z),xy=2*(r.x*r.y+r.z*r.w),xz=2*(r.x*r.z-r.y*r.w);
  double yx=2*(r.x*r.y-r.z*r.w),yy=1-2*(r.x*r.x+r.z*r.z),yz=2*(r.y*r.z+r.x*r.w);
  double zx=2*(r.x*r.z+r.y*r.w),zy=2*(r.y*r.z-r.x*r.w),zz=1-2*(r.x*r.x+r.y*r.y);
  int dye=dyes[id>8?id-8:id];
  var number=id==0?null:NumberMask(id);
  for(int j=0;j<pixels.Length;j++){
   double x=((j%Pixels)+.5)*2/Pixels-1,y=((j/Pixels)+.5)*2/Pixels-1;
   double sq=depth[j];
   if(sq<=0){pixels[j]=0;continue;}
   double z=sq,u=xx*x+xy*y+xz*z,v=yx*x+yy*y+yz*z,w=zx*x+zy*y+zz*z;
   int col=id>8&&Math.Abs(v)>.55?dyes[0]:dye;
   if(id==0){
    if(Math.Max(Math.Abs(u),Math.Max(Math.Abs(v),Math.Abs(w)))>.983)col=0xd5332b;
   }else if(Math.Abs(w)>.8){
    int ix=(int)(32+(w<0?-u:u)*51),iy=(int)(32+v*51);
    col=number[iy*64+ix]?0x131822:dyes[0];
   }
   double light=shading[j];
   int glint=highlights[j];
   int red=Math.Min(255,(int)((col>>16)*light)+glint),green=Math.Min(255,(int)(((col>>8)&255)*light)+glint),blue=Math.Min(255,(int)((col&255)*light)+glint);
   pixels[j]=unchecked((int)0xff000000)|(red<<16)|(green<<8)|blue;
  }
  var bmp=surfaces[id];
  var data=bmp.LockBits(new Rectangle(0,0,Pixels,Pixels),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
  Marshal.Copy(pixels,0,data.Scan0,pixels.Length);bmp.UnlockBits(data);
 }
}
