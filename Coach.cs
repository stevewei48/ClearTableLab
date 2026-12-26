using System;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Engine {
 // Compare visible direct shots with the same pocket mouths and ball clearance as the planner.
 internal static List<Tuple<int,int,double>> DirectLooks(Dictionary<int,V> b,int[] targets,double minCos=.38){
  var list=new List<Tuple<int,int,double>>();
  foreach(int id in targets){
   if(!b.ContainsKey(id)||!b.ContainsKey(0))continue;
   var obj=b[id];
   for(int h=0;h<6;h++){
    var e=FindEntry(obj,h);
    if(e==null||!Clear(b,id,obj,e.aim))continue;
    var n=(e.aim-obj).unit();var g=obj-n*D;var u=g-b[0];
    double cos=u.unit().dot(n);
    if(cos<minCos||!OnCloth(g)||!Clear(b,id,b[0],g)||Sweep(b[0],u.unit(),u.len()).distance<u.len()-.01)continue;
    double cost=(1-cos)*3+u.len()/2500+(obj-e.aim).len()/1800;
    list.Add(Tuple.Create(id,h,cost));
   }
  }
  return list.OrderBy(x=>x.Item3).GroupBy(x=>x.Item1).Select(x=>x.First()).ToList();
 }
}

partial class Desk {
 bool showPath=true;
 Film previewFilm;
 CancellationTokenSource pendingCue;
 static Film SimulateCue(Dictionary<int,V> b,V dir,int power,V tip,bool start,bool classic=false){
  double speed=start?Engine.BreakSpeed(power,true):Engine.Launch(power);
  return Engine.FreeRoll(b,dir,speed,tip.y*(start?1:.60/.38),tip.x,start,null,false,!classic);
 }
 void CancelPreview(){
  zone=null;previewFilm=null;
  if(pendingCue!=null){pendingCue.Cancel();pendingCue=null;}
 }
 async void RefreshPreview(){
  CancelPreview();
  if((!showPath&&(!showZone||opening))||!aiming||moveWhite||IsDisposed)return;
  var job=pendingCue=new CancellationTokenSource();var token=job.Token;
  try{
   await Task.Delay(55,token);
   var b=new Dictionary<int,V>(setup);var dir=manualDir;var tip=manualTip;int power=manualPower;bool start=opening;
   var f=await Task.Run(()=>{
    var old=Engine.breakToken;Engine.breakToken=token;
    try{return SimulateCue(b,dir,power,tip,start);}finally{Engine.breakToken=old;}
   },token);
   if(job==pendingCue&&aiming&&ValidDuelFrame(f)){
    previewFilm=f;Invalidate();
    if(showZone&&!start){
     var d=duel;
     var result=await Task.Run(()=>Engine.BestZone(d,b,f,token),token);
     if(job==pendingCue&&aiming){zone=result;Invalidate();}
    }
   }
  }catch(OperationCanceledException){}catch(Exception ex){System.Diagnostics.Trace.WriteLine(ex);}
  finally{if(pendingCue==job)pendingCue=null;job.Dispose();}
 }
 void DrawPreview(){
  if(!showPath||previewFilm==null||moveWhite)return;
  var f=previewFilm;var keys=f.tracks[0];
  var line=keys.Where(k=>k.time>=f.hitTime).Select(k=>P(k.pos)).ToArray();
  if(line.Length<1)return;
  bool scratch=f.sunk.ContainsKey(0);
  var end=line.Last();
  using(var pen=new Pen(C(scratch?"FF9086":"84F8DE"),2)){
   if(line.Length>1)g.DrawLines(pen,line);
   g.DrawEllipse(pen,end.X-9,end.Y-9,18,18);
   if(scratch){g.DrawLine(pen,end.X-5,end.Y-5,end.X+5,end.Y+5);g.DrawLine(pen,end.X-5,end.Y+5,end.X+5,end.Y-5);}
  }
 }
 string lastThought {get{return duel.notes.Count==0?"":duel.notes.Last().Split('|')[0];}}
 void ReviewHuman(){
  var d=duel;var f=duelTurn.film;
  var before=f.tracks.ToDictionary(k=>k.Key,k=>k.Value[0].pos);
  int hit=f.firstHit;bool start=d.stroke==1;
  var prior=d.Targets(before,0);
  if(d.eight&&d.group>=0&&priorGroup<0)prior=before.Keys.Where(i=>i!=0&&i!=8).ToArray();
  var looks=Engine.DirectLooks(before,prior);
  string title,detail;
  if(d.over){
   title=d.eight?d.report.StartsWith("你获胜")?"收尾成功":"本局失利":!d.wasFoul?"收尾成功":"本局失利";
   detail=d.report+"。"+(title=="收尾成功"?"收尾时控制好母球，避免跟进袋。":d.eight?"先清完本组，再单独打黑八，避开母球落袋路线。":"已有两犯时，优先保证合法首碰和碰库。");
  }else if(d.wasFoul){
   title=f.sunk.ContainsKey(0)?"母球落袋":hit==0?"未碰到球":!prior.Contains(hit)?"首碰错误":"碰后未吃库";
   detail=title=="母球落袋"?"这杆把母球送进了袋口。打开预览，尝试减力或降低击点，比较白球停位。":title=="首碰错误"?"先碰了 "+hit+" 号。调整瞄准线或尝试一库解球，先碰合法目标。":title=="未碰到球"?"检查瞄准方向与力度，确保母球能够到达目标。":"没进球时，碰到目标后还需有球碰库，尝试让目标球走向近库。";
  }else{
   var after=Engine.DirectLooks(d.table,d.Targets(d.table,d.player));
   bool own=d.player==0;
   title=own?(after.Count==0?"进球后线路受限":"留下 "+after.Count+" 颗可直攻球"):(after.Count==0?"对手缺少直攻线路":"给对手留下 "+after.Count+" 颗直攻球");
   detail=(start?"开球进了 "+f.sunk.Count+" 颗。":"")+(own?(after.Count==0?"进球后没找到清晰直攻线。下次先选第二颗球，再调力度避开遮挡。":"可以先看 "+after[0].Item1+" 号进"+Engine.names[after[0].Item2]+"，再考虑下一颗。"):(after.Count==0?"对方没有明显直攻线路，这次留位限制了进攻。":"对手可以直攻 "+after[0].Item1+" 号进"+Engine.names[after[0].Item2]+(start?"，可改变开球点再观察散球。":"，拼球时也要考虑失手后能否把白球藏在挡球后。")));
  }
  if(!start&&!d.over&&prior.Contains(hit)&&f.sunk.Keys.Any(i=>prior.Contains(i))){
   // Re-simulate the same line, preserving the original pot and checking the next leave.
   int pot=f.sunk.Keys.First(i=>prior.Contains(i));
   int count=d.wasFoul?0:Engine.DirectLooks(d.table,d.Targets(d.table,0)).Count;
   if(count<=1&&pot!=(d.eight?8:9)){
    foreach(int percent in new[]{manualPower-8,manualPower+8}){
     if(percent<1||percent>100)continue;
     var alt=SimulateCue(before,f.direction,percent,manualTip,false);
     if(alt.firstHit!=hit||!alt.sunk.ContainsKey(pot)||alt.sunk.ContainsKey(0)||alt.sunk.ContainsKey(d.eight?8:9)||!ValidDuelFrame(alt))continue;
     var end=alt.Frame(alt.duration);
     var next=Engine.DirectLooks(end,d.Targets(end,0));
     if(next.Count<=count)continue;
     detail+=" 同角度、同击点试打 "+percent+"% 力度，仍进 "+pot+" 号，下一杆可直攻 "+next[0].Item1+" 号进"+Engine.names[next[0].Item2]+"。";
     break;
    }
   }
  }
  if(!start&&looks.Count>0){
   var played=looks.FirstOrDefault(x=>x.Item1==hit);
   if(looks[0].Item1!=hit&&(played==null||played.Item3>looks[0].Item3+.3))
    detail+=" 按距离和切角比较，出杆前也可考虑直攻 "+looks[0].Item1+" 号进"+Engine.names[looks[0].Item2]+"。";
  }
  d.notes.Add(title+"|第 "+d.rack+" 局 · 第 "+d.stroke+" 杆    "+(start?"开球":hit==0?"未碰球":"首碰 "+hit+" 号")+"    力度 "+duelTurn.power+"%    "+AxisText(manualTip.y,"低杆","高杆")+"    "+AxisText(manualTip.x,"左塞","右塞")+"|"+detail);
 }
 int priorGroup;
 void CoachLog(){
  var d=duel;
  if(d.notes.Count==0){DuelDialog("打完第一杆后，这里会记录选球、走位和留给对手的机会。","思路点评");return;}
  bool resume=ticker.Enabled;ticker.Stop();Quiet();
  using(var dlg=new Form{Text="思路点评 · 直攻机会按球位、切角和遮挡估算",Width=720,Height=510,StartPosition=FormStartPosition.CenterParent})
  using(var box=new RichTextBox{Dock=DockStyle.Fill,ReadOnly=true,BackColor=Color.White,BorderStyle=BorderStyle.None,Font=new Font(Font.FontFamily,12)}){
   dlg.Padding=new Padding(22);dlg.Controls.Add(box);
   foreach(string note in d.notes.AsEnumerable().Reverse()){
    var parts=note.Split('|');if(parts.Length<3)continue;
    box.SelectionColor=C(green);box.AppendText(parts[0]+"\n");
    box.SelectionColor=C(muted);box.AppendText(parts[1]+"\n");
    box.SelectionColor=C(ink);box.AppendText(parts[2]+"\n\n");
   }
   box.Select(0,0);box.ScrollToCaret();
   try{dlg.ShowDialog(this);}finally{watch.Restart();if(resume)ticker.Start();SyncAudio();}
  }
 }
}
