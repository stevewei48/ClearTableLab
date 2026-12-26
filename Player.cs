using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Diagnostics;

partial class Desk {
 Film movie;
 bool opening,paused,continuous,placing;
 bool hardBreak=true;
 int breakPower=98,playing; double breakSpin,breakSide;
 V cueSpot=new V(550,495);
 double offset,elapsed,rate=1;
 readonly Timer ticker=new Timer{Interval=15};
 readonly Stopwatch watch=new Stopwatch();
 const double wind=.68;
 bool Finished {get{return movie!=null&&elapsed>=movie.duration+wind;}}
 Film[] sequence;
 Route prepared;
 Bitmap tableLayer;
 float layerScale;
 void InstallPlayer(){
  ticker.Tick+=(sender,e)=>{
   double dt=watch.Elapsed.TotalSeconds;watch.Restart();
   if(lab!=null){TickLab(dt);return;}
   if(movie==null||paused)return;
   if(drill&&settled)return;
   if(duel!=null){DuelTick(dt);Invalidate();return;}
   if(!Finished||!challenge)AdvancePlayback(dt*rate);
   if(challenge)ChallengeTick();
   Invalidate();
  };
  Disposed+=(sender,e)=>{
   CancelLab();
   if(reviewing!=null)reviewing.cancel.Cancel();
   if(retained!=null)retained.cancel.Cancel();
   StopDuel();Quiet();CancelFollow();ticker.Dispose();
   if(tableLayer!=null)tableLayer.Dispose();
   foreach(var bitmap in surfaces)if(bitmap!=null)bitmap.Dispose();
  };
 }
 void AdvancePlayback(double dt){
  elapsed+=dt;
  while(Finished){
   if(!opening&&continuous&&sequence!=null&&playing+1<sequence.Length){
    elapsed-=movie.duration+wind;
    movie=sequence[++playing];SyncAudio();
   }else{elapsed=movie.duration+wind;if(!challenge)ticker.Stop();break;}
  }
 }
 void Backdrop(){
  if(tableLayer==null||layerScale!=scale){
   if(tableLayer!=null)tableLayer.Dispose();
   layerScale=scale;
   tableLayer=new Bitmap((int)Math.Ceiling(910*scale),(int)Math.Ceiling(535*scale),System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
   var output=g;
   try{
    using(var canvas=Graphics.FromImage(tableLayer)){
     g=canvas;g.Clear(C(bg));g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
     g.ScaleTransform(scale,scale);g.TranslateTransform(0,-100);
     ShadowTable();Table();
    }
   }finally{g=output;}
  }
  var state=g.Save();
  PointF[] origin={new PointF(0,100)};
  using(var transform=g.Transform)transform.TransformPoints(origin);
  g.ResetTransform();
  g.DrawImageUnscaled(tableLayer,(int)Math.Round(origin[0].X),(int)Math.Round(origin[0].Y));
  g.Restore(state);
 } void ClosePlayer(){
  StopDuel();dryPractice=numberedSingle=false;challenge=false;intermission.Reset();ClearPlayback();
 }
 void ClearPlayback(){
  Quiet();continuingAttack=false;rackRoute=null;rackStart=null;
  if(reviewing!=null){reviewing.cancel.Cancel();reviewing=null;}
  CancelFollow();parts.Clear();followError=null; ticker.Stop();movie=null;prepared=null;sequence=null;opening=paused=continuous=placing=false;elapsed=0;Invalidate();
 }
 void StartFilm(Film f){
  if(duel==null&&opening&&(Numbered||!challenge||BreakFault(f.Frame(f.duration))==null))ReviewBreak(f);
  movie=f;elapsed=0;paused=false;SyncAudio();watch.Restart();ticker.Start();Invalidate();
 }
 void PlayShot(int index){
  playing=index;
  var route=challenge?rackRoute:plans[choice];
  if(!challenge&&tuning){continuous=false;StartFilm(Engine.Replay(Before(),trial));return;}
  // Start in continuous mode only on entry from the analysis screen.
  // Manual next/replay must respect a stop request in the current session.
  if(movie==null)continuous=index+1<route.shots.Count||route.shots[index].ball!=8;
  if(prepared!=route){
   var b=challenge?rackStart:balls;
   sequence=new Film[route.shots.Count];
   Rotation[] pose=null;
   for(int i=0;i<sequence.Length;i++){
    Shot shot=route.shots[i];
    Film film=Engine.Replay(b,shot,pose);
    sequence[i]=film;
    film.Frame(film.duration);pose=film.orientations;
    b=Engine.After(b,shot);
   }
   parts.Add(new Part{first=0,start=challenge?rackStart:balls,route=route});prepared=route;
  }
  StartFilm(sequence[index]);Follow();
 } void BeginBreak(){ClosePlayer();if(Numbered)rackSeed=breakNoise.Next();opening=true;drag=-1;adjust=Adjust.None;}
 void UseBreak(){
  var end=movie.Frame(movie.duration);
  ClosePlayer();balls=end;ResetPlan();
  if(!balls.ContainsKey(0))add=0;
 }
 void PlaceCue(PointF cursor){
  V v=World(cursor);
  cueSpot=new V(Math.Min(635,Math.Max(80,v.x)),Math.Max(85,Math.Min(1185,v.y)));
  Invalidate();
 }
 void DrawPlayer(){
  bool ready=movie==null;
  var rack=ready&&Numbered?CurrentRack():Engine.Rack(cueSpot,hardBreak);
  double t=slow?slowTime:Finished?movie.duration:Math.Max(0,elapsed-wind);
  var show=ready?rack:movie.Frame(t);
  Shot a=opening||duel!=null||clip!=null?null:!challenge&&tuning?trial:CurrentStroke;
  if(clip!=null)ClipHeader();
  else if(duel!=null)DuelHeader();
  else{
  T(ready?"冲球训练":opening?(NinePresetActive?"控冲回放":hardBreak?"暴力冲回放":"常规冲回放"):"击球回放",35,41,23,ink,true);
  T(ready?"":challenge?(paused?"已暂停":outcome!=null?"本局结束":Finished?(opening?(Numbered?"正在规划":"正在定色"):"正在续算"):"自动播放中"):Finished&&WaitingForNext?"正在续算到黑八…":Finished?"播放结束":paused?"已暂停":elapsed<wind?"准备出杆":"播放中",167,42,15,muted);
  if(ready){
   Segments(153,22,183,new[]{"八球","四球","六球","九球"},Array.IndexOf(games,discipline),n=>SetDiscipline(games[n]),38);
   if(Numbered)Word("玩法说明",discipline==9?1018:933,41,115,ShowRules);
  }
  if(ready)Segments(661,22,discipline==9?365:219,discipline==9?new[]{"常规冲","暴力冲","控1走2","稳冲1号","强力切冲"}:new[]{"常规冲","暴力冲"},NineMode,n=>{
   if(n>=2){ApplyBreak(n==2?nineDefault:n==3?nineSafe:nineSpread);return;}
   if(discipline==9&&Math.Abs(offset)>10)ApplyBreak(new BreakSetup{cue=new V(550,495),shift=0,spin=0,power=98});
   if((n==1)!=hardBreak){hardBreak=n==1;breakPower=hardBreak?98:85;}
  },38);
  if(ready&&completed>0){
   T("连清 "+streak+"  ·  最高 "+record+"  ·  炸清 "+wins+"/"+completed,342,42,14,ink);
   Word("清零",573,42,70,ConfirmResetStats);
  }
  if(!ready)Word(audible?"音效 开":"音效 关",968,41,100,()=>{audible=!audible;SyncAudio();});
  if(challenge)Word(numberedSingle?"返回摆球":"结束挑战",1100,41,110,EndChallenge);
  else Word(opening?"退出训练":"返回分析",1100,41,110,ClosePlayer);
  Divider(30,82,1180);
  }
  Backdrop();
  if(ready){
   Line(new V(635,0),new V(635,1270),"A5CEC2",true);
   Line(cueSpot,Engine.Aim(rack,offset,hardBreak),paper,true);
   T("开球区",162,196,14,"ADDFCE",false,true);
  }else{
   using(var pen=new Pen(Color.White))foreach(int id in movie.tracks.Keys){
    if(!show.ContainsKey(id))continue;
    var keys=movie.tracks[id];
    V last=show[id];
    for(int i=movie.cursor[id];i>=0;i--){
     var k=keys[i];if(k.time>t)continue;if(k.time<t-.105)break;
     if((last-k.pos).dot(last-k.pos)<.01)continue;
     pen.Color=Color.FromArgb((int)(150*(1-(t-k.time)/.106)),id==0?Color.White:Color.FromArgb(107,225,190));
     pen.Width=id==0?3:2;g.DrawLine(pen,P(last),P(k.pos));
     last=k.pos;
    }
   }
  }
  bool airborne=!ready&&movie.flightTime>0&&t>0&&t<movie.flightTime;
  if(!ready&&!(opening&&Finished))foreach(var b in show){
   if(airborne&&b.Key==0)continue;
   var p=P(b.Value);Dot(new PointF(p.X+1,p.Y+2),10,"102D2A");
  }
  foreach(var b in show){
   if(airborne&&b.Key==0)continue;
   if(ready||opening&&Finished&&!slow)Ball(b.Key,P(b.Value),(float)Engine.R*K);else RollingBall(b.Key,P(b.Value),movie.orientations[b.Key]);
  }
  if(airborne){
   double phase=t/movie.flightTime;
   float lift=(float)(4*movie.peak*phase*(1-phase)*K);
   RollingBall(0,P(show[0]),movie.orientations[0],lift);
  }
  if(ready)DrawStick(cueSpot,(Engine.Aim(rack,offset,hardBreak)-cueSpot).unit(),.12,breakPower);
  else if(movie.tracks.ContainsKey(0))DrawStick(movie.tracks[0][0].pos,movie.direction,elapsed,clip!=null?clip.power:duel!=null?duelTurn.power:opening?(actualPower==0?breakPower:actualPower):a.power);
  Card(923,112,287,627);
  if(duel!=null){DrawDuel();return;}
  if(clip!=null){DrawClip();return;}
  if(ready){
   T("母球位置",41,658,15,muted);
   Segments(124,640,275,new[]{"上侧","中间","下侧"},cueSpot.x==550?(cueSpot.y==315?0:cueSpot.y==635?1:cueSpot.y==955?2:-1):-1,n=>cueSpot=new V(550,315+320*n));
   T("击球高度",41,709,15,muted);
   Segments(124,692,275,new[]{"中低","中杆","中高"},breakSpin%1==0?(int)breakSpin+1:-1,n=>{breakSpin=n-1;breakSide=LimitAxis(breakSide,breakSpin);});
   T(NinePresetActive?"切冲 1 号 → 下中袋":"瞄准偏移",484,657,15,ink,true);
   T(offset+" mm",802,657,14,muted);
   Segments(486,692,397,new[]{"上 10","上 5","正中","下 5","下 10"},Math.Abs(offset)>10?-1:(int)(offset/5)+2,n=>offset=(n-2)*5);
   T("出杆力度",946,157,20,ink,true);T(breakPower+"%",1156,157,19,blue,true,true);
   T("初速约 "+(Engine.BreakSpeed(breakPower,hardBreak)/1000).ToString("0.0")+" m/s",946,192,14,muted);
   PowerBar(948,230,240,breakPower,20);
   Word("− 5%",939,272,62,()=>breakPower=Math.Max(20,breakPower-5));
   Word("+ 5%",1133,272,62,()=>breakPower=Math.Min(100,breakPower+5));
   Divider(946,310,241);
   T("母球击点",946,355,18,ink,true);
   Word("回中",1130,355,63,()=>{breakSpin=breakSide=0;});
   TipBall(1020,489,72,breakSide,breakSpin);
   T(breakSide==0?"无塞":AxisText(breakSide,"左","右"),1108,469,15,ink);
   T(breakSpin==0?"中杆":AxisText(breakSpin,"低","高"),1108,508,15,ink);
   Segments(946,582,242,new[]{"路线连清","误差挑战"},withErrors?1:0,SwitchMode,35);
   if(discipline==9)Btn("AI 对战",1111,664,77,ChooseDuel,true,47);
   Btn(Numbered?"自动清台":"单局冲球",946,664,discipline==9?76:114,()=>{if(Numbered){numberedSingle=true;StartChallenge();}else StartFilm(RandomBreak(breakNoise));},false,47);
   Btn("连清挑战",discipline==9?1028:1070,664,discipline==9?77:118,StartChallenge,discipline!=9,47);
   T(NineMode==4?"优先打散球堆 · 侧冲 1 号下中袋":NineMode==3?"1 号下中袋 · 降低母球落袋风险":NinePresetActive?"1 号下中袋 · 留 2 号直攻线":withErrors?"随机冲球，逐杆加入出杆误差":"随机冲球，按理想走位连播",1066,637,13,muted,false,true);
   return;
  }
  double total=movie.duration+wind;
  float progress=(float)Math.Min(1,elapsed/total);
  Box(53,650,818,5,"D9DADE",2.5f);
  if(progress>.01)Box(53,650,818*progress,5,blue,2.5f);
  Dot(new PointF(53+818*progress,653),7,blue);
  T(Math.Min(elapsed,total).ToString("0.0")+" / "+total.ToString("0.0")+" 秒",50,708,15,muted);
  if(!challenge)Word("从头播放",298,708,97,()=>StartFilm(movie));
  PlayGlyph(464,708,TogglePlayer,!paused&&(challenge||!Finished));
  double[] speeds={.25,.5,1,2,4};
  Segments(563,691,309,new[]{"¼×","½×","1×","2×","4×"},Array.IndexOf(speeds,rate),n=>{rate=speeds[n];SyncAudio();});
  if(challenge){DrawChallenge(a);return;}
  if(opening&&Finished&&reviewing!=null){DrawGroups(reviewing);return;}
  T(opening?"冲球记录":"第 "+(playing+1)+" 杆",946,151,20,ink,true);
  T(opening?"力度 "+actualPower+"%   ·   偏移 "+actualOffset.ToString("0.0")+" mm":a.Description,946,209,17,ink,true);
  T(opening?TipText(actualTip.x,actualTip.y):a.Stroke+"  ·  "+a.English+"  ·  "+a.power+"%",946,250,15,muted);
  if(!opening&&a.style==Kind.Jump)
   T("模拟起跳角 "+a.entry.setting+"°    ·    最高 "+Math.Round(a.height)+" mm",946,275,13,blue);
  if(!opening&&a.Bank){Dot(P(a.entry.bounce),5,gold);Dot(P(a.entry.bounce),2,ink);}
  Divider(946,290,241);
  T("已入袋",946,333,16,ink,true);
  int count=0;
  foreach(var item in movie.sunk.OrderBy(k=>k.Value))if(item.Value<=t){
   Ball(item.Key,new PointF(963+41*(count%6),380+43*(count/6)),15);count++;
  }
  if(count==0)T("暂无进球",946,380,15,muted);
  if(opening){
   if(!show.ContainsKey(0))T("母球落袋，保留后请重新摆放",946,509,14,orange);
   if(!show.ContainsKey(8))T("黑八落袋，建议重新冲球",946,543,14,orange);
   Word("重新摆球",946,614,242,BeginBreak);
   if(Finished)Btn("保留球形",946,664,242,UseBreak,true,47);
   else Btn("跳至结果",946,664,242,()=>{elapsed=total;ticker.Stop();Quiet();},false,47);
  }else{
   if(!tuning){
    bool next=playing+1<sequence.Length;
    if(CurrentPart.first>0)T(CurrentPart.route.practice?"高风险试走":"停位续算",1141,151,14,CurrentPart.route.practice?orange:green,true,true);
    if(!next&&Finished&&!WaitingForNext&&(a.ball==8||followError!=null)){
     string hint;string iq=PlaybackIQ(a.ball==8,stripe,out hint);
     T(iq,946,438,17,green,true);T(hint,946,471,14,muted);
    }
    if(!next&&followError!=null)T(followError,1066,503,14,orange,false,true);
    else if(WaitingForNext)T("正在计算后续路线…",1066,503,14,muted,false,true);
    if(next||WaitingForNext||(!continuous&&a.ball!=8&&followError==null))
     Word(continuous?"停止连播":"连续播放",946,561,242,()=>SetContinuous(!continuous));
    else if(Finished&&sequence.Length>1)
     Word("从第一杆连播",946,561,242,()=>{continuous=true;PlayShot(0);});
    if(next)Btn("下一杆",946,598,242,()=>PlayShot(playing+1));
    else if(Finished&&a.ball!=8&&!WaitingForNext)
     Btn("按停球位置重算",946,598,242,()=>{UseBreak();Analyze();});
   }
   Btn("返回当前杆",946,664,242,ReturnToStroke,true,47);
  }
 }
 void TogglePlayer(){
  if(duel!=null){PauseDuel();return;}
  if(challenge){
   paused=!paused;SyncAudio();watch.Restart();
   if(outcome!=null){if(paused)intermission.Stop();else intermission.Start();}
   return;
  }
  if(Finished)StartFilm(movie);
  else{paused=!paused;SyncAudio();watch.Restart();}
 } bool PlayerInput(PointF p){
  if(duel!=null)return false;
  if(!challenge&&movie!=null&&p.X>=46&&p.X<=878&&Math.Abs(p.Y-652)<16){
   elapsed=Math.Min(1,Math.Max(0,(p.X-53)/818.0))*(movie.duration+wind);paused=true;Quiet();watch.Restart();ticker.Start();Invalidate();return true;
  }
  if(opening&&movie==null){
   if(p.X>=64&&p.X<=265&&p.Y>=164&&p.Y<=564){placing=true;PlaceCue(p);return true;}

  }
  return false;
 }
}












