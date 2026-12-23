using System;
using System.Drawing;
using System.Drawing.Drawing2D;
partial class Desk {
 void DrawStick(V pos,V dir,double time,int power){
  if(time>=wind+.14)return;
  double t=time/wind;
  double pull=t<.78?Math.Sin(t/.78*Math.PI*.5):Math.Max(0,1-Math.Pow((t-.78)/.22,2));
  double after=Math.Max(0,time-wind);
  double reach=Math.Min(42,Engine.Launch(power)*after*.34);
  var tip=P(pos-dir*(Engine.R+pull*(65+power*1.9)-reach));
  int alpha=(int)(255*Math.Min(1,(.14-after)/.1));
  var state=g.Save();
  try{
   g.SetClip(new RectangleF(31,131,866,466));
   g.TranslateTransform(tip.X,tip.Y);
   g.RotateTransform((float)(Math.Atan2(-dir.y,-dir.x)*180/Math.PI));
   using(var shade=new SolidBrush(Color.FromArgb(alpha/4,0,19,20)))
    g.FillPolygon(shade,new[]{new PointF(1,0),new PointF(460,-2),new PointF(460,8),new PointF(1,4)});
   CuePiece(0,461,1.65f,4.95f,"191D23","41444B",alpha);
   CuePiece(0,2,1.72f,1.8f,"264455","73BAD3",alpha);
   CuePiece(2,9,1.8f,1.85f,"AC9980","FFFAE5",alpha);
   CuePiece(9,292,1.85f,3.72f,"945D31","F8DAA5",alpha);
   using(var grain=new Pen(Color.FromArgb(alpha/4,104,54,20),.48f)){
    for(int i=0;i<5;i++){
     float x=44+i*42,y=i%2==0?1.3f:-1.5f;
     g.DrawBezier(grain,x+49,y,x-16,y,x-16,y*.24f,x+52,y*.4f);
    }
   }
   CuePiece(292,301,3.75f,3.8f,"343337","79767A",alpha);
   CuePiece(301,356,3.81f,4.25f,"421D14","A5542E",alpha);
   using(var splice=new SolidBrush(Color.FromArgb(alpha,42,25,21)))
    foreach(int sign in new[]{-1,1})g.FillPolygon(splice,new[]{new PointF(302,sign*3.75f),new PointF(355,sign*1.1f),new PointF(355,sign*4.2f)});
   CuePiece(356,440,4.25f,4.83f,"101319","393E43",alpha);
   CuePiece(440,456,4.83f,4.9f,"321912","854124",alpha);
   foreach(int x in new[]{292,299,355,439,454}){
    float r=1.65f+.0072f*x;
    CuePiece(x,x+1.3f,r,r,"916033","FFE0A0",alpha);
   }
  }finally{g.Restore(state);}
 }
 void CuePiece(float x,float end,float a,float b,string dark,string light,int alpha){
  Color lo=Color.FromArgb(alpha,C(dark)),hi=Color.FromArgb(alpha,C(light));
  using(var brush=new LinearGradientBrush(new PointF(0,-b-.1f),new PointF(0,b+.1f),lo,hi)){
   brush.InterpolationColors=new ColorBlend{Colors=new[]{lo,hi,hi,lo},Positions=new[]{0f,.29f,.45f,1f}};
   g.FillPolygon(brush,new[]{new PointF(x,-a),new PointF(end,-b),new PointF(end,b),new PointF(x,a)});
  }
 }
}
