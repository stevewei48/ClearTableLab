using System;
using System.Drawing;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class Desk {
 const string ink="1D1D1F",blue="006DDF",rule="E3E4E7",soft="F1F2F5",sky="E6F1FF",green="16784B",orange="A34B00",paper="FFFFFF";
 bool more;
 PointF hover=new PointF(-100,-100);
 void Divider(float x,float y,float width){
  using(var pen=new Pen(C(rule),1))g.DrawLine(pen,x,y,x+width,y);
 }
 void Card(float x,float y,float w,float h,float r=22){
  Box(x-1,y+1,w+2,h+2,"E6E7EA",r+1);
  Box(x,y,w,h,paper,r);
 }
 void ShadowTable(){
  for(int j=12;j>0;j--){
   int v=245-(13-j)*(13-j)/6;
   Box(30-j,137-j*.45f,868+2*j,468+j*1.35f,v.ToString("X2")+v.ToString("X2")+(v+2).ToString("X2"),27+j);
  }
 }
 void Segments(float x,float y,float width,string[] labels,int active,Action<int> click,float height=34){
  Box(x,y,width,height,"E9E9ED",10);
  float w=(width-6)/labels.Length;
  for(int i=0;i<labels.Length;i++){
   int n=i;float left=x+3+i*w;
   if(i==active){
    Box(left,y+4,w,height-6,"D5D7DC",8);Box(left,y+3,w,height-6,paper,8);
   }else if(new RectangleF(left,y,w,height).Contains(hover))Box(left,y+3,w,height-6,"F3F4F7",8);
   T(labels[i],left+w/2,y+height/2,14,i==active?ink:"55565A",i==active,true);
   Hit(left,y,w,height,()=>click(n));
  }
 }
 void Word(string text,float x,float y,float width,Action click,string color=blue){
  if(new RectangleF(x,y-17,width,34).Contains(hover))Box(x,y-17,width,34,soft,10);
  T(text,x+width/2,y,15,color,false,true);Hit(x,y-17,width,34,click);
 }
 void Tool(float x,string label,Action click,int icon){
  if(new RectangleF(x,22,105,38).Contains(hover))Box(x,22,105,38,"E7E8EB",12);
  using(var p=new Pen(C(ink),1.6f)){
   p.StartCap=p.EndCap=LineCap.Round;
   if(icon==0){
    g.DrawLines(p,new[]{new PointF(x+12,48),new PointF(x+13,43),new PointF(x+24,32),new PointF(x+28,36),new PointF(x+17,47),new PointF(x+12,48)});
    g.DrawLine(p,x+22,34,x+26,38);
   }else{
    for(int i=0;i<3;i++)for(int j=0;j<=i;j++)g.DrawEllipse(p,x+10+i*6,38+(j-i*.5f)*6.5f,4.8f,4.8f);
   }
  }
  T(label,x+36,41,15,ink);Hit(x,22,105,38,click);
 }
 void Header(){
  Dot(new PointF(52,41),18,ink);Dot(new PointF(52,41),10,paper);T("8",52,40,16,ink,true,true);
  T("清台研习室",81,40,22,ink,true);
  T("准度",268,41,14,muted);
  Segments(309,22,191,new[]{"三档","四档","五档"},Engine.AimLevel-3,n=>{
   if(Engine.AimLevel==n+3)return;
   Engine.AimLevel=n+3;requestedLevel=n+3;
   if(busy||plans!=null)Search(kOnly,bankOnly,technique);
   else Invalidate();
  },38);
  Tool(510,"编辑球形",ResetPlan,0);Tool(619,"冲球训练",BeginBreak,1);
  Word("人机对战",723,41,84,HumanLobby);Word("AI 对战",807,41,73,ChooseDuel);
  if(more||new RectangleF(882,22,40,38).Contains(hover))Box(882,22,40,38,rule,12);
  using(var pen=new Pen(C(ink),1.6f))g.DrawEllipse(pen,891,30,22,22);
  for(int j=-1;j<=1;j++)Dot(new PointF(902+5*j,41),1.45f,ink);
  Hit(882,22,40,38,()=>more=true);
  Segments(928,22,148,new[]{"全色","花色"},stripe?1:0,n=>{if(stripe!=(n==1)){
   if(retained!=null&&retained.lines!=null)ShowGroup(retained,n);
   else{stripe=n==1;ResetPlan();}
  }},38);
  if(busy)Btn("取消分析",1092,21,118,ResetPlan,false,40);
  else Btn("分析清台",1092,21,118,Analyze,true,40);
  Divider(30,82,1180);
 }
 void TechniqueDemo(){
  balls=new System.Collections.Generic.Dictionary<int,V>{{8,new V(550,360)}};
  switch(technique){
   case Kind.Combo:balls[0]=new V(1140,710);balls[1]=new V(1260,260);balls[3]=new V(1270,160);break;
   case Kind.Kiss:balls[0]=new V(1040,992);balls[1]=new V(1080,570);balls[10]=new V(1050,382);break;
   case Kind.Jump:balls[0]=new V(1270,1100);balls[9]=new V(1270,800);balls[1]=new V(1270,360);break;
  }
  stripe=false;Search(false,false,technique);
 }
 void MoreMenu(){
  buttons.Clear();
  Card(659,69,229,591,17);
  string[] labels={"打开球形…","保存球形…","载入示例","首杆翻袋","首杆 K 球","首杆传球","首杆借下","首杆跳球","分离角练习","加塞练习","清空球桌","自主训练…","精彩回放…","走位对比 · 吃一库"};
  Action[] f={LoadLayout,SaveLayout,Demo,()=>Search(false,true),()=>Search(true),()=>Search(false,false,Kind.Combo),()=>Search(false,false,Kind.Kiss),()=>Search(false,false,Kind.Jump),AngleDemo,RailDemo,()=>{balls.Clear();ResetPlan();},OpenTraining,OpenHighlights,DemoLab};
  int y=79;
  for(int i=0;i<labels.Length;i++){
   if(i==3||i==8||i==10){Divider(675,y+3,197);y+=7;}
   int n=i;
   if(new RectangleF(666,y,215,39).Contains(hover))Box(666,y,215,39,sky,9);
   T(labels[i],681,y+19,15,i==10?"C33228":ink);
   if(i==3&&bankOnly||i==4&&kOnly||technique!=Kind.Standard&&i==4+(int)technique)Dot(new PointF(858,y+19),4,blue);
   Hit(666,y,215,39,()=>{more=false;f[n]();});
   y+=39;
  }
 }
 void Palette(){
  T(add>=0?"点击球桌放置"+(add==0?"母球":add+" 号球"):"编辑球形",39,657,19,ink,true);
  T(add>=0?"右键取消":"拖动移位，右键移除",722,657,14,muted);
  for(int j=0;j<16;j++){
   int id=j,x=56+54*j;
   if(balls.ContainsKey(j)){Dot(new PointF(x,708),18,"E4E5E9");T(j==0?"白":j.ToString(),x,708,14,muted,false,true);}
   else{if(add==j)Dot(new PointF(x,708),22,blue);Ball(j,new PointF(x,708),17);Hit(x-22,685,44,46,()=>{if(busy)ResetPlan();add=id;});}
  }
 }
 void PlayGlyph(float x,float y,Action play,bool pause=false){
  Dot(new PointF(x,y),26,InBall(hover,x,y,27)?"055FC6":blue);
  using(var b=new SolidBrush(C(paper))){
   if(pause){g.FillRectangle(b,x-8,y-9,5,18);g.FillRectangle(b,x+3,y-9,5,18);}
   else g.FillPolygon(b,new[]{new PointF(x-6,y-10),new PointF(x+11,y),new PointF(x-6,y+10)});
  }
  Hit(x-27,y-27,54,54,play);
 }
 void Skip(float x,float y,int dir,Action fn,bool enabled){
  using(var pen=new Pen(C(enabled?ink:"C4C5C9"),2.6f)){
   pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
   g.DrawLines(pen,new[]{new PointF(x-dir*3,y-7),new PointF(x+dir*4,y),new PointF(x-dir*3,y+7)});
  }
  if(enabled)Hit(x-20,y-20,40,40,fn);
 }
 bool showArea=true;
 Route mappedRoute;
 int mappedStep;
 List<PointF[]> area;
 // March along the boundary between successful and failed samples. Separate
 // loops preserve holes around obstructions, including diagonal contacts.
 static List<PointF[]> Contours(bool[,] map){
  var loops=new List<PointF[]>();
  var edges=new Dictionary<Point,Point>();
  int w=map.GetLength(0),h=map.GetLength(1);
  Func<int,int,bool> test=(x,y)=>x>=0&&x<w&&y>=0&&y<h&&map[x,y];
  for(int j=-1;j<h;j++)for(int i=-1;i<w;i++){
   bool[] inside={test(i,j),test(i+1,j),test(i+1,j+1),test(i,j+1)};
   int x=2*i-w+1,y=2*j-h+1;
   Point[] mid={new Point(x+1,y),new Point(x+2,y+1),new Point(x+1,y+2),new Point(x,y+1)};
   for(int a=0;a<4;a++)if(inside[a]&&!inside[(a+1)%4]){
    int b=(a+3)%4;
    while(inside[b])b=(b+3)%4;
    edges.Add(mid[a],mid[b]);
   }
  }
  float unit=K*Engine.Cell/2;
  while(edges.Count>0){
   Point start=edges.Keys.First(),p=start;
   var loop=new List<PointF>();
   do{
    loop.Add(new PointF(p.X*unit,p.Y*unit));
    var next=edges[p];
    edges.Remove(p);p=next;
   }while(p!=start);
   loops.Add(loop.ToArray());
  }
  return loops;
 }
 void DrawArea(Dictionary<int,V> before,Route route){
  if(mappedRoute!=route||mappedStep!=step){
   area=Contours(Engine.LeaveMap(before,route,step));
   mappedRoute=route;mappedStep=step;
  }
  var s=route.shots[step];
  var p=P(s.path.Last());
  V axis=Engine.FinishAxis(s);
  var state=g.Save();
  g.TranslateTransform(p.X,p.Y);
  g.RotateTransform((float)(Math.Atan2(axis.y,axis.x)*180/Math.PI));
  using(var path=new GraphicsPath())
  using(var fill=new SolidBrush(Color.FromArgb(66,C(mint))))
  using(var edge=new Pen(Color.FromArgb(160,C(mint)),1)){
   foreach(var loop in area)path.AddPolygon(loop);
   if(path.PointCount>0){g.FillPath(fill,path);g.DrawPath(edge,path);}
  }
  g.Restore(state);
 }
 void ShotDeck(Route route,Shot s){
  int count=step==0?route.samples:route.through[step-1];
  string passed=count==0?"":"    ·    模拟通过 "+route.through[step]+" / "+count;
  T("第 "+(step+1)+" 杆"+passed,40,659,15,muted);
  if(route.shots.Count>1&&!route.shots.Any(a=>a.Special)){
   string angles="平均切角 "+Deg(route.shots.Average(a=>a.angle))+"    ·    最大 "+Deg(route.shots.Max(a=>a.angle));
   T(angles,464,739,13,muted,false,true);
  }
  if(!route.practice&&route.shots.Last().ball==8&&step+1<route.shots.Count&&s.freed==0&&!s.Special&&s.moved.Count==0){
   int key=route.shots[route.shots.Count-2].ball;
   T(step==route.shots.Count-2?"用 "+key+" 号接黑八":"留 "+key+" 号接黑八",40,728,14,green);
  }
  T(s.Description,38,694,21,ink,true);
  if(s.Special)T(s.Hint,40,728,14,muted);else if(s.freed>0)T("同时 K 开 "+s.freed+" 号球   "+route.opened[step]+" / "+count,40,728,14,route.opened[step]<.65*count?orange:green,true);else if(s.moved.Count>0)T("K "+string.Join("、",s.moved.Keys)+" 号球",40,728,14,orange);
  Skip(396,681,-1,()=>step--,step>0);
  PlayGlyph(464,681,()=>PlayShot(step));
  Skip(532,681,1,()=>step++,step+1<route.shots.Count);
  if(step+1<route.shots.Count){
   string next="接 "+route.shots[step+1].ball+" 号";
   if(step+2<route.shots.Count)next+="  →  "+route.shots[step+2].ball+" 号";
   T(showArea?"隐藏走位区":"显示走位区",659,681,15,showArea?blue:ink,false,true);
   T(next,659,711,14,muted,false,true);
   Hit(595,659,128,66,()=>showArea=!showArea);
  }
  using(var pen=new Pen(C(detail?blue:ink),1.7f)){
   g.DrawEllipse(pen,783,672,13,13);g.DrawLine(pen,794,683,800,689);
   g.DrawLine(pen,786,678.5f,793,678.5f);if(!detail)g.DrawLine(pen,789.5f,675,789.5f,682);
  }
  T(detail?"关闭放大":"放大袋口",806,681,15,detail?blue:ink);Hit(776,660,112,42,()=>detail=!detail);
  if(!s.Special&&s.live==null)Word("走位对比",765,730,130,()=>RouteLab(route,s));
 }
 void Sidebar(Route route,Shot s){
  Card(923,112,287,627);
  if(retained!=null&&retained.lines!=null&&!tuning){
   int pick=retained.pick;
   T(pick<0?"暂不定色":pick==0?"建议全色":"建议花色",783,622,14,pick<0?orange:green,true,true);
   T("全色 "+retained.lines[0].top.stable+" 杆   ·   花色 "+retained.lines[1].top.stable+" 杆",637,622,13,muted,false,true);
  }
  if(busy){
   T(retained==null?"正在分析":"正在比较全色和花色",945,152,21,ink,true);
   T("比较走位并复测后续进球",945,204,15,muted);
   T("移动球或按 Esc 可取消",945,234,14,muted);
   return;
  }
  if(!tuning&&s==null){
   T(route==null?"摆球":"暂无路线",945,152,21,ink,true);
   T(!balls.ContainsKey(0)||!balls.ContainsKey(8)?"请先放置母球和黑八":route==null?"选好球组后点击「分析清台」":kOnly?"未找到首杆 K 球路线":bankOnly?"未找到首杆翻袋路线":technique!=Kind.Standard?"未找到可行的"+TechniqueName+"线路":"没有把握足够的进球路线",945,205,15,muted);
   if(route!=null&&CanStudy(balls)&&!busy){
    if(route.studyFailed)T("未找到可连续进袋的完整路线",945,328,14,orange);
    else Word("试走到黑八",944,328,115,StudyFinish);
   }
   if(technique!=Kind.Standard)Word("载入"+TechniqueName+"示例",940,265,102,TechniqueDemo);
   else Word("载入示例",941,265,80,Demo);
   Word("清空球桌",1040,265,80,()=>{balls.Clear();ResetPlan();},"C33228");
   return;
  }
  if(!tuning){
   bool complete=route.shots.Last().ball==8&&!route.practice;
   bool isolated=!complete&&!route.practice&&route.shots.Count==1&&route.continuation>=0&&route.continuation<.35&&s.freed==0;
   T(route.practice?"仅供练习":isolated?"单杆参考":bankOnly?"首杆翻袋":kOnly?"首杆 K 球":technique!=Kind.Standard?"首杆"+TechniqueName:complete?"清台路线":"建议路线",945,150,21,ink,true);
   bool study=route.practice&&route.shots.Last().ball==8;
   string badge=study?"模拟清台 "+route.success+" / "+route.samples:route.practice?"高风险":isolated?"后续风险高":complete&&route.samples>0?(route.adjust?"微调模拟 ":"模拟清台 ")+route.success+" / "+route.samples:"先打 "+route.shots.Count+" 杆";
   T(badge,1124,151,13,complete?green:orange,true,true);
   if(route.samples>0){
    Hit(1061,132,131,37,()=>{
     string msg="准度 "+Engine.AimLevel+" 档，瞄准误差为原版的 "+Math.Round(100*Engine.AimScale)+"%。\n三档沿用原版，四档和五档会细调袋口瞄准点，并尝试更薄的切球。力度和击点误差不变。\n\n复测 "+route.samples+" 次，按落位重新瞄准原定袋口。\n";
     if(route.adjust)msg+="模拟时根据白球实际停位微调力度、击点，黑八可改选袋口。回放展示理想落位。\n";
     for(int j=0;j<route.shots.Count;j++){
      var a=route.shots[j];
      int attempts=j==0?route.samples:route.through[j-1];
      msg+="\n第 "+(j+1)+" 杆（"+a.ball+" 号）  通过 "+route.through[j]+" / "+attempts;
      if(a.freed>0)msg+="，同时 K 开 "+a.freed+" 号 "+route.opened[j]+" 次";
     }
     msg+="\n\n通过指目标球进袋、母球留台且模拟有效。每杆只统计前面各杆已通过的样本。\n\n自动推荐要求每杆至少 40 个有效尝试，通过率至少 65%，并检查袋角余量。考虑瞄准、力度、击点、贴库出杆和翻袋反弹误差，跳球另计起跳角误差。默认参数未经实测校准。";
     if(route.shots.Count>1)msg+="\n\n绿色走位区按 12 毫米间隔采样。保持后续杆法、力度和袋口，按母球位置重新瞄准，检查最多两杆能否连续打进。区域仅表示理想出杆下的可行落位。";
     MessageBox.Show(this,msg,"路线复测",MessageBoxButtons.OK,MessageBoxIcon.Information);
    });
   }   if(plans.Count>1)Segments(941,180,251,Enumerable.Range(1,plans.Count).Select(i=>"方案 "+i).ToArray(),choice,n=>{choice=n;step=0;});
   int start=plans.Count>1?224:183,dy=Math.Min(57,((complete?479:444)-start)/route.shots.Count);
   for(int i=0;i<route.shots.Count;i++){
    int n=i,y=start+dy*i;
    Shot a=route.shots[i];
    bool active=i==step;
    if(active||new RectangleF(935,y,263,dy).Contains(hover))Box(935,y,263,dy-1,active?sky:soft,10);
    int cy=y+dy/2;
    Ball(a.ball,new PointF(960,cy),Math.Min(13,dy*.36f));
    T(a.Label+Engine.names[a.hole],984,cy,14,active?blue:ink,active);
    T(a.Stroke+(a.side<0?"左":a.side>0?"右":"")+(!a.Special&&a.moved.Count>0?" K":""),1065,cy,13,muted);
    T(a.power+"%",1165,cy,14,active?blue:muted,false,true);
    Hit(935,y,263,dy,()=>step=n);
   }
   if(!complete){
    if(!route.practice&&CanStudy(balls)&&route.shots.Count<=4&&!kOnly&&!bankOnly&&technique==Kind.Standard){
     if(route.studyFailed)T("未找到可连续进袋的完整路线",945,420,14,orange);
     else Word("试走到黑八",946,420,242,StudyFinish);
    }
    T(route.practice?"仅演示线路，不建议实战使用":route.stopReason??"请根据实际落位重新分析",946,461,14,orange);
   }
  }else{
   T("试杆",945,146,21,ink,true);
   Word("取消",1132,146,60,()=>tuning=false);
   Angles(route.shots[step]);
   if(s==null)s=new Shot{spin=high,side=english,power=strength,angle=route.shots[step].angle};
  }
  Divider(944,483,245);
  T("击点与力度",945,510,16,ink,true);
  if(!tuning)Word("调整",1125,510,64,()=>Tune(s));
  else Word("回中",1125,510,64,()=>{high=english=0;RefreshTrial();});
  TipBall(995,578,48,s.side,s.spin);
  T(s.Stroke+" · "+s.English,1054,546,16,ink,true);
  T(s.Force+"   "+s.power+"%",1054,574,14,muted);
  PowerBar(1060,602,128,s.power,1);
  if(tuning){
   T(TipText(english,high),1066,651,14,muted,false,true);
   if(trial!=null)Btn("采用并重算",945,679,243,Adopt,true,41);
   else T("请调整力度或击点",1066,698,15,orange,true,true);
  }else{
   Divider(944,650,245);
   T("切角",946,685,14,muted);T(Deg(s.angle),990,685,15,ink,true);
   T("分离角",1054,685,14,muted);T(Deg(s.initial),1113,685,15,ink,true);
  }
 }
 void DrawTuning(){
  T("杆法",40,658,15,muted);
  T("加塞",40,708,15,muted);
  Segments(94,641,376,new[]{"低杆","中低","中杆","中高","高杆"},high%1==0?(int)high+2:-1,n=>{high=n-2;english=LimitAxis(english,high);RefreshTrial();});
  Segments(94,691,376,new[]{"强左塞","左塞","无塞","右塞","强右塞"},english%1==0?(int)english+2:-1,n=>{english=n-2;high=LimitAxis(high,english);RefreshTrial();});
  if(trial!=null){
   T(trial.Description,516,659,16,ink,true);
   T(trial.Special?trial.Hint:"切角 "+Deg(trial.angle)+"    ·    "+(trial.moved.Count>0?"K "+string.Join("、",trial.moved.Keys)+" 号":"碰库 "+trial.rails+" 次"),516,705,14,muted);
   PlayGlyph(844,681,()=>PlayShot(step));
  }else{
   T("当前线路不可用",519,659,16,orange,true);
   T("可能力度不足、母球落袋或碰撞过多",519,705,14,muted);
  }
 }
}





