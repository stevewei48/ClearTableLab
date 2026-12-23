using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

// Store the played trajectory, including jump height, rotation and audio cues.
// Replays never run the planner or invoke the match referee.
static class DuelArchive {
 public static string Folder {get{return Path.Combine(Engine.modelDir,"Highlights");}}
 public static string Save(string title,DuelStroke s){
  Directory.CreateDirectory(Folder);
  string name=Path.Combine(Folder,DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fff")+"  "+title+".poolclip");
  string tmp=name+".tmp";
  Film f=s.film;
  using(var stream=File.Create(tmp))
  using(var w=new BinaryWriter(new DeflateStream(stream,CompressionMode.Compress))){
   w.Write(1);w.Write(s.power);w.Write(s.action);w.Write(s.safety);
   w.Write(f.duration);w.Write(f.direction.x);w.Write(f.direction.y);w.Write(f.flightTime);w.Write(f.peak);
   w.Write(f.tracks.Count);
   foreach(var t in f.tracks){
    w.Write(t.Key);w.Write(f.sunk.ContainsKey(t.Key)?f.sunk[t.Key]:-1);
    w.Write(t.Value.Count);
    foreach(var k in t.Value){
     w.Write(k.time);w.Write(k.pos.x);w.Write(k.pos.y);
     w.Write((float)k.rotation.w);w.Write((float)k.rotation.x);w.Write((float)k.rotation.y);w.Write((float)k.rotation.z);
    }
   }
   w.Write(f.sounds==null?0:f.sounds.Count);
   if(f.sounds!=null)foreach(var e in f.sounds){w.Write(e.time);w.Write(e.kind);w.Write(e.speed);}
  }
  File.Move(tmp,name);return name;
 }
 static int Count(BinaryReader r,int max){
  int n=r.ReadInt32();if(n<0||n>max)throw new InvalidDataException();return n;
 }
 public static DuelStroke Read(string name){
  using(var stream=File.OpenRead(name))
  using(var r=new BinaryReader(new DeflateStream(stream,CompressionMode.Decompress))){
   if(r.ReadInt32()!=1)throw new InvalidDataException();
   var s=new DuelStroke{power=Count(r,100),action=r.ReadString(),safety=r.ReadBoolean()};
   double duration=r.ReadDouble();
   if(!(duration>0&&duration<=65))throw new InvalidDataException();
   var f=s.film=new Film(new Dictionary<int,V>(),new V(r.ReadDouble(),r.ReadDouble()));
   f.duration=duration;f.flightTime=r.ReadDouble();f.peak=r.ReadDouble();
   int n=Count(r,16);
   for(int i=0;i<n;i++){
    int id=Count(r,15);double sunk=r.ReadDouble();
    if(sunk>=0)f.sunk[id]=sunk;
    int size=Count(r,100000);if(size==0)throw new InvalidDataException();
    var keys=new List<Film.Key>(size);f.tracks.Add(id,keys);
    for(int j=0;j<size;j++){
     var k=new Film.Key(r.ReadDouble(),new V(r.ReadDouble(),r.ReadDouble()));
     k.rotation=new Rotation{w=r.ReadSingle(),x=r.ReadSingle(),y=r.ReadSingle(),z=r.ReadSingle()};
     keys.Add(k);
    }
   }
   if(!f.tracks.ContainsKey(0))throw new InvalidDataException();
   int events=Count(r,100000);
   for(int i=0;i<events;i++){
    double t=r.ReadDouble();int kind=Count(r,4);double speed=r.ReadDouble();
    if(t>=0&&t<=duration+.01&&speed>0)f.Sound(t,kind,speed);
   }
   return s;
  }
 }
}
partial class Desk {
 DuelStroke clip;
 string clipTitle;
 bool clipFailure;
 void KeepHighlight(){
  highlightLabel=null;clipFailure=false;
  if(duel.wasFoul)return;
  var f=duelTurn.film;
  string category=null;
  if(f.sunk.Count>0){
   if(duel.eight&&duel.over)category="黑八收尾";
   else if(!duel.eight&&f.sunk.ContainsKey(9)&&duel.stroke==1)category="冲进9号";
   else if(f.sunk.Count>=2)category="一杆多进";
   else if(duelTurn.escape||duelTurn.merit>=2.45)category="精彩进球";
   else if(duel.over&&duel.report.Contains("大金"))category="大金收尾";
  }else if(duelTurn.safety&&!duel.over){
   var b=duel.table;int id=b.Keys.Where(x=>x!=0).Min();
   int windows=duel.eight?duel.Targets(b,duel.player).Max(k=>Engine.ContactWindows(b,k)):Engine.ContactWindows(b,id);
   if(windows<=2)category=windows==0?"防守全封":"防守薄边";
  }
  if(category==null)return;
  highlightLabel=category;
  try{
   var path=DuelArchive.Save(category+"  "+duel.Name(shooter)+"  第"+duel.rack+"局 第"+duel.stroke+"杆",duelTurn);
   double merit=duelTurn.merit+(duelTurn.escape?2:0)+(duelTurn.safety?(category=="防守全封"?6:3):f.sunk.Count*2)+(f.sunk.ContainsKey(duel.eight?8:9)?2:0);
   duel.top.Add(Tuple.Create(merit,Path.GetFileName(path)));
   duel.top.Sort((a,b)=>b.Item1.CompareTo(a.Item1));
   if(duel.top.Count>10)duel.top.RemoveAt(10);
  }
  catch(Exception ex){clipFailure=true;System.Diagnostics.Trace.WriteLine(ex);}
 }
 void OpenHighlights(){
  bool resume=ticker.Enabled;ticker.Stop();Quiet();
  try{
   if(!Directory.Exists(DuelArchive.Folder)){MessageBox.Show(this,"暂无精彩回放。对战中的精彩进球和防守会自动保存。");return;}
   var files=Directory.GetFiles(DuelArchive.Folder,"*.poolclip").OrderByDescending(x=>x).ToArray();
   using(var dialog=new Form{Text="精彩回放 · 双击播放",Width=630,Height=530,StartPosition=FormStartPosition.CenterParent})
   using(var list=new ListBox{Dock=DockStyle.Fill,Font=Font})
   using(var filter=new ComboBox{Dock=DockStyle.Top,DropDownStyle=ComboBoxStyle.DropDownList})
   using(var play=new Button{Dock=DockStyle.Bottom,Text="播放选中回放",Height=42}){
    dialog.Controls.Add(list);dialog.Controls.Add(filter);dialog.Controls.Add(play);
    filter.Items.AddRange(new[]{"全部回放","精彩进球","精彩防守"});
    var match=duel;
    if(match==null)try{match=DuelStore.Load();}catch(IOException){}
    if(match!=null&&match.top.Count>0)filter.Items.Add(duel==null?"最近一场 · 十佳球":"本场 · 十佳球");
    filter.SelectedIndexChanged+=(o,e)=>{
     list.Items.Clear();
     if(filter.SelectedIndex==3){
      foreach(var item in match.top)if(File.Exists(Path.Combine(DuelArchive.Folder,item.Item2)))list.Items.Add(Path.GetFileNameWithoutExtension(item.Item2));
     }else foreach(string file in files){
      string title=Path.GetFileNameWithoutExtension(file);
      bool defence=title.Contains("防守全封")||title.Contains("防守薄边");
      if(filter.SelectedIndex==0||defence==(filter.SelectedIndex==2))list.Items.Add(title);
     }
     if(list.Items.Count>0)list.SelectedIndex=0;
    };
    filter.SelectedIndex=filter.Items.Count>3?3:0;
    play.Click+=(o,e)=>{
     if(list.SelectedItem==null)return;
     try{
      using(var viewer=new Desk(false,true)){
       viewer.clipTitle=list.SelectedItem.ToString();
       viewer.clip=DuelArchive.Read(Path.Combine(DuelArchive.Folder,viewer.clipTitle+".poolclip"));
       viewer.audible=audible;viewer.StartFilm(viewer.clip.film);viewer.ShowDialog(dialog);
      }
     }catch(Exception){MessageBox.Show(dialog,"该回放文件无法读取。");}
    };
    list.DoubleClick+=(o,e)=>play.PerformClick();dialog.AcceptButton=play;dialog.ShowDialog(this);
   }
  }catch(IOException){MessageBox.Show(this,"无法访问精彩回放目录。");}
  finally{watch.Restart();if(resume)ticker.Start();SyncAudio();}
 }
 void ClipHeader(){
  T("精彩回放",36,41,23,ink,true);T(clipTitle,175,41,15,muted);
  Word("返回列表",1086,41,120,Close);Divider(30,82,1180);
 }
 void DrawClip(){
  T(clip.safety?"精彩防守":"精彩进球",946,158,21,ink,true);
  T(clip.action,946,220,16,ink,true);
  T("出杆力度  "+clip.power+"%",946,262,15,muted);
  Divider(946,310,241);
  T("慢放与倍速",946,356,16,ink,true);
  double[] speeds={.25,.5,1,2};
  Segments(946,387,241,new[]{"¼×","½×","1×","2×"},Array.IndexOf(speeds,rate),i=>{rate=speeds[i];SyncAudio();});
  Word(audible?"音效 开":"音效 关",946,467,110,()=>{audible=!audible;SyncAudio();});
  Btn("重新播放",946,656,241,()=>StartFilm(movie),true,48);
  Box(53,650,818,5,rule,2.5f);Dot(new System.Drawing.PointF(53+(float)(818*Math.Min(1,elapsed/(movie.duration+wind))),653),7,blue);
  PlayGlyph(464,708,TogglePlayer,!paused&&!Finished);
 }
}
