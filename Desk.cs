using System;
using System.Linq;
using System.Threading.Tasks;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Desk:Form {
 const float K=800f/2540;
 Dictionary<int,V> balls=new Dictionary<int,V>();
 List<Route> plans;
 int step,choice,drag=-1,add=-1;
 bool stripe;
 float scale,ox,oy;
 List<Tuple<RectangleF,Action>> buttons=new List<Tuple<RectangleF,Action>>();
 Graphics g;
 const string bg="F5F5F7",muted="696B71",mint="6BE1BE",gold="FFD584";
 static Color C(string s){return ColorTranslator.FromHtml("#"+s);}
 static PointF P(V p){return new PointF(64+(float)p.x*K,164+(float)p.y*K);}
 readonly bool background;
 public Desk(bool interactive=false,bool viewer=false){
  background=interactive;
  if(interactive)Engine.AimLevel=5;
  Text="清台研习室  ·  中式台球";AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;ClientSize=new Size(1240,780);
  MinimumSize=new Size(910,620);StartPosition=FormStartPosition.CenterScreen;ResizeRedraw=true;
  if(Screen.PrimaryScreen.WorkingArea.Width<1280||Screen.PrimaryScreen.WorkingArea.Height<830)WindowState=FormWindowState.Maximized;
  InstallPlayer();
  if(viewer)return;
  if(interactive){Shown+=(sender,args)=>{StartScores();Demo();};InstallTraining();}else Demo();
 }
 void SaveLayout(){
  using(var f=new SaveFileDialog{Filter="原始球形|*.pool",FileName="球形.pool"}){
   if(f.ShowDialog()!=DialogResult.OK)return;
   try{using(var w=new System.IO.BinaryWriter(System.IO.File.Create(f.FileName))){
    w.Write(20261214);w.Write(stripe);w.Write(balls.Count);
    foreach(var item in balls){w.Write(item.Key);w.Write(item.Value.x);w.Write(item.Value.y);}
   }}catch(Exception ex){MessageBox.Show(ex.Message);}
  }
 }
 void LoadLayout(){
  using(var f=new OpenFileDialog{Filter="原始球形|*.pool"}){
   if(f.ShowDialog()!=DialogResult.OK)return;
   var old=balls;
   try{using(var rd=new System.IO.BinaryReader(System.IO.File.OpenRead(f.FileName))){
    if(rd.ReadInt32()!=20261214)throw new FormatException();
    bool group=rd.ReadBoolean();int n=rd.ReadInt32();
    if(n<0||n>16)throw new FormatException();
    balls=new Dictionary<int,V>();
    for(int j=0;j<n;j++){
     int id=rd.ReadInt32();var v=new V(rd.ReadDouble(),rd.ReadDouble());
     if(id<0||id>15||!Valid(id,v))throw new FormatException();
     balls.Add(id,v);
    }
    stripe=group;Analyze();
   }}catch(Exception){balls=old;MessageBox.Show("无法读取该球形，请检查文件。");}
  }
 }  void Demo(){
  balls=new Dictionary<int,V>{{0,new V(510,785)},{1,new V(870,500)},{3,new V(1720,920)},{5,new V(1990,355)},{8,new V(680,1040)},{10,new V(1480,620)},{12,new V(360,330)},{14,new V(2200,820)}};
  stripe=false;Analyze();
 }
 enum Adjust { None, ShotPower, BreakPower, ShotTip, BreakTip }
 Adjust adjust;
 const double TipLimit=2.82842712474619;
 static string TipText(double side,double spin){return Math.Abs(side)<.001&&Math.Abs(spin)<.001?"中心击球":AxisText(side,"左","右")+"  ·  "+AxisText(spin,"低","高");}
 static string AxisText(double x,string neg,string pos){
  return Math.Abs(x)<.001?"居中":(x<0?neg:pos)+" "+Math.Max(1,Math.Round(100*Math.Abs(x)/TipLimit))+"%";
 }
 void TipBall(float x,float y,float radius,double side,double spin){
  Dot(new PointF(x,y+1),radius+1,"DADCE1");
  using(var gradient=new LinearGradientBrush(new PointF(x,y-radius),new PointF(x,y+radius),C("FFFFFF"),C("E9EBEE")))g.FillEllipse(gradient,x-radius,y-radius,2*radius,2*radius);
  float reach=radius-7;
  using(var pen=new Pen(C("ADB8B7"),1)){
   g.DrawLine(pen,x-reach,y,x+reach,y);g.DrawLine(pen,x,y-reach,x,y+reach);
   pen.DashStyle=DashStyle.Dot;
   g.DrawEllipse(pen,x-reach/2,y-reach/2,reach,reach);
  }
  Dot(new PointF(x,y),2,"738483");
  PointF mark=new PointF(x+(float)(side/TipLimit)*reach,y-(float)(spin/TipLimit)*reach);
  Dot(mark,7,"FFFFFF");Dot(mark,5.8f,"E85138");
 }
 void PowerBar(float x,float y,float w,int power,int min){
  float at=w*(power-min)/(100f-min);
  Box(x,y-3,w,6,rule,3);
  if(at>6)Box(x,y-3,at,6,blue,3);
  Dot(new PointF(x+at,y+1),10,"D7D8DF");Dot(new PointF(x+at,y),9.5f,paper);
 }
 static bool InBall(PointF p,float x,float y,float radius){
  return (p.X-x)*(p.X-x)+(p.Y-y)*(p.Y-y)<=radius*radius;
 }
 Adjust Target(PointF p){
  if(movie!=null||more)return Adjust.None;
  if(opening){
   if(p.X>=937&&p.X<=1199&&Math.Abs(p.Y-230)<=18)return Adjust.BreakPower;
   if(InBall(p,1020,489,72))return Adjust.BreakTip;
  }else if(plans!=null&&plans[choice].shots.Count>0){
   if(InBall(p,995,578,48))return Adjust.ShotTip;
   if(p.X>=1049&&p.X<=1200&&Math.Abs(p.Y-602)<=14)return Adjust.ShotPower;

  }
  return Adjust.None;
 }
 static int SliderValue(float x,float start,float width,int min){
  return Math.Max(min,Math.Min(100,min+(int)Math.Round((x-start)/width*(100-min))));
 }
 void AdjustAt(PointF p){
  if(adjust==Adjust.None)return;
  if(adjust==Adjust.BreakPower)breakPower=SliderValue(p.X,948,240,20);
  else if(adjust==Adjust.ShotPower)strength=SliderValue(p.X,1060,128,1);

  else{
   bool br=adjust==Adjust.BreakTip;
   V tip=new V(p.X-(br?1020:995),(br?489:578)-p.Y);
   double reach=br?65:41;
   tip=tip*(TipLimit/Math.Max(reach,tip.len()));
   if(Math.Abs(tip.x)<.055)tip.x=0;
   if(Math.Abs(tip.y)<.055)tip.y=0;
   if(br){breakSpin=tip.y;breakSide=tip.x;}
   else{high=tip.y;english=tip.x;}
  }
  if(!opening)RefreshTrial();
  Invalidate();
 }
 bool tuning,kOnly,bankOnly;
 Kind technique;
 string TechniqueName {get{return technique==Kind.Combo?"传球":technique==Kind.Kiss?"借下":"跳球";}}
 double high,english; int strength;
 Shot trial;
 Dictionary<int,V> Before(){
  var b=balls;
  foreach(var prev in plans[choice].shots.Take(step))b=Engine.After(b,prev);
  return b;
 }
 void Tune(Shot a){
  tuning=true;high=a.spin;english=a.side;strength=a.power;RefreshTrial();
 }
 void RefreshTrial(){
  Shot a=plans[choice].shots[step];
  trial=Engine.TryShot(Before(),a.ball,a.hole,high,english,strength,a.entry);
 }
 void Adopt(){
  var prefix=plans[choice].shots.Take(step).ToList();
  prefix.Add(trial);
  var b=Engine.After(Before(),trial);
  var start=new Dictionary<int,V>(balls);bool group=stripe;
  ResetPlan();
  Compute(()=>{
   var options=Engine.Solve(b,group);
   for(int i=0;i<options.Count;i++){
    var r=options[i];r.shots.InsertRange(0,prefix);Engine.Evaluate(start,r,true);
    options[i]=Engine.Limit(start,r,prefix.Count);options[i].practice=r.stable<prefix.Count;
   }
   return options.OrderByDescending(r=>r.success).ThenByDescending(r=>r.potted).ToList();
  },prefix.Count-1);
 }
 static double LimitAxis(double value,double other){
  return Math.Sign(value)*Math.Min(Math.Abs(value),Math.Sqrt(Math.Max(0,8-other*other)));
 }
 void AngleDemo(){
  balls=new Dictionary<int,V>{{0,new V(1020,1040)},{1,new V(1270,550)},{8,new V(380,420)}};
  stripe=false;ResetPlan();
  var a=Engine.TryShot(balls,1,1,-2,0,55);
  plans=new List<Route>{new Route{balls=Engine.After(balls,a),shots=new List<Shot>{a}}};
  Tune(a);
 }
 static string Deg(double a){return double.IsNaN(a)?"—":a.ToString("0.0")+"°";}
 void Angles(Shot original){

  T("碰撞瞬间",979,193,14,muted,false,true);T("走出20cm",1069,194,14,muted,false,true);T("纯滚动",1157,194,14,muted,false,true);
  T(trial==null?"—":Deg(trial.initial),979,224,20,ink,true,true);
  T(trial==null?"—":Deg(trial.at20),1069,224,20,blue,true,true);
  T(trial==null?"—":Deg(trial.rolling),1157,224,20,ink,true,true);
  T(trial==null?"当前线路不可用":"碰前 "+(trial.impact/1000).ToString("0.00")+" m/s    "+(trial.ratio<-.02?"逆旋":trial.ratio<.02?"近无旋":trial.ratio<.99?"顺旋滑动":trial.ratio<1.01?"自然滚动":"过旋"),946,261,15,muted);
  T("同击点对比",946,303,16,ink,true);T("点击切换力度",1100,303,13,muted);
  T("力度",950,335,13,muted);T("20 cm",1030,335,13,muted);T("纯滚动",1120,335,13,muted);
  int row=0;
  foreach(int p in new[]{40,55,75,90}){
   int y=365+row++*34,value=p;
   var a=Engine.TryShot(Before(),original.ball,original.hole,high,english,p,original.entry);
   if(p==strength)Box(939,y-15,255,31,sky,7);
   T(p+"%",950,y,15,ink,true);
   if(a!=null){T(Deg(a.at20),1030,y,15,blue);T(Deg(a.rolling),1120,y,15,ink);}
   else T("线路不可用",1030,y,14,muted);
   Hit(939,y-15,259,31,()=>{strength=value;RefreshTrial();});
  }
 }
 void RailDemo(){
  balls=new Dictionary<int,V>{{0,new V(600,1100)},{1,new V(1270,550)},{8,new V(1730,940)}};
  stripe=false;ResetPlan();
  var a=Engine.TryShot(balls,1,1,0,1,49);
  plans=new List<Route>{new Route{balls=Engine.After(balls,a),shots=new List<Shot>{a}}};
  Tune(a);
 }
 volatile int revision;
 bool busy;
 readonly object solver=new object();
 System.Threading.CancellationTokenSource activeSearch;
 void Compute(Func<List<Route>> work,int selected=0){
  if(!background){plans=work();step=selected;return;}
  AnalyzeAsync(work,selected);
 }
 async void AnalyzeAsync(Func<List<Route>> work,int selected){
  int ticket=revision;
  var cancel=activeSearch=new System.Threading.CancellationTokenSource();
  int level=Engine.AimLevel;
  busy=true;Invalidate();
  try{
   // Keep UI event handlers responsive. Rapid edits supersede older snapshots.
   var result=await Task.Run(()=>{
    lock(solver){
     if(revision!=ticket)return null;
     int saved=Engine.AimLevel;
     var oldToken=Engine.breakToken;
     try{Engine.AimLevel=level;Engine.breakToken=cancel.Token;return work();}
     finally{Engine.AimLevel=saved;Engine.breakToken=oldToken;}
    }
   });
   if(ticket!=revision||IsDisposed)return;
   plans=result;step=selected;
  }catch(Exception ex){
   if(ticket==revision&&!IsDisposed)MessageBox.Show(this,"分析失败，请检查球形。\n"+ex.Message);
  }finally{
   if(activeSearch==cancel)activeSearch=null;
   cancel.Dispose();
   if(ticket==revision&&!IsDisposed){busy=false;Invalidate();}
  }
 }
 void ResetPlan(){if(activeSearch!=null)activeSearch.Cancel();if(retained!=null){retained.cancel.Cancel();retained=null;}revision++;busy=false;detail=false;tuning=kOnly=bankOnly=false;technique=Kind.Standard;plans=null;choice=step=0;drag=add=-1;Invalidate();}
 void Analyze(){Search(false);} void Search(bool force,bool bank=false,Kind requested=Kind.Standard){
  ResetPlan();
  bankOnly=bank;kOnly=force;technique=requested; if(!balls.ContainsKey(0)||!balls.ContainsKey(8))return;
  var start=new Dictionary<int,V>(balls);bool group=stripe;
  Compute(()=>Engine.Solve(start,group,force,bank,requested));
 }
 void Box(float x,float y,float w,float h,string c,float r=10){
  using(var b=new SolidBrush(C(c)))using(var a=new GraphicsPath()){
   float d=r*2;
   a.AddArc(x,y,d,d,180,90);a.AddArc(x+w-d,y,d,d,270,90);a.AddArc(x+w-d,y+h-d,d,d,0,90);a.AddArc(x,y+h-d,d,d,90,90);a.CloseFigure();g.FillPath(b,a);
  }
 }
 void T(string t,float x,float y,float size,string c=ink,bool bold=false,bool center=false){
  using(var f=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
  using(var b=new SolidBrush(C(c)))using(var fmt=new StringFormat()){
   fmt.Alignment=center?StringAlignment.Center:StringAlignment.Near;fmt.LineAlignment=StringAlignment.Center;
   g.DrawString(t,f,b,x,y,fmt);
  }
 }
 void Hit(float x,float y,float w,float h,Action fn){buttons.Add(Tuple.Create(new RectangleF(x,y,w,h),fn));}
 void Btn(string t,float x,float y,float w,Action fn,bool on=false,float h=38){
  bool hot=new RectangleF(x,y,w,h).Contains(hover);
  Box(x,y,w,h,on?(hot?"005DC2":blue):(hot?"E1E4EB":"EBEDF1"),Math.Min(h/2,18));T(t,x+w/2,y+h/2,15,on?paper:ink,on,true);Hit(x,y,w,h,fn);
 }
 void Dot(PointF p,float r,string c){
  using(var b=new SolidBrush(C(c)))g.FillEllipse(b,p.X-r,p.Y-r,r*2,r*2);
 }
 void Ball(int i,PointF p,float r){
  string col=new[]{"F7F5EB","F4BB27","245BB8","E8423C","813EAF","F47F23","168660","983641","10151B"}[i>8?i-8:i];
  Dot(new PointF(p.X+.5f,p.Y+1.25f),r+.5f,p.X>905||p.Y>620?"D2D3D8":"103D34");Dot(p,r,i>8?"F7F5EB":col);
  if(i>8){
   var state=g.Save();using(var a=new GraphicsPath()){a.AddEllipse(p.X-r,p.Y-r,2*r,2*r);g.SetClip(a,CombineMode.Intersect);using(var brush=new SolidBrush(C(col)))g.FillRectangle(brush,p.X-r,p.Y-r*.55f,2*r,1.1f*r);}g.Restore(state);
  }
  if(i>0){Dot(p,r*.6f,"FFFDF3");T(i.ToString(),p.X,p.Y,r*(i>9?.78f:.96f),ink,true,true);}
 }
 void Line(V a,V b,string color,bool dash=false){
  using(var pen=new Pen(C(color),2)){if(dash)pen.DashPattern=new float[]{4,3};g.DrawLine(pen,P(a),P(b));}
 }
 bool detail;
 void PocketShapes(){
  foreach(var m in Engine.mouths){
   // The near edge of the dark well is the modeled drop line.
   V basePoint=m.drop;
   double w=m.width*.5+3;
   var vertices=new List<PointF>();
   for(int j=0;j<=32;j++){
    double phi=j*Math.PI/32;
    vertices.Add(P(basePoint+m.across*(w*Math.Cos(phi))+m.outward*(Math.Sin(phi)*(m.middle?53:82))));
   }
   using(var lining=new Pen(C("AB8657"),2.6f))g.DrawLines(lining,vertices.ToArray());
   using(var ink=new SolidBrush(C("060E13")))g.FillPolygon(ink,vertices.ToArray());
   // Continue cloth up to the fall, then draw the round ends of the rubbers.
   using(var cloth=new SolidBrush(C("0B6857"))){
    g.FillPolygon(cloth,new[]{P(basePoint-m.across*w),P(basePoint+m.across*w),P(basePoint+m.across*w-m.outward*28),P(basePoint-m.across*w-m.outward*28)});
   }
   foreach(var tip in new[]{m.left,m.right}){
    V inward=tip.y<0?new V(0,1):tip.y>Engine.H?new V(0,-1):tip.x<0?new V(1,0):new V(-1,0);
    V along=new V(-inward.y,inward.x);
    if(along.dot(tip-m.center)<0)along=along*(-1);
    float r=(float)(m.radius*K);
    Dot(P(tip),r,"095A4C");
    using(var fill=new SolidBrush(C("095A4C")))g.FillPolygon(fill,new[]{
     P(tip+inward*m.radius),P(tip+inward*m.radius+along*65),P(tip-inward*m.radius+along*65),P(tip-inward*m.radius)
    });
    var arc=new List<PointF>();
    for(int j=0;j<=18;j++){
     double phi=j*Math.PI/27;
     arc.Add(P(tip+(inward*Math.Cos(phi)-along*Math.Sin(phi))*m.radius));
    }
    using(var rim=new Pen(C("4FAD90"),.7f))g.DrawLines(rim,arc.ToArray());
   }
  }
 }
 RectangleF zoomRect; void PocketZoom(Shot s,Dictionary<int,V> show){ V obj=show[s.ball];
  if(s.Special)obj=s.objectPath[s.objectPath.Count-2];
  if(s.Bank)obj=s.entry.bounce; var mouth=Engine.mouths[s.hole];
  var options=new[]{new RectangleF(82,181,271,220),new RectangleF(575,181,271,220),new RectangleF(82,327,271,220),new RectangleF(575,327,271,220)};
  zoomRect=options.OrderBy(rect=>{
   var pad=RectangleF.Inflate(rect,14,14);
   int score=show.Values.Count(v=>pad.Contains(P(v)))*4;
   for(int j=0;j<=24;j++){
    double t=j/24.0;
    if(pad.Contains(P(obj+(s.aim-obj)*t)))score+=5;
    if(pad.Contains(P(show[0]+(s.ghost-show[0])*t)))score+=3;
   }
   return score+s.path.Count(v=>pad.Contains(P(v)));
  }).First();
  float x=zoomRect.X,y=zoomRect.Y;
  Hit(x,y,271,220,()=>detail=false);
  Box(x,y,271,220,bg,12);
  T(Engine.names[s.hole]+"   "+mouth.width+" mm",x+14,y+21,15,ink,true);
  T("袋口放大",x+194,y+21,13,muted);
  var state=g.Save();
  g.SetClip(new RectangleF(x+8,y+39,255,140));
  float sign=s.hole<3?1:-1;
  PointF center=P(mouth.center);
  g.TranslateTransform(x+135,y+109-sign*22);
  g.ScaleTransform(3.35f,3.35f);g.TranslateTransform(-center.X,-center.Y);
  Table();
  using(var pen=new Pen(C(gold),.55f))g.DrawLine(pen,P(obj),P(s.aim));
  V incoming=(s.aim-obj).unit();double shift=-(s.aim-mouth.center).dot(mouth.outward)/incoming.dot(mouth.outward);
  var ball=P(s.aim+incoming*shift);
  using(var b=new SolidBrush(Color.FromArgb(90,C(gold))))g.FillEllipse(b,ball.X-9,ball.Y-9,18,18);
  using(var pen=new Pen(C(gold),.5f))g.DrawEllipse(pen,ball.X-9,ball.Y-9,18,18);
  g.Restore(state);
  T("球边距最近袋角  "+s.margin.ToString("0.0")+" mm",x+14,y+199,14,s.margin<4?orange:green,true);
 }
 void Table(){
  Box(30,130,868,468,"344550",27);Box(35,135,858,458,"202E37",23);Box(45,145,838,438,"095A4C",16);
  using(var felt=new LinearGradientBrush(new Point(64,164),new Point(864,564),C("14876D"),C("096051")))g.FillRectangle(felt,64,164,800,400);
  for(int i=1;i<8;i++)if(i!=4)foreach(int y in new[]{141,587})Dot(new PointF(64+100*i,y),2,"BBC7BD");
  for(int i=1;i<4;i++)foreach(int x in new[]{41,887})Dot(new PointF(x,164+100*i),2,"BBC7BD");
  PocketShapes();
 }
 protected override void OnPaint(PaintEventArgs e){Draw(e.Graphics,ClientSize.Width,ClientSize.Height);}
 void Draw(Graphics canvas,int width,int height){
  if(width<=0||height<=0)return; g=canvas;buttons.Clear();g.Clear(C(bg));g.SmoothingMode=SmoothingMode.AntiAlias;
  scale=Math.Min(width/1240f,height/780f);ox=(width-1240*scale)/2;oy=(height-780*scale)/2;
  g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; g.TranslateTransform(ox,oy);g.ScaleTransform(scale,scale);
  if(lab!=null){DrawLab();return;}
  if(study){DrawStudy();return;}
  if(lobby){DrawLobby();return;}
  if(aiming){DrawAim();return;}
  if(opening||movie!=null){DrawPlayer();return;}
  Header();
  Route route=plans==null?null:plans[choice];
  Shot s=route==null||route.shots.Count==0?null:route.shots[step];
  var show=new Dictionary<int,V>(balls);
  if(s!=null)show=Before(); if(tuning)s=trial;
  ShadowTable();
  Table();
  if(s!=null){
   if(!tuning&&showArea&&step+1<route.shots.Count)DrawArea(show,route);
   if(s.style==Kind.Jump){
    Line(show[0],s.landing,"AEE4FF",true);
    Line(s.landing,s.ghost,paper);
    var land=P(s.landing);
    using(var pen=new Pen(C("AEE4FF"),2))g.DrawEllipse(pen,land.X-7,land.Y-7,14,14);
    T("落点",land.X+12,land.Y,12,paper,true);
   }else Line(show[0],s.ghost,paper,true);
   if(s.Special){
    using(var pen=new Pen(C(gold),2))g.DrawLines(pen,s.objectPath.Select(P).ToArray());
    if(s.style==Kind.Combo){
     var first=s.moved[s.entry.other];
     Line(first[0],first[1],gold);
     Dot(P(first[1]),4,gold);
    }else if(s.style==Kind.Kiss)Dot(P(s.objectPath[1]),4,gold);
   }else Line(show[s.ball],s.entry.First,gold);
   if(s.Bank){
    Line(s.entry.bounce,s.aim,gold);
    var contact=P(s.entry.bounce);
    Dot(contact,6,gold);Dot(contact,3,ink);
   }
   if(tuning){
    V tangent=new V(-s.normal.y,s.normal.x);
    Line(s.ghost-tangent*260,s.ghost+tangent*260,"9BC1BD",true);
   }
   using(var pen=new Pen(C(mint),2)){g.DrawLines(pen,s.path.Select(P).ToArray());}
   if(tuning&&!double.IsNaN(s.at20)){
    var mark=P(s.mark);
    Dot(mark,5,ink);Dot(mark,3,paper);
    T("20 cm",mark.X,mark.Y-17,12,paper,true,true);
   }
   var end=P(s.path.Last());var ghost=P(s.ghost);
   using(var pen=new Pen(C(mint),2)){g.DrawEllipse(pen,end.X-11,end.Y-11,22,22);pen.Color=C(paper);g.DrawEllipse(pen,ghost.X-9,ghost.Y-9,18,18);}
   Dot(end,3,mint);
   foreach(var k in s.moved){
    for(int i=s.style==Kind.Combo?2:1;i<k.Value.Count;i++)Line(k.Value[i-1],k.Value[i],"FF9AAB",true);
    var q=P(k.Value.Last());
    using(var pen=new Pen(C("FF9AAB"),2))g.DrawEllipse(pen,q.X-10,q.Y-10,20,20);
    T(k.Key.ToString(),q.X,q.Y,11,paper,true,true);
   }
  }
  foreach(var b in show)Ball(b.Key,P(b.Value),(float)(Engine.R*K));
  if(s!=null){
   if(detail)PocketZoom(s,show);

  }
  if(tuning)DrawTuning();
  else if(s==null)Palette();
  else ShotDeck(route,s);
  Sidebar(route,s);
  if(more)MoreMenu();
 } PointF Local(MouseEventArgs e){return new PointF((e.X-ox)/scale,(e.Y-oy)/scale);}
 V World(PointF p){return new V((p.X-64)/K,(p.Y-164)/K);}
 bool Valid(int id,V v){return Engine.OnCloth(v)&&balls.All(b=>b.Key==id||(b.Value-v).len()>=2*Engine.R);}
 protected override void OnMouseDown(MouseEventArgs e){
  var p=Local(e);
  if(lab!=null){
   if(e.Button==MouseButtons.Left){
    foreach(var b in buttons)if(b.Item1.Contains(p)){b.Item2();if(!IsDisposed)Refresh();return;}
    LabDown(p);
   }
   return;
  }
  if(study||lobby||aiming){
   if(e.Button==MouseButtons.Left){
    foreach(var b in buttons)if(b.Item1.Contains(p)){b.Item2();Refresh();return;}
    if(aiming)AimDown(p);
   }
   return;
  }
  if(more){
   foreach(var b in buttons)if(b.Item1.Contains(p)){b.Item2();Refresh();return;}
   more=false;Invalidate();return;
  }
  if(e.Button==MouseButtons.Left){
   adjust=Target(p);
   if(adjust!=Adjust.None){
    if(!opening&&!tuning)Tune(plans[choice].shots[step]);
    Capture=true;AdjustAt(p);return;
   }
  }
  if(opening||movie!=null){
   if(PlayerInput(p))return;
   foreach(var b in buttons)if(b.Item1.Contains(p)){b.Item2();Refresh();return;}
   return;
  }  foreach(var b in buttons)if(b.Item1.Contains(p)){b.Item2();Refresh();return;}
  if(step>0||tuning)return; V v=World(p);
  if(add>=0){if(e.Button==MouseButtons.Right)ResetPlan();else if(Valid(add,v)){balls[add]=v;ResetPlan();}return;}
  foreach(var b in balls.ToArray()){
   
   if((b.Value-v).len()<43){ResetPlan();if(e.Button==MouseButtons.Right)balls.Remove(b.Key);else drag=b.Key;return;}
  }
  
 }
 protected override void OnMouseMove(MouseEventArgs e){
  if(lab!=null){LabHover(Local(e));return;}
  if(aiming&&aimDrag!=0){MoveAim(Local(e));return;}
  if(adjust!=Adjust.None){AdjustAt(Local(e));return;}
  var control=Target(Local(e));
  var previous=hover;hover=Local(e);
  if(drag<0&&buttons.Any(b=>b.Item1.Contains(previous)!=b.Item1.Contains(hover)))Invalidate();
  Cursor=control==Adjust.ShotTip||control==Adjust.BreakTip?Cursors.Cross:control!=Adjust.None?Cursors.SizeWE:buttons.Any(b=>b.Item1.Contains(hover))?Cursors.Hand:Cursors.Default;
  if(opening||movie!=null){if(placing&&movie==null)PlaceCue(Local(e));return;}  V v=World(Local(e));
  if(drag>=0&&e.Button==MouseButtons.Left&&Valid(drag,v)){balls[drag]=v;Invalidate();}
 }
 protected override void OnMouseUp(MouseEventArgs e){
  if(lab!=null){if(labDrag!=0)LabMove(Local(e));labDrag=0;Capture=false;return;}
  if(aiming&&aimDrag!=0)MoveAim(Local(e));aimDrag=0;
  if(adjust!=Adjust.None)AdjustAt(Local(e));
  adjust=Adjust.None;drag=-1;placing=false;Capture=false;
 }
 protected override void OnMouseCaptureChanged(EventArgs e){
  if(!Capture){labDrag=0;aimDrag=0;adjust=Adjust.None;drag=-1;placing=false;}
  base.OnMouseCaptureChanged(e);
 }
 protected override void OnMouseLeave(EventArgs e){
  base.OnMouseLeave(e);hover=new PointF(-100,-100);Invalidate();
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
  if(lab!=null)return LabKey(key)||base.ProcessCmdKey(ref msg,key);
  if((study||drill)&&key==Keys.Escape){Close();return true;}
  if(study)return base.ProcessCmdKey(ref msg,key);
  if(lobby){if(key==Keys.Escape){lobby=false;Invalidate();return true;}return base.ProcessCmdKey(ref msg,key);}
  if(aiming&&(key==Keys.Space||key==Keys.Enter||key==Keys.Left||key==Keys.Right||key==Keys.Up||key==Keys.Down)){AimKey(key);return true;}
  if(key==Keys.Escape&&clip!=null){Close();return true;}
  if(key==Keys.Escape){
   if(more)more=false;
   else if(opening||movie!=null)ClosePlayer();
   else if(busy)ResetPlan();
   else if(detail)detail=false;
   else if(tuning)tuning=false;
   else add=-1;
  }else if(more)return base.ProcessCmdKey(ref msg,key);
  else if(movie!=null&&key==Keys.Space)TogglePlayer();
  else if(opening||movie!=null)return base.ProcessCmdKey(ref msg,key);
  else if(key==(Keys.Control|Keys.S))SaveLayout();
  else if(key==(Keys.Control|Keys.O))LoadLayout();
  else if(plans!=null&&plans[choice].shots.Count>0){
   if(key==Keys.Space&&(!tuning||trial!=null))PlayShot(step);
   else if(!tuning&&key==Keys.Left)step=Math.Max(0,step-1);
   else if(!tuning&&key==Keys.Right)step=Math.Min(plans[choice].shots.Count-1,step+1);
   else return base.ProcessCmdKey(ref msg,key);
  }else return base.ProcessCmdKey(ref msg,key);
  Refresh();return true;
 }
 [STAThread] static void Main(string[] args){
  Application.EnableVisualStyles();
   if(args.Length>0&&args[0]=="--test")
    Engine.modelDir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"ClearTableLab-test-"+Guid.NewGuid().ToString("N"));
  using(var d=new Desk(args.Length==0||args[0]!="--test")){
   if(args.Length>0&&args[0]=="--test"){try{
    using(var bmp=new Bitmap(1240,780))using(var graphics=Graphics.FromImage(bmp)){d.Draw(graphics,1240,780);bmp.Save("preview.png");}
    var demo=d.plans.First();
    var three=Engine.LeaveMap(d.balls,demo,0);
    var two=Engine.LeaveMap(d.balls,new Route{shots=demo.shots.Take(2).ToList()},0);
    int wide=two.Cast<bool>().Count(v=>v),narrow=three.Cast<bool>().Count(v=>v);
    if(narrow==0||three.Cast<bool>().Zip(two.Cast<bool>(),(a,b)=>a&&!b).Any(a=>a))throw new Exception("area");
    if(Contours(new bool[,]{{true,true,true},{true,false,true},{true,true,true}}).Count!=2)throw new Exception("hole");
    d.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,659,681,0));
    if(d.showArea)throw new Exception("hide area");
    d.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,659,681,0));
    if(!d.showArea)throw new Exception("show area");
    Console.WriteLine("Area samples 2/3 shots "+wide+" / "+narrow);
    d.detail=true;
    using(var bmp=new Bitmap(1240,780))using(var graphics=Graphics.FromImage(bmp)){d.Draw(graphics,1240,780);bmp.Save("pocket.png");}
    d.step=1;using(var bmp=new Bitmap(1240,780))using(var graphics=Graphics.FromImage(bmp)){d.Draw(graphics,1240,780);bmp.Save("corner.png");} d.step=0;d.detail=false;d.buttons.Clear();
    foreach(bool group in new[]{false,true}){
     var r=Engine.Solve(d.balls,group).First();
     Console.WriteLine(string.Join(",",r.shots.Select(a=>a.ball)));
     if(r.shots.Count==0||r.stable!=r.shots.Count)throw new Exception("demo");
    }
    var blocked=new Dictionary<int,V>{{0,new V(400,635)},{8,new V(1900,635)}};
    var easy=new Dictionary<int,V>{{0,new V(1270,795)},{8,new V(1270,350)}};
    var safe=Engine.Solve(easy,false).First();
    if(safe.shots.Count!=1||safe.stable!=1||safe.success<125)throw new Exception("black");
    if(Engine.Solve(blocked,false).First().shots.Count!=0)throw new Exception("risky long cut");
    for(int i=0;i<6;i++)blocked.Add(9+i,new V(400+75*Math.Cos(i*Math.PI/3),635+75*Math.Sin(i*Math.PI/3)));
    if(Engine.Solve(blocked,false).First().shots.Count!=0)throw new Exception("blocked");
    d.step=1;
    d.OnMouseDown(new MouseEventArgs(MouseButtons.Right,1,338,321,0));
    if(!d.balls.ContainsKey(1))throw new Exception("preview");
    d.ResetPlan();
    d.OnMouseDown(new MouseEventArgs(MouseButtons.Right,1,338,321,0));
    if(d.balls.ContainsKey(1))throw new Exception("edit");
        d.Demo();d.Search(true);
    var line=d.plans.First().shots;
    if(line.Count==0)throw new Exception("K");
    Shot first=line.First();
    Console.WriteLine("K "+string.Join(",",first.moved.Keys)+" shots "+line.Count+" spin "+first.spin+" side "+first.side+" power "+first.power);
    d.Tune(first);
    using(var bmp=new Bitmap(1240,780))using(var graphics=Graphics.FromImage(bmp)){d.Draw(graphics,1240,780);bmp.Save("trial.png");}
    d.Adopt();d.step=1;
    foreach(var k in first.moved)if((d.Before()[k.Key]-k.Value.Last()).len()>.01)throw new Exception("position");
    var setup=new Dictionary<int,V>{{0,new V(1270,720)},{1,new V(1270,550)}};
    var follow=Engine.TryShot(setup,1,1,2,0,30);
    var draw=Engine.TryShot(setup,1,1,-2,0,30);
    var harder=Engine.TryShot(setup,1,1,-2,0,40);
    if(follow.path.Last().y>=follow.ghost.y||draw.path.Last().y<=draw.ghost.y||harder.path.Last().y<=draw.path.Last().y||Engine.TryShot(setup,1,1,0,0,5)!=null)throw new Exception("power");
    foreach(int direction in new[]{1,-1}){
     setup[0]=new V(1270-670*direction,1100);
     Shot l=Engine.TryShot(setup,1,1,0,-2,42),r=Engine.TryShot(setup,1,1,0,2,42);
     if(l.rails!=1||r.rails!=1||(r.path.Last().y-l.path.Last().y)*direction<=0)throw new Exception("spin");
     Console.WriteLine("rail L/R "+l.path.Last().y+" "+r.path.Last().y);
    }
    d.RailDemo();
    if(d.trial==null||d.trial.rails!=1)throw new Exception("practice");
    d.english=-2;d.RefreshTrial();var left=d.trial.path.Last();
    d.english=2;d.RefreshTrial();var right=d.trial.path.Last();
    Console.WriteLine("practice difference "+(left-right).len());
    d.Adopt();
        d.AngleDemo();
    var mid=d.trial;
    using(var bmp=new Bitmap(1240,780))using(var graphics=Graphics.FromImage(bmp)){d.Draw(graphics,1240,780);bmp.Save("angles.png");}
    d.strength=75;d.RefreshTrial();
    if(!(mid.at20>d.trial.at20&&mid.rolling<d.trial.rolling&&Math.Abs(mid.initial-d.trial.initial)<.01))throw new Exception("angles");
    foreach(int power in new[]{40,55,75,90}){
     d.strength=power;d.RefreshTrial();var coarse=d.trial;
     Engine.MaxStep=.002;d.RefreshTrial();var fine=d.trial;
     Engine.MaxStep=.016;
     Console.WriteLine("{0}% initial {1:F2} 20cm {2:F2} roll {3:F2} error {4:F3}",power,coarse.initial,coarse.at20,coarse.rolling,Math.Abs(coarse.at20-fine.at20));
     if(!(Math.Abs(coarse.at20-fine.at20)<.25&&Math.Abs(coarse.rolling-fine.rolling)<.01))throw new Exception("step");
    }
    d.Demo();
    foreach(bool k in new[]{false,true}){
     d.Search(k);
     foreach(var route in d.plans){
      var start=d.balls;
      foreach(var shot in route.shots){
       var f=Engine.Replay(start,shot);
       var final=f.Frame(f.duration);
       start=Engine.After(start,shot);
       if(final.Count!=start.Count||start.Any(b=>(b.Value-final[b.Key]).len()>.005))throw new Exception("replay mismatch");
      }
     }
    }
    d.BeginBreak();
    using(var bmp=new Bitmap(1240,780))using(var graphics=Graphics.FromImage(bmp)){d.Draw(graphics,1240,780);bmp.Save("rack.png");}
    foreach(int power in new[]{20,85,100})foreach(int spin in new[]{0,-1,1}){
     var f=Engine.Break(d.cueSpot,0,power,spin);
     var end=f.Frame(f.duration);
     Console.WriteLine("power "+power+" spin "+spin+" time "+f.duration+" sunk "+string.Join(",",f.sunk.Keys));
     if(f.duration>=60||end.Count+f.sunk.Count!=16||end.Any(b=>!Engine.OnCloth(b.Value)||end.Any(z=>z.Key!=b.Key&&(z.Value-b.Value).len()<2*Engine.R-.001)))throw new Exception("break end");
    }
    d.StartFilm(Engine.Break(d.cueSpot,0,85,0));d.elapsed=wind+.50;
    using(var bmp=new Bitmap(1240,780))using(var graphics=Graphics.FromImage(bmp)){d.Draw(graphics,1240,780);bmp.Save("break.png");}
    d.elapsed=wind+d.movie.duration;d.UseBreak();
    Console.WriteLine("remaining "+d.balls.Count+" add "+d.add);
    if(d.balls.ContainsKey(0)&&d.balls.ContainsKey(8)){var sw=System.Diagnostics.Stopwatch.StartNew();d.Analyze();Console.WriteLine("solve "+sw.Elapsed+" shots "+d.plans.First().shots.Count);}
    d.BeginBreak();d.StartFilm(Engine.Break(new V(550,495),-10,70,1));
    if(!d.movie.sunk.ContainsKey(0))throw new Exception("scratch test");
    d.UseBreak();
    if(d.add!=0||d.balls.ContainsKey(0))throw new Exception("scratch");
    d.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,160,275,0));
    if(!d.balls.ContainsKey(0))throw new Exception("replacement");
    for(int h=0;h<6;h++){
     var m=Engine.mouths[h];
     if(Math.Abs((m.right-m.left).len()-2*m.radius-m.width)>.0001)throw new Exception("width");
     foreach(int sign in new[]{-1,1}){
      double gap=m.width/2-Engine.R;
      V from=m.center-m.outward*300+m.across*(sign*(gap-.2));
      if(Engine.Sweep(from,m.outward,360).hole!=h)throw new Exception("entry");
      var hit=Engine.Sweep(from+m.across*(sign*.4),m.outward,360);
      if(!hit.jaw||hit.hole>=0||hit.normal.dot(m.outward)>=0)throw new Exception("jaw");
     }
    }
    if(Engine.FindEntry(new V(300,90),1)!=null)throw new Exception("thin side");
    if(Engine.FindEntry(new V(500,Engine.R),0)==null)throw new Exception("rail ball");
    if(Engine.Sweep(new V(600,700),new V(0,-1),1000).distance!=700-Engine.R)throw new Exception("cushion");
    Console.WriteLine("Pocket checks OK");
    Func<int,int,MouseEventArgs> mouse=(x,y)=>new MouseEventArgs(MouseButtons.Left,1,x,y,0);
    d.Demo();
    d.OnMouseDown(mouse(1100,602));d.OnMouseMove(mouse(1210,580));
    if(!d.tuning||d.strength!=100)throw new Exception("side slider");
    d.OnMouseUp(mouse(1210,580));d.OnMouseMove(mouse(1020,580));
    if(d.strength!=100)throw new Exception("release");
    d.OnMouseDown(mouse(1100,602));d.OnMouseMove(mouse(900,690));
    if(d.strength!=1)throw new Exception("bottom power");
    d.OnMouseUp(mouse(1150,600));
    d.AngleDemo();
    d.OnMouseDown(mouse(995,578));d.OnMouseMove(mouse(1006,600));d.OnMouseUp(mouse(1006,600));
    if(d.english<=0||d.high>=0||d.trial==null||Math.Abs(d.english-Math.Round(d.english))<.01)throw new Exception("custom");
    var replay=Engine.Replay(d.balls,d.trial);
    if((replay.Frame(replay.duration)[0]-d.trial.path.Last()).len()>.005)throw new Exception("custom replay");
    using(var bmp=new Bitmap(1240,780))using(var graphics=Graphics.FromImage(bmp)){d.Draw(graphics,1240,780);bmp.Save("custom.png");}
    d.OnMouseDown(mouse(1143,509));d.OnMouseUp(mouse(1143,509));
    if(d.high!=0||d.english!=0)throw new Exception("center");
    d.BeginBreak();
    d.OnMouseDown(mouse(1000,228));d.OnMouseMove(mouse(1199,187));
    if(d.breakPower!=100)throw new Exception("max");
    d.OnMouseMove(mouse(800,185));
    if(d.breakPower!=20)throw new Exception("min");
    d.OnMouseUp(mouse(1128,230));
    if(d.breakPower!=80)throw new Exception("release power");
    d.OnMouseDown(mouse(1020,489));d.OnMouseMove(mouse(950,300));
    if(Math.Abs(d.breakSpin*d.breakSpin+d.breakSide*d.breakSide-8)>.001)throw new Exception("clamp");
    d.OnMouseUp(mouse(995,458));
    if(d.breakSide>=0||d.breakSpin<=0)throw new Exception("break tip");
    using(var bmp=new Bitmap(1240,780))using(var graphics=Graphics.FromImage(bmp)){d.Draw(graphics,1240,780);bmp.Save("custom-break.png");}
    Console.WriteLine("Input checks OK");
    d.ClosePlayer();d.balls.Clear();d.ResetPlan();
    using(var img=new Bitmap(1240,780))using(var canvas=Graphics.FromImage(img)){
     Action render=()=>{canvas.ResetTransform();d.Draw(canvas,1240,780);};
     render();img.Save("empty.png");
     d.Demo();d.Tune(d.plans[0].shots[0]);d.strength=1;d.RefreshTrial();
     if(d.trial!=null)throw new Exception("trial should be invalid");
     render();img.Save("weak.png");
     d.tuning=false;d.more=true;render();img.Save("menu.png");d.more=false;
     d.ResetPlan();render();
    }
    Console.WriteLine("Empty, editing and invalid shot OK");
    d.ClosePlayer();d.Demo();d.Search(false,true);
    var bank=d.plans.First().shots.First();
    Console.WriteLine("bank "+bank.ball+" "+bank.Destination+" "+d.plans[0].shots.Count);
    if(!bank.Bank)throw new Exception("bank");
    using(var bmp=new Bitmap(1240,780))using(var graphics=Graphics.FromImage(bmp)){d.Draw(graphics,1240,780);bmp.Save("bank.png");}
    d.Tune(bank);
    if(d.trial==null||!d.trial.Bank)throw new Exception("lost bank");
    d.PlayShot(0);
    var keys=d.movie.tracks[bank.ball];
    var key=keys.First(k=>(k.pos-bank.entry.bounce).len()<.001);
    if(key.time>=d.movie.sunk[bank.ball])throw new Exception("timing");
    d.elapsed=wind+key.time;
    using(var bmp=new Bitmap(1240,780))using(var graphics=Graphics.FromImage(bmp)){d.Draw(graphics,1240,780);bmp.Save("rolling.png");}
    var orientation=d.movie.orientations[bank.ball];
    if(Math.Abs(orientation.w)>.99999)throw new Exception("no rotation");
    d.movie.Frame(0);d.movie.Frame(d.elapsed-wind);
    if(!orientation.Equals(d.movie.orientations[bank.ball]))throw new Exception("seek");
    var startBalls=d.Before();
    var target=startBalls[bank.ball];
    var obstruction=new Dictionary<int,V>(startBalls);
    obstruction[15]=(target+bank.entry.bounce)*.5;
    if(Engine.TryShot(obstruction,bank.ball,bank.hole,bank.spin,bank.side,bank.power,bank.entry)!=null)throw new Exception("first leg");
    obstruction[15]=(bank.entry.bounce+bank.aim)*.5;
    if(Engine.TryShot(obstruction,bank.ball,bank.hole,bank.spin,bank.side,bank.power,bank.entry)!=null)throw new Exception("return leg");
    if(Engine.TryShot(startBalls,bank.ball,bank.hole,bank.spin,bank.side,1,bank.entry)!=null)throw new Exception("underpowered");
    Console.WriteLine("roll OK "+key.time+" total "+d.movie.duration);
    d.ClosePlayer(); d.Demo();
    using(var img=new Bitmap(910,620))using(var canvas=Graphics.FromImage(img)){
     Action render=()=>{canvas.ResetTransform();d.Draw(canvas,910,620);};
     Action<int,int> click=(x,y)=>{
      var pos=mouse((int)Math.Round(x*d.scale+d.ox),(int)Math.Round(y*d.scale+d.oy));
      d.OnMouseDown(pos);d.OnMouseUp(pos);render();
     };
     render();click(902,41);if(!d.more)throw new Exception("more");
     click(450,380);if(d.more)throw new Exception("close menu");
     d.balls=blocked;d.Analyze();render();
     if(d.plans[0].shots.Count!=0)throw new Exception("blocked");
     d.Demo();render();click(464,681);
     if(d.movie==null)throw new Exception("play");
     click(464,708);if(!d.paused)throw new Exception("pause");
     click(1154,41);if(d.movie!=null)throw new Exception("exit");
     click(1112,602);click(1060,602);if(d.trial!=null||!d.tuning)throw new Exception("invalid state");
     click(1162,146);if(d.tuning)throw new Exception("cancel");
     click(1016,41);if(!d.stripe||d.plans!=null)throw new Exception("group switch");
     click(1141,41);if(d.plans[0].shots.Count<1)throw new Exception("analyze");
     img.Save("compact.png");
     Console.WriteLine("Small-window controls OK");
    d.PlayShot(0);
    if(!d.continuous)throw new Exception("default continuous playback");
    for(int i=0;i<d.sequence.Length;i++){
     Film current=d.movie;var last=current.Frame(current.duration);
     d.AdvancePlayback(current.duration+wind-d.elapsed+.01);
     if(i==d.sequence.Length-1){
      if(!d.Finished||d.ticker.Enabled)throw new Exception("continuous end");
      break;
     }
     if(d.playing!=i+1||Math.Abs(d.elapsed-.01)>.0001)throw new Exception("frame carry");
     var next=d.movie.Frame(0);
     if(next.Count!=last.Count||last.Any(k=>(next[k.Key]-k.Value).len()>.001||!current.orientations[k.Key].Equals(d.movie.orientations[k.Key])))throw new Exception("transition");
    }
    d.ClosePlayer();Console.WriteLine("Continuous playback OK");
    d.TestTechniques();
    foreach(double y in new[]{Engine.R,Engine.R+25}){
     var b=new Dictionary<int,V>{{0,new V(820,1050)},{1,new V(1270,460)},{3,new V(2050,y)},{8,new V(620,770)},{9,new V(1840,y)},{11,new V(2285,y)}};
     var routes=Engine.Solve(b,false);var recommended=routes[0];
     if(recommended.shots.Count!=1||recommended.samples!=Engine.Trials||recommended.stable!=1||recommended.through[0]<125)throw new Exception("rail strategy");
     Console.WriteLine("Rail gap "+(y-Engine.R)+" first "+recommended.through[0]+"/"+recommended.samples+" freed "+recommended.shots[0].freed+" times "+recommended.opened[0]);
    }
    }}catch(Exception ex){Console.WriteLine(ex.Message);Environment.ExitCode=1;}
    return;
   }
   Application.Run(d);
  }
 }
}
































