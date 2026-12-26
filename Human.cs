using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Desk {
 bool eightMode=true;
 bool lobby,aiming,moveWhite,guide=true;
 NineDuel previousHuman;
 int style,format=1,aimDrag,manualPower,requiredBall;
 V manualDir,manualTip;
 Dictionary<int,V> setup;
 string aimWarning="";
 bool HumanTurn {get{return duel!=null&&duel.human&&!duel.over&&duel.player==0;}}
 void HumanLobby(){
  ClosePlayer();lobby=true;more=false;LoadMode(eightMode);
 }
 void LoadMode(bool eight){
  eightMode=eight;previousHuman=null;
  try{previousHuman=DuelStore.Load(true,eightMode);}
  catch(Exception){MessageBox.Show(this,"无法读取人机存档，请检查本地文件。");}
  Invalidate();
 }
 void DrawLobby(){
  T("人机对战",35,41,23,ink,true);
  Word("复盘与训练",935,41,129,()=>OpenStudy(true));
  Word("返回首页",1090,41,113,()=>lobby=false);Divider(30,82,1180);
  Segments(402,22,436,new[]{"中式八球","九球"},eightMode?0:1,i=>LoadMode(i==0),42);
  Card(305,135,630,510);
  Ball(eightMode?8:9,new PointF(365,195),23);T("选择你的对手",410,195,25,ink,true);
  Segments(350,249,540,new[]{"强攻 AI","防守 AI"},style,i=>style=i,48);
  T(style==0?"主动拼球，争取一杆清台。":"控制母球落点，封锁你的进攻线路。",351,326,16,muted);
  T("比赛局数",350,391,17,ink,true);
  Segments(486,369,404,new[]{"单局","6 局","40 局"},format,i=>format=i,44);
  T(eightMode?"你先开球，按胜局决胜。开球不定色，清完本组再打黑八。":"你先开球，之后轮流开球。按总分决胜，每杆自动保存。",350,464,15,muted);
  Btn("开始比赛",350,518,540,StartHuman,true,49);
  if(previousHuman!=null&&!previousHuman.Done){
   var d=previousHuman;
   Word("继续上场  ·  "+d.Name(1)+"   第 "+d.rack+" / "+d.rounds+" 局    "+d.score[0]+" : "+d.score[1],350,604,540,()=>{lobby=false;ResumeDuel(d);});
  }else T("球台上拖动瞄准，按空格出杆",620,604,14,muted,false,true);
 }
 void StartHuman(){
  if(previousHuman!=null&&!previousHuman.Done&&MessageBox.Show(this,"新比赛会替换上次未完成的人机对战，继续吗？","开始比赛",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
  ClosePlayer();duelError=null;invalidTurns=0;clipFailure=false;
  duel=new NineDuel{eight=eightMode,human=true,defensive=style==1,rounds=new[]{1,6,40}[format],level=Engine.AimLevel,bias=ReadBias()};
  duelCancel=new System.Threading.CancellationTokenSource();StartDuelRack();
 }
 void PrepareHuman(){
  ticker.Stop();Quiet();slow=paused=false;aiming=true;aimDrag=0;aimWarning="";
  priorGroup=duel.group;opening=duel.stroke==0;moveWhite=duel.hand;
  setup=opening?duel.eight?Engine.Rack(new V(580,610),true):Engine.NumberRack(nineDefault.cue,9,new Random(duel.seed).Next()):new Dictionary<int,V>(duel.table);
  requiredBall=duel.Targets(setup,0)[0];
  if(opening&&duel.eight){manualDir=(setup[1]-setup[0]).unit();manualPower=92;manualTip=new V(0,.25);}
  else if(opening){
   manualDir=(Engine.Aim(setup,nineDefault.shift,true)-setup[0]).unit();
   manualPower=nineDefault.power;manualTip=new V(nineDefault.side,nineDefault.spin);
  }else{
   if(moveWhite)setup[0]=Engine.DuelSpot(setup);
   manualDir=(setup[requiredBall]-setup[0]).unit();manualPower=42;manualTip=new V();
  }
  movie=new Film(setup,manualDir);elapsed=wind;settled=true;RefreshPreview();Invalidate();
 }
 void SkipStroke(){
  if(slow){slow=false;if(duel.Done)ticker.Stop();return;}
  paused=false;Quiet();watch.Restart();
  if(!settled)elapsed=wind+movie.duration;
  bool restore=autoSlow;autoSlow=false;
  try{DuelTick(.01);}finally{autoSlow=restore;}
 }
 void Strike(){
  if(!aiming||!HumanTurn)return;
  if(aimDrag!=0)return;
  if(moveWhite){aimWarning="请先在台面点选母球位置";Invalidate();return;}
  var f=previewFilm??SimulateCue(setup,manualDir,manualPower,manualTip,opening);
  CancelPreview();
  if(!ValidDuelFrame(f)){aimWarning="模拟异常，请调整击点后重试";Invalidate();return;}
  aiming=false;aimDrag=0;Capture=false;
  bool safety=!opening&&f.sunk.Count==0&&LegalAim(f.firstHit)&&f.railAfterHit&&duel.Targets(f.Frame(f.duration),1).All(i=>Engine.ContactWindows(f.Frame(f.duration),i)<=2);
  StartTurn(new DuelStroke{film=f,power=manualPower,action=opening?"你的开球":"你的击球",reason=TargetText(),safety=safety,merit=f.cueRails>=1?3:0});
 }
 void RotateAim(double degrees){
  double a=degrees*Math.PI/180;
  manualDir=manualDir*Math.Cos(a)+new V(-manualDir.y,manualDir.x)*Math.Sin(a);RefreshPreview();Invalidate();
 }
 void AimKey(Keys k){
  if(k==Keys.Space||k==Keys.Enter)Strike();
  if(k==Keys.Left||k==Keys.Right)RotateAim(k==Keys.Left?-.05:.05);
  if(k==Keys.Up||k==Keys.Down)manualPower=Math.Max(1,Math.Min(100,manualPower+(k==Keys.Up?1:-1)));
  if(k==Keys.Up||k==Keys.Down)RefreshPreview();Invalidate();
 }
 void AimDown(PointF p){
  if(InBall(p,1011,411,61))aimDrag=1;
  else if(p.X>=935&&p.X<=1197&&Math.Abs(p.Y-548)<24)aimDrag=2;
  else if(new RectangleF(30,130,868,470).Contains(p))aimDrag=moveWhite?3:4;
  else return;
  Capture=true;MoveAim(p);
 }
 void MoveAim(PointF p){
  aimWarning="";
  V pos=World(p);
  if(aimDrag==1){
   V t=new V(p.X-1011,411-p.Y);
   manualTip=t.len()<2?new V():t*(TipLimit/Math.Max(46,t.len()));
  }else if(aimDrag==2)manualPower=SliderValue(p.X,950,232,1);
  else if(aimDrag==3){
   moveWhite=true;
   if(!Engine.Inside(pos)||!Engine.OnCloth(pos)||(opening&&pos.x>635)||setup.Any(x=>x.Key!=0&&(pos-x.Value).len()<2*Engine.R+.1))
    aimWarning=opening?"请放在开球线左侧":"母球不能重叠或放在袋口外";
   else{
    setup[0]=pos;manualDir=(setup[requiredBall]-pos).unit();moveWhite=false;
   }
  }else if((pos-setup[0]).len()>8)manualDir=(pos-setup[0]).unit();
  RefreshPreview();Invalidate();
 }
 bool LegalAim(int id){return id!=0&&duel.Targets(setup,0).Contains(id);}
 string TargetText(){return !duel.eight||requiredBall==8?"先碰 "+requiredBall+" 号":opening?"开球":duel.group<0?"自由选色":"打"+duel.GroupName(0);}
 double GuideDistance(int source,V u,double limit,out int hit){
  V c=setup[source];
  double dist=Engine.Sweep(c,u,limit).distance;
  hit=0;
  foreach(var b in setup){
   if(b.Key==0||b.Key==source)continue;
   V v=b.Value-c;double along=v.dot(u),disc=4*Engine.R*Engine.R-v.dot(v)+along*along;
   if(along<=0||disc<0)continue;
   double at=Math.Max(0,along-Math.Sqrt(disc));
   if(at<dist){dist=at;hit=b.Key;}
  }
  return dist;
 }
 int GuideLine(){
  V c=setup[0],u=manualDir;
  int hit;double dist=GuideDistance(0,u,3200,out hit);
  V end=c+u*dist;
  Line(c,end,hit==0||LegalAim(hit)?paper:"FF9789",true);
  if(hit!=0){
   var p=P(end);float r=(float)Engine.R*K;
   using(var pen=new Pen(C(paper),1.5f))g.DrawEllipse(pen,p.X-r,p.Y-r,2*r,2*r);
   V b=setup[hit],n=(b-end).unit();
   int blocker;Line(b,b+n*GuideDistance(hit,n,1100,out blocker),gold);
  }
  return hit;
 }
 void DrawAim(){
  DuelHeader();Backdrop();
  if(opening)Line(new V(635,0),new V(635,1270),"A5CEC2",true);
  int hit=guide&&!moveWhite?GuideLine():0;
  DrawZone();DrawPreview();
  foreach(var x in setup)if(x.Key!=0||!moveWhite)Ball(x.Key,P(x.Value),(float)Engine.R*K);
  if(!moveWhite)DrawStick(setup[0],manualDir,.12,manualPower);
  Card(923,112,287,627);
  T("你",988,156,17,blue,true,true);T(duel.Name(1),1146,156,17,green,true,true);
  T(duel.score[0].ToString(),988,203,36,blue,true,true);T(":",1066,203,22,muted,true,true);
  T(duel.score[1].ToString(),1146,203,36,green,true,true);
  T("本局犯规",1066,249,14,muted,false,true);
  for(int i=0;i<2;i++)T(duel.rackFouls[i].ToString(),988+158*i,249,15,duel.rackFouls[i]==2?"C33228":ink,true,true);
  Divider(946,278,241);
  Ball(requiredBall,new PointF(967,315),15);
  T(TargetText(),994,315,18,ink,true);
  Word(guide?"辅助线 开":"辅助线 关",1086,315,105,()=>guide=!guide);
  TipBall(1011,411,53,manualTip.x,manualTip.y);
  T(AxisText(manualTip.y,"低杆","高杆"),1090,388,14,ink);
  T(AxisText(manualTip.x,"左塞","右塞"),1090,415,14,ink);
  Word("复位击点",1076,451,91,()=>{manualTip=new V();RefreshPreview();});
  T("力度",949,505,17,ink,true);T(manualPower+"%",1155,505,17,blue,true,true);
  PowerBar(950,548,232,manualPower,1);
  Btn("微调 ↶",948,591,111,()=>RotateAim(-.05));Btn("微调 ↷",1073,591,111,()=>RotateAim(.05));
  if(moveWhite)T("请点选母球位置",1066,687,17,blue,true,true);
  else Btn(opening?"开球":"出杆",946,661,241,Strike,true,51);
  T(moveWhite?(opening?"选择开球位置":"自由球 · 点选母球位置"):opening?"轮到你开球":"轮到你了",38,657,22,ink,true);
  if(!opening&&!moveWhite)Word("走位对比",221,659,125,ManualLab);
  if(opening||duel.hand)Word(moveWhite?"重新选点":"摆放母球",377,659,106,()=>{moveWhite=true;aimWarning="";CancelPreview();});
  if(opening)Word(duel.eight?"恢复开球":"恢复控 1 走 2",490,659,120,PrepareHuman);
  Word(showPath?"母球预览 开":"母球预览 关",610,659,128,()=>{showPath=!showPath;RefreshPreview();});
  if(!opening)Word(showZone?"走位区 开":"走位区 关",488,659,120,()=>{showZone=!showZone;RefreshPreview();});
  if(!drill&&duel.history.Count>0)Word("逐局战报",742,659,138,DuelLog);
  if(zone!=null&&showZone)T((zone.assumed?"若本杆打进，走 ":"建议走 ")+zone.ball+" 号 · "+Engine.names[zone.hole],644,742,14,green);
  if(!drill&&duel.notes.Count>0)Word("上杆 · "+lastThought,540,706,348,CoachLog,green);
  T("拖动球台瞄准    ← → 微调    ↑ ↓ 力度    空格出杆",38,705,16,muted);
  bool wrong=hit!=0&&!LegalAim(hit);
  T(aimWarning!=""?aimWarning:showPath&&previewFilm!=null&&previewFilm.sunk.ContainsKey(0)?"预计母球落袋，建议调整杆法或力度":wrong?"预计先碰 "+hit+" 号，有犯规风险":opening?duel.last:duel.report,38,740,15,wrong||aimWarning!=""||showPath&&previewFilm!=null&&previewFilm.sunk.ContainsKey(0)?orange:green);
 }
}
