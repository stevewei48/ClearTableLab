using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Desk {
 bool study,drill,canCompare;
 List<Lesson> library,selected;
 HashSet<string> matchIds=new HashSet<string>();
 Lesson current,rewind;
 int page,position,overlay;
 string studyError="",aiResult="",drillNote="",myLeave="",aiLeave="";
 DuelStroke mine,example;
 CancellationTokenSource analysisJob;
 void OpenStudy(bool archive){
  bool play=ticker.Enabled;ticker.Stop();Quiet();
  try{
   using(var panel=new Desk(false,true)){
    panel.study=true;panel.audible=audible;panel.eightMode=archive?eightMode:duel.eight;
    panel.Text="清台研习室 · 复盘与训练";
    panel.library=Lesson.ReadAll(panel.eightMode);
    if(!archive)foreach(string s in duel.notes){
     string[] fields=s.Split('|');if(fields.Length>3)panel.matchIds.Add(fields[3]);
    }
    panel.Shown+=(s,e)=>panel.SelectPage(archive?3:0);
    panel.ShowDialog(this);
    if(panel.rewind!=null){
     RestoreTurn(panel.rewind);play=false;
    }
   }
  }catch(Exception ex){MessageBox.Show(this,"读取复盘记录失败。"+ex.Message);}
  finally{watch.Restart();if(play)ticker.Start();SyncAudio();Invalidate();}
 }
 void RestoreTurn(Lesson l){
  var state=l.Restore();
  if(!drill)DuelStore.Write(state);
  ResumeDuel(state);
  setup=l.Layout(state);moveWhite=false;
  manualDir=l.dir;manualTip=l.tip;manualPower=l.power;
  RefreshPreview();Invalidate();
 }
 void SelectPage(int index){
  page=index;
  selected=library.Where(x=>page==0?matchIds.Contains(x.id):page!=2||x.wrong).ToList();
  ChooseLesson(0);
 }
 void StopAnalysis(){
  if(analysisJob!=null){analysisJob.Cancel();analysisJob=null;}
 }
 static string NextCut(Lesson item,DuelStroke t){
  var d=item.Restore();d.table=item.Layout(d);d.hand=false;
  d.Resolve(t);
  if(d.over||d.wasFoul||d.player!=0)return "";
  var b=d.table;
  var look=Engine.DirectLooks(b,d.Targets(b,0)).FirstOrDefault();
  if(look==null)return "下杆缺少直攻线路";
  V obj=b[look.Item1],n=(Engine.FindEntry(obj,look.Item2).aim-obj).unit();
  var aim=(obj-n*(Engine.R*2)-b[0]).unit();
  var cut=Math.Acos(Math.Max(-1,Math.Min(1,n.dot(aim))))*180/Math.PI;
  return "下杆 "+look.Item1+" 号 · 切角约 "+Math.Round(cut)+"°";
 }
 static DuelStroke SameTable(Lesson l,CancellationToken token,out string result){
  var d=l.Restore();var b=l.Layout(d);d.table=b;d.hand=false;
  var old=Engine.breakToken;int level=Engine.AimLevel;
  try{
   Engine.breakToken=token;Engine.AimLevel=d.level;token.ThrowIfCancellationRequested();
   DuelStroke turn;
   if(d.stroke==0){
    int p=d.eight?96:nineDefault.power;
    double spin=d.eight?.4:nineDefault.spin;
    turn=new DuelStroke{action=d.eight?"正面冲球":"控 1 走 2",cueText="高杆",power=p,film=Engine.Break(b[0],d.eight?0:nineDefault.shift,p,spin,0,true,b)};
   }else turn=d.eight?Engine.EightPlay(d):Engine.DuelPlay(b,d.defensive,false,d.seed,0,new MatchPlan(d,d.bias));
   if(!ValidDuelFrame(turn.film))throw new InvalidOperationException();
   d.Resolve(turn);
   result=d.over?d.report.Replace("你","AI"):d.wasFoul?"犯规":d.player==0?"进球 · 继续进攻":"换手";
   if(!d.wasFoul&&!d.over){
    int n=Engine.DirectLooks(d.table,d.Targets(d.table,d.player)).Count;
    result+=" · "+(d.player==0?"留":"对手有")+n+" 颗直攻球";
   }
   return turn;
  }finally{Engine.breakToken=old;Engine.AimLevel=level;}
 }
 async void ChooseLesson(int index){
  StopAnalysis();mine=example=null;current=null;position=index;studyError="";aiResult="";myLeave=aiLeave="";
  if(page==3||selected.Count==0){Invalidate();return;}
  var item=current=selected[index];
  var job=analysisJob=new CancellationTokenSource();var token=job.Token;
  try{
   var d=item.Restore();canCompare=d.stroke>0;
   setup=item.Layout(d);
   mine=new DuelStroke{action="你的原杆",power=item.power,film=SimulateCue(setup,item.dir,item.power,item.tip,d.stroke==0,item.classic)};
   Invalidate();
   myLeave=NextCut(item,mine);
   string report="";
   var turn=await Task.Run(()=>SameTable(item,token,out report),token);
   if(analysisJob==job){example=turn;aiResult=report;aiLeave=NextCut(item,turn);Invalidate();}
  }catch(OperationCanceledException){}catch(Exception ex){
   if(job==analysisJob){studyError="无法生成对比，请切换其他杆";Invalidate();}
   System.Diagnostics.Trace.WriteLine(ex);
  }finally{if(job==analysisJob)analysisJob=null;job.Dispose();}
 }
 void PlayExample(DuelStroke turn){
  if(turn==null)return;
  using(var view=new Desk(false,true)){
   view.audible=audible;view.clip=turn;view.clipTitle=turn==mine?"你的原杆":"AI 示范";
   view.StartFilm(turn.film);view.ShowDialog(this);
  }
 }
 void PracticeLesson(){
  using(var view=new Desk(false,true)){
   view.drill=true;view.current=current;view.audible=audible;view.Text="独立重练";
   view.RestoreTurn(current);view.ShowDialog(this);
  }
 }
 void RequestUndo(){
  if(current==null||!matchIds.Contains(current.id))return;
  if(MessageBox.Show(this,"回到所选杆出手前？本场之后的进度和比分会撤回，历史训练记录仍保留。","悔棋重打",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes){
   rewind=current;Close();
  }
 }
 void DrillHeader(){
  T("独立重练",35,41,23,ink,true);T("不改变比赛存档和个人统计",200,42,15,muted);
  Word("恢复原杆",904,41,112,()=>RestoreTurn(current));Word(fromLab?"返回对比":"返回复盘",1090,41,113,Close);Divider(30,82,1180);
 }
 void FinishDrill(){
  ticker.Stop();drillNote=duel.notes.Last();Invalidate();
 }
 void DrawDrill(){
  T(settled?"本次结果":"试打中",1066,166,22,ink,true,true);
  if(settled){
   var fields=drillNote.Split('|');
   T(fields[0],1066,227,17,green,true,true);
   Wrap(fields[2],950,270,232,245);
   Btn("再练一杆",948,558,236,()=>RestoreTurn(current),true,45);
   Btn(fromLab?"返回对比":"返回复盘",948,625,236,Close,false,45);
  }else Btn("跳过动画",948,625,236,SkipStroke,true,45);
  T("原杆 · "+current.note.Split('|')[0],38,665,19,muted,true);
  if(settled)T("本次 · "+drillNote.Split('|')[0],38,718,19,green,true);
 }
 void Wrap(string s,int x,int y,int w,int h){
  using(var font=new Font("Microsoft YaHei UI",15,GraphicsUnit.Pixel))
  using(var brush=new SolidBrush(C(ink)))g.DrawString(s,font,brush,new RectangleF(x,y,w,h));
 }
 void TraceTurn(DuelStroke turn,string color){
  if(turn==null)return;
  var f=turn.film;var path=f.tracks[0];
  using(var pen=new Pen(C(color),2.1f)){
   if(path.Count>1)g.DrawLines(pen,path.Select(k=>P(k.pos)).ToArray());
   var end=P(path.Last().pos);g.DrawEllipse(pen,end.X-9,end.Y-9,18,18);
   if(f.firstHit!=0&&f.tracks.ContainsKey(f.firstHit)){
    var obj=f.tracks[f.firstHit];pen.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash;
    if(obj.Count>1)g.DrawLines(pen,obj.Select(k=>P(k.pos)).ToArray());
   }
  }
 }
 void DrawStudy(){
  T(eightMode?"中八复盘":"九球复盘",35,41,23,ink,true);
  Segments(285,20,654,new[]{"本场逐杆","全部记录","错题训练","能力雷达"},page,SelectPage,42);
  Word("返回",1090,41,113,Close);Divider(30,82,1180);
  if(page==3){Radar();return;}
  if(current==null){
   T(page==2?"还没有错题":page==0?"本场暂无可复盘的出杆":"暂无逐杆记录",620,342,24,ink,true,true);
   T("完成新版人机比赛中的第一杆后，球形和走位会自动保存。",620,399,16,muted,false,true);return;
  }
  var parts=current.note.Split('|');
  Backdrop();
  if(mine!=null){
   if(overlay!=2)TraceTurn(mine,"85FFE1");if(overlay!=1)TraceTurn(example,"FFD17A");
   foreach(var b in setup)Ball(b.Key,P(b.Value),(float)Engine.R*K);
  }
  Card(923,112,287,627);
  T("你的选择",949,155,19,green,true);
  T(parts[0],949,196,16,ink,true);
  Wrap(parts[2],949,219,238,130);
  T(myLeave,949,361,14,green,true);
  Divider(948,384,235);
  T("AI 同球形试打",949,418,19,orange,true);
  if(example==null)T(studyError==""?"正在计算…":studyError,949,471,14,muted);
  else{
   T(example.action,949,458,16,ink,true);
   T((example.cueText??"")+"   力度 "+example.power+"%",949,491,15,muted);
   Wrap(aiResult,949,510,232,40);
   T(aiLeave,949,557,14,orange,true);
  }
  Btn("回放原杆",945,580,112,()=>PlayExample(mine));
  if(example!=null)Btn("AI 示范",1070,580,115,()=>PlayExample(example));
  if(mine!=null){
   Btn("独立重练",945,637,240,PracticeLesson,true,43);
   if(matchIds.Contains(current.id))Word("悔棋到这一杆",945,707,240,RequestUndo);
  }
  T(parts[1],38,640,16,ink,true);
  T("青色为原杆，金色为 AI。实线表示母球，虚线表示首碰球。",38,680,14,muted);
  if(mine!=null&&canCompare)Word("走位对比",740,676,142,HistoryLab);
  Segments(38,711,310,new[]{"对比","仅原杆","仅 AI"},overlay,i=>overlay=i,38);
  if(position+1<selected.Count)Btn("上一杆",496,711,104,()=>ChooseLesson(position+1));
  T((selected.Count-position)+" / "+selected.Count,685,730,16,ink,true,true);
  if(position>0)Btn("下一杆",765,711,104,()=>ChooseLesson(position-1));
 }
 void Radar(){
  Card(38,117,600,605);Card(663,117,540,605);
  T("个人表现",71,164,22,ink,true);T("历史出杆 "+library.Count+" 次",441,164,15,muted);
  string[] label={"开球上手","进攻得手","下杆衔接","合法出杆","限制对手","避免白落"};
  string[] desc={"开球后继续进攻或获胜","非开球杆中得手的占比，排除严密防守","继续击球时至少有一颗直攻球","未被裁判判罚犯规","合法换手后对手没有明显直攻球","母球留在球台上"};
  Func<int,double,PointF> at=(i,r)=>new PointF(338+(float)(r*Math.Sin(i*Math.PI/3)),421-(float)(r*Math.Cos(i*Math.PI/3)));
  var poly=new PointF[6];
  using(var pen=new Pen(C(rule),1.6f)){
   for(int k=1;k<=4;k++)g.DrawPolygon(pen,Enumerable.Range(0,6).Select(i=>at(i,42*k)).ToArray());
   for(int i=0;i<6;i++)g.DrawLine(pen,at(i,0),at(i,168));
  }
  T("统计口径",695,164,21,ink,true);
  for(int i=0;i<6;i++){
   var m=library.Select(l=>l.marks[i]).Where(n=>n>=0).ToList();
   double rate=m.Count==0?0:m.Average();var p=at(i,220);
   poly[i]=at(i,rate*168);
   T(label[i],p.X,p.Y,16,ink,true,true);
   T(m.Count==0?"暂无数据":rate.ToString("P0"),p.X,p.Y+23,15,blue,true,true);
   T(label[i],695,224+i*70,16,ink,true);
   T(m.Sum()+" / "+m.Count,1112,224+i*70,15,blue,true,true);
   T(desc[i],695,249+i*70,14,muted);
  }
  using(var fill=new SolidBrush(Color.FromArgb(42,C(blue))))g.FillPolygon(fill,poly);
  using(var outline=new Pen(C(blue),2))g.DrawPolygon(outline,poly);
  foreach(var p in poly)Dot(p,4,blue);
  T("按当前玩法汇总，含已悔棋出杆，不含独立重练。",695,657,14,muted);
  Word("进入错题训练  ·  "+library.Count(l=>l.wrong)+" 杆",694,690,270,()=>SelectPage(2));
 }
}
