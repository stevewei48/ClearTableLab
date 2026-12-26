using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class Desk {
 const string trialGreen="087A62",trialBlue="1267C3",keepDot="97FFDA",loseDot="FFB261";
 bool labZoom;
 readonly Dictionary<PositionRun,List<PointF[]>> labZones=new Dictionary<PositionRun,List<PointF[]>>();
 void DrawLab(){
  T("走位对比",32,36,24,ink,true);
  string aim=lab.ball>0?lab.ball+" 号"+(lab.hole<0?"": " → "+Engine.names[lab.hole]):"按当前瞄准线试打";
  T(aim,175,37,17,ink,true);
  string cut=double.IsNaN(lab.cut)?"":lab.cut.ToString("0.0")+"°    ·    "+(lab.distance/1000).ToString("0.00")+" m";
  T(cut,355,37,15,muted);
  if(lab.choices.Length>0)Word(labLeave?"看本杆":"看下杆",514,37,88,LabNextView);
  if(lab.choices.Length>1)Word("下杆 · "+(labNext==0?"任意球":labNext+" 号")+"  ›",603,37,140,ChooseNext);
  else if(labNext>0)T("下杆 · "+labNext+" 号",675,37,15,ink,true,true);
  Word(labDots?"隐藏落点":"显示落点",745,37,106,()=>labDots=!labDots);
  Word(labZoom?"全台视图":"放大落点",856,37,108,()=>{labZoom=!labZoom;if(labZoom)labDots=true;});
  Word("统计说明",972,37,117,LabHelp);
  Word("返回",1118,37,92,Close);
  Divider(30,66,1180);
  LabTable(false,106,leftRun,labA);LabTable(true,457,rightRun,labB);
  LabSummary();
  Card(628,351,582,294);
  T("出杆设置",656,385,19,ink,true);
  Segments(786,368,244,new[]{"只改力度","自由击点"},labLocked?0:1,i=>LabLock(i==0));
  Word("重置",1095,385,89,ResetLab);
  Segments(654,413,530,new[]{"常规误差","仅力度误差","控力不稳","低杆不稳","加塞不稳"},labProfile,i=>{
   if(i!=labProfile){labProfile=i;EvaluateLab();}
  },36);
  LabControl(false,labFirstY,labA);LabControl(true,labSecondY,labB);
  T(labLocked?"拖动白球上的红点，两组共用击点":"分别拖动红点，可对比不同杆法",655,620,14,muted);
  string find=labSeeking?"正在找路线…":leftRun!=null&&leftRun.ideal.rails>0?"找不吃库的走位":"找一库走位";
  if(!labSeeking)Word(find,995,620,190,()=>EvaluateLab(false,true));
  else T(find,1090,620,14,muted,false,true);
  Card(628,662,582,100);
  if(labLength>0&&!labSeeking)PlayGlyph(684,712,PlayLab,ticker.Enabled);
  else Dot(new PointF(684,712),25,rule);
  float part=labLength>0?(float)(elapsed/labLength):0;
  Box(738,699,208,6,rule,3);
  if(part*208>6)Box(738,699,208*part,6,blue,3);
  Dot(new PointF(738+208*part,702),6,blue);
  T("同步回放",737,731,14,ink,true);
  T(elapsed.ToString("0.0")+" / "+labLength.ToString("0.0")+" 秒",852,731,13,muted);
  Segments(975,694,210,new[]{"¼×","½×","1×","2×"},labSpeed,i=>labSpeed=i,36);
 }
 void LabControl(bool second,float y,StrokeSetting setting){
  string row=second?"B":"A",colour=second?trialBlue:trialGreen;
  T(row,656,y,17,colour,true);T(setting.power+"%",684,y,18,ink,true);
  TipBall(labTip,y,32,setting.tip.x,setting.tip.y);
  PowerBar(labStart,y,labBar,setting.power,1);
  var run=second?rightRun:leftRun;
  if(run!=null&&run.results!=null){
   string range="理想出杆未接上";
   if(run.lowPower>0){
    float x1=labStart+labBar*(run.lowPower-1)/99,x2=labStart+labBar*(run.highPower-1)/99;
    using(var pen=new Pen(C(colour),2.5f))g.DrawLine(pen,x1-1,y+12,x2+1,y+12);
    range=run.lowPower==run.highPower?"同路线仅 "+run.lowPower+"%":"同路线 "+run.lowPower+"% – "+run.highPower+"%";
   }
   T(range,labStart+labBar/2,y+24,12,run.lowPower>0?colour:muted,false,true);
  }
  Btn((labPractice?"试打 ":"带回 ")+row,1092,y-18,92,()=>TakeLab(setting),false,36);
 }
 void LabTable(bool second,float top,PositionRun run,StrokeSetting setting){
  float y=top-20;
  string row=second?"B":"A",colour=second?trialBlue:trialGreen;
  Box(32,y-13,28,26,colour,8);T(row,46,y,15,paper,true,true);
  T(setting.power+"%    "+setting.Label,73,y,16,ink,true);
  if(run!=null){
   var r=run.ideal;
   T((run.film.cueRails>0?"先解球 · ":"")+(r.rails==0?"不吃库":"吃 "+r.rails+" 库"),275,y,14,muted);
   T(r.Explain,502,y,15,r.kept?colour:orange,true,true);
  }
  const float ratio=.655f;
  var state=g.Save();
  try{
   g.TranslateTransform(32,top);g.ScaleTransform(ratio,ratio);g.TranslateTransform(-30,-130);
   if(labZoom&&run!=null&&run.ideal.potted){
    g.SetClip(new RectangleF(30,130,868,468));
    var center=P(run.ideal.stop);
    const float zoom=2.35f;
    float x=Math.Max(30+434/zoom,Math.Min(898-434/zoom,center.X));
    float yy=Math.Max(130+234/zoom,Math.Min(598-234/zoom,center.Y));
    g.TranslateTransform(464,364);g.ScaleTransform(zoom,zoom);g.TranslateTransform(-x,-yy);
   }
   Table();
   if(run==null){
    foreach(var item in lab.table)Ball(item.Key,P(item.Value),(float)Engine.R*K);
    return;
   }
   var f=run.film;
   var show=f.Frame(Math.Max(0,elapsed-wind));
   if(labLeave)LabLeaveGuide(run,show);
   if(labDots&&run.results!=null)LabScatter(run);
   var cue=f.tracks[0];
   if(!labLeave){
    LabLine(cue.Where(k=>k.time<=f.hitTime),paper,true);
    LabLine(cue.Where(k=>k.time>=f.hitTime),second?"8FD5FF":"89F9D8",false);
    if(f.firstHit>0)LabLine(f.tracks[f.firstHit],gold,false);
    if(lab.ball>0&&lab.ball!=f.firstHit)LabLine(f.tracks[lab.ball],gold,false);
    if(f.contactMarks!=null)foreach(V mark in f.contactMarks){
     Dot(P(mark),5,paper);Dot(P(mark),3,colour);
    }
   }
   var stop=P(cue[cue.Count-1].pos);
   using(var pen=new Pen(C(run.ideal.scratch?"FF9586":paper),2)){
    g.DrawEllipse(pen,stop.X-10,stop.Y-10,20,20);
    if(run.ideal.scratch){g.DrawLine(pen,stop.X-6,stop.Y-6,stop.X+6,stop.Y+6);g.DrawLine(pen,stop.X+6,stop.Y-6,stop.X-6,stop.Y+6);}
   }
   int highlight=labNext>0?labNext:run.ideal.next;
   if(highlight>0&&show.ContainsKey(highlight)){
    var p=P(show[highlight]);using(var pen=new Pen(C("CFEBF0"),1.6f))g.DrawEllipse(pen,p.X-14,p.Y-14,28,28);
   }
   foreach(var item in show){
    if(elapsed<=wind||elapsed>=wind+f.duration)Ball(item.Key,P(item.Value),(float)Engine.R*K);
    else RollingBall(item.Key,P(item.Value),f.orientations[item.Key]);
   }
   if(!labZoom)DrawStick(lab.table[0],lab.dir,elapsed,setting.power);
  }finally{g.Restore(state);}
 }
 void LabLeaveGuide(PositionRun run,Dictionary<int,V> show){
  var r=run.ideal;
  int id=r.next!=0?r.next:labNext;
  if(!r.potted||r.won||!show.ContainsKey(0)||id<=0||!show.ContainsKey(id))return;
  int saved=Engine.AimLevel;
  try{
   Engine.AimLevel=lab.level;
   List<PointF[]> outlines;
   if(!labZones.TryGetValue(run,out outlines))
    labZones[run]=outlines=Contours(Engine.PositionMap(show,id));
   var savedState=g.Save();
   g.TranslateTransform(464,364);
   using(var path=new GraphicsPath())
   using(var fill=new SolidBrush(Color.FromArgb(45,C("7CFFD2"))))
   using(var edge=new Pen(Color.FromArgb(143,C("B0FFE0")),1.6f)){
    foreach(var loop in outlines)if(loop.Length>=3)path.AddPolygon(loop);
    if(path.PointCount>0){g.FillPath(fill,path);g.DrawPath(edge,path);}
   }
   g.Restore(savedState);
   if(!r.kept)return;
   V obj=show[id];var e=Engine.FindEntry(obj,r.hole);if(e==null)return;
   V ghost=obj-(e.aim-obj).unit()*(2*Engine.R);
   Line(show[0],ghost,paper,true);Line(obj,e.aim,gold);
   var p=P(ghost);using(var pen=new Pen(C(paper),1.6f))g.DrawEllipse(pen,p.X-9,p.Y-9,18,18);
  }finally{Engine.AimLevel=saved;}
 }
 void LabLine(IEnumerable<Film.Key> track,string colour,bool dashed){
  var path=track.Select(k=>P(k.pos)).ToArray();
  if(path.Length<2)return;
  using(var pen=new Pen(Color.FromArgb(210,C(colour)),2.8f)){
   if(dashed)pen.DashPattern=new float[]{4,3};
   pen.LineJoin=LineJoin.Round;g.DrawLines(pen,path);
  }
 }
 void LabScatter(PositionRun run){
  float r=labZoom?1.55f:2.55f;
  using(var kept=new SolidBrush(Color.FromArgb(158,C(keepDot))))
  using(var lost=new SolidBrush(Color.FromArgb(200,C(loseDot)))){
   foreach(var result in run.results)if(result.potted){
    var p=P(result.stop);
    g.FillEllipse(result.kept?kept:lost,p.X-r,p.Y-r,2*r,2*r);
   }
  }
 }
 void LabSummary(){
  Card(628,82,582,254);
  int pref=pair==null?0:pair.Preferred;
  string title=pair==null?(labSeeking?"在找另一条走位…":labJob==null?"本次未完成":"正在对比两组出杆…"):
    pair.a.invalid+pair.b.invalid>0?"有异常球位，暂不推荐":
    pref==0?(pair.a.kept+pair.b.kept==0?"两组都没留下进攻":"两组留攻次数接近"):
    (pref>0?"B":"A")+" 多留下 "+Math.Abs(pair.Advantage)+" 次机会";
  if(pair!=null&&lab.ball==(lab.eight?8:9))title=pref==0?"两组收尾结果接近":(pref>0?"B":"A")+" 多赢 "+Math.Abs(pair.Advantage)+" 次";
  T(title,654,117,20,pref>0?trialBlue:pref<0?trialGreen:ink,true);
  T("模拟各 "+Engine.Trials+" 杆 · 准度 "+lab.level+" 档",1010,117,14,muted);
  T("方案",679,159,14,muted,false,true);
  T("合法进球",790,159,14,muted,false,true);
  T(lab.ball==(lab.eight?8:9)?"获胜":"进球可接",909,159,14,muted,false,true);
  T("白球落袋",1023,159,14,muted,false,true);
  T("80% 半径",1137,159,14,muted,false,true);
  Divider(654,179,530);
  LabRow(false,201,pair==null?null:pair.a);LabRow(true,239,pair==null?null:pair.b);
  Divider(654,261,530);
  T(LabComment(),654,284,14,labNote!=""?orange:ink);
  Dot(new PointF(662,312),5,trialGreen);T("可接或获胜",675,312,13,muted);
  Dot(new PointF(775,312),5,"E68C31");T("进球未接上",788,312,13,muted);
  T(labLeave?"浅绿为圈选球的直攻区 · ≤ 45°":"仅绘制合法进球后的白球停位",965,312,13,muted);
 }
 void LabRow(bool second,float y,PositionRun run){
  string c=second?trialBlue:trialGreen;
  T(second?"B":"A",679,y,17,c,true,true);
  T(run==null?"—":run.pots+" / "+run.Size,790,y,15,ink,false,true);
  T(run==null?"—":run.kept+" / "+run.Size,909,y,16,c,true,true);
  T(run==null?"—":run.scratches+" 次",1023,y,15,ink,false,true);
  T(run==null?"—":run.RadiusText,1137,y,15,ink,false,true);
 }
 string LabComment(){
  if(labNote!="")return labNote;
  if(pair==null)return "固定球形和瞄准线，两组使用相同的随机误差。";
  var a=pair.a;var b=pair.b;
  if(a.invalid+b.invalid>0)return "发现 "+(a.invalid+b.invalid)+" 次异常，换个力度再试。";
  if(a.pots+b.pots==0)return a.fouls+b.fouls>Engine.Trials?"先检查合法首碰和白球落袋，再调力度。":"这条线很难打进，建议先回去调整瞄准方向。";
  if(a.setting.power==b.setting.power&&a.setting.tip.Equals(b.setting.tip))return "两组参数相同。拖动力度条，观察白球落点如何变化。";
  if(lab.ball==(lab.eight?8:9))return "这是收尾球，比较合法获胜次数，注意白球跟进袋。";
  if(a.kept+b.kept==0)return "试着换击点，或改选下一颗球。只计切角不超过 45° 的直攻线。";
  if(pair.Preferred!=0){
   var best=pair.Preferred>0?b:a;var other=best==a?b:a;
   if(other.pots-best.pots>=8)return "这组进球略少，但进球后更容易留下下一杆。";
   if(best.pots-other.pots>=12)return "主要差在本杆进球，先保证力量足够、母球不落袋。";
   if(best.radius+10<other.radius)return "落点更集中，80% 半径小了 "+((Math.Round(other.radius)-Math.Round(best.radius))/10).ToString("0.0")+" 厘米。";
   return "这组有更多落点能接到下一颗，点「看下杆」检查走位区。";
  }
  if(a.ideal.kept&&b.ideal.kept&&!a.ideal.won&&!b.ideal.won&&Math.Abs(a.ideal.cut-b.ideal.cut)>8)
   return "按理想走位，"+(a.ideal.cut<b.ideal.cut?"A":"B")+" 的下杆切角更小。两组留攻次数接近。";
  return "两组差异较小，可优先选自己更熟悉的杆法。";
 }
 void LabHelp(){
  bool resume=ticker.Enabled;ticker.Stop();
  try{
   MessageBox.Show(this,
    "两张球台使用同一摆位和瞄准线。上方标注是理想出杆，下方统计用同一组误差分别试打 "+Engine.Trials+" 次。"+
    "\n\n合法进球需符合当前玩法，保留球权或获胜。指定了球和袋口时，还须打进同一球、同一袋。进球可接还要求下杆能无遮挡直攻，切角不超过 45°，或本杆已获胜。这里只检查下杆线路，不代表下一杆一定能进。"+
    "\n\n白圈是理想停位。散点只画合法进球后的白球。80% 半径以这些点的平均位置为圆心，覆盖其中 80% 的点。少于 10 个点时不显示。吃库只算白球首碰之后的完整库边。"+
    "\n\n同路线力度范围固定瞄准和击点，从当前力度逐格增减 1%，直到进球、吃库次数或下杆推荐球和袋口改变，或下杆切角超过 45°。浅绿区域按理想停位后的球形估算，允许圈选球改打其他袋。"+
    "\n\n误差使用练习假设。常规力度标准差约 2 个百分点，控力不稳约 4 个百分点。低杆、加塞不稳会放大相应击点和瞄准偏差。仅力度误差会固定方向与击点。模型未用你的真人出杆校准。"+
    "\n\n↑ ↓ 微调 A，← → 微调 B，空格播放或暂停。Home 回到开头，End 看停球。"+
    (lab.classic?"\n本杆来自旧记录，本页沿用原有碰撞算法。独立重练使用新版物理。":""),
    "走位对比 · 统计说明",MessageBoxButtons.OK,MessageBoxIcon.Information);
  }finally{watch.Restart();if(resume)ticker.Start();}
 }
}
