using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Drawing;

class Lesson {
 public byte[] data;
 public string id,note;
 public V cue,dir,tip;
 public int power;
 public bool eight,wrong,classic;
 public int[] marks=new int[6];
 public static string Folder {get{return Path.Combine(Engine.modelDir,"Lessons");}}
 public string FileName {get{return Path.Combine(Folder,id+".shot");}}
 public static byte[] Snapshot(NineDuel d){
  using(var ms=new MemoryStream()){
   using(var w=new BinaryWriter(new DeflateStream(ms,CompressionMode.Compress,true)))DuelStore.Pack(w,d);
   return ms.ToArray();
  }
 }
 public NineDuel Restore(){
  if(data==null){
   using(var r=new BinaryReader(File.OpenRead(FileName))){
    Header(r);int size=r.ReadInt32();
    if(size<1||size>16000000)throw new InvalidDataException();
    data=r.ReadBytes(size);
   }
  }
  using(var stream=new DeflateStream(new MemoryStream(data),CompressionMode.Decompress))
  using(var r=new BinaryReader(new MemoryStream(Expand(stream)))){
   var d=DuelStore.Unpack(r,eight);
   if(d.player!=0||d.over||!d.human)throw new InvalidDataException();
   return d;
  }
 }
 static byte[] Expand(Stream input){
  using(var ms=new MemoryStream()){
   byte[] buf=new byte[8192];int n;
   while((n=input.Read(buf,0,buf.Length))>0){if(ms.Length>32000000)throw new InvalidDataException();ms.Write(buf,0,n);}
   return ms.ToArray();
  }
 }
 public Dictionary<int,V> Layout(NineDuel d){
  var b=d.stroke==0?(eight?Engine.Rack(cue,true):Engine.NumberRack(cue,9,new Random(d.seed).Next())):new Dictionary<int,V>(d.table);
  b[0]=cue;return b;
 }
 public void Save(){
  Directory.CreateDirectory(Folder);
  id=DateTime.UtcNow.ToString("yyyyMMddHHmmssfffffff")+"-"+Guid.NewGuid().ToString("N");
  using(var w=new BinaryWriter(File.Create(FileName+".tmp"))){
   w.Write(classic?1:2);w.Write(eight);w.Write(wrong);w.Write(note);w.Write(power);
   foreach(var v in new[]{cue,dir,tip}){w.Write(v.x);w.Write(v.y);}
   foreach(int i in marks)w.Write(i);
   w.Write(data.Length);w.Write(data);
  }
  File.Move(FileName+".tmp",FileName);
 }
 void Header(BinaryReader r){
  int version=r.ReadInt32();
  if(version!=1&&version!=2)throw new InvalidDataException();
  classic=version==1;
  eight=r.ReadBoolean();wrong=r.ReadBoolean();note=r.ReadString();power=r.ReadInt32();
  cue=new V(r.ReadDouble(),r.ReadDouble());dir=new V(r.ReadDouble(),r.ReadDouble());tip=new V(r.ReadDouble(),r.ReadDouble());
  if(!Engine.OnCloth(cue)||power<1||power>100||note.Split('|').Length!=3||!(Math.Abs(dir.len()-1)<.001)||!(tip.len()<3))throw new InvalidDataException();
  for(int i=0;i<6;i++)marks[i]=r.ReadInt32();
 }
 public static List<Lesson> ReadAll(bool eight){
  var list=new List<Lesson>();
  if(!Directory.Exists(Folder))return list;
  foreach(var file in Directory.GetFiles(Folder,"*.shot").OrderByDescending(x=>x)){
   try{
    var l=new Lesson{id=Path.GetFileNameWithoutExtension(file)};
    using(var r=new BinaryReader(File.OpenRead(file)))l.Header(r);
    if(l.eight==eight)list.Add(l);
   }catch(Exception ex){System.Diagnostics.Trace.WriteLine(ex);}
  }
  return list;
 }
}
class LeaveZone {
 public int ball,hole;
 public bool assumed;
 public List<V> points=new List<V>();
}
partial class Engine {
 internal static LeaveZone BestZone(NineDuel d,Dictionary<int,V> start,Film film,CancellationToken token){
  if(film.sunk.ContainsKey(0)||film.sunk.ContainsKey(d.eight?8:9)||!d.Targets(start,0).Contains(film.firstHit))return null;
  var end=film.Frame(film.duration);
  int group=d.group;
  if(d.eight&&group<0)group=NineDuel.Colour(film.firstHit);
  if(d.eight&&film.sunk.Count>0&&d.group<0)group=NineDuel.Colour(film.sunk.OrderBy(k=>k.Value).First().Key);
  if(d.eight&&film.sunk.Count>0&&!film.sunk.Keys.Any(i=>NineDuel.Colour(i)==group))return null;
  var state=new NineDuel{eight=d.eight,group=group};
  // Plan for the intended pot even while the user is still lining up.
  if(end.ContainsKey(film.firstHit)&&film.sunk.Count==0)end.Remove(film.firstHit);
  var ids=state.Targets(end,0);
  if(ids.Length==0)return null;
  double best=double.MaxValue;LeaveZone choice=null;
  foreach(int id in ids){
   if(!end.ContainsKey(id))continue;
   for(int h=0;h<6;h++){
    token.ThrowIfCancellationRequested();
    V obj=end[id];var entry=FindEntry(obj,h);
    if(entry==null||!Clear(end,id,obj,entry.aim))continue;
    V axis=(entry.aim-obj).unit(),cross=new V(-axis.y,axis.x),ghost=obj-axis*D;
    if(!OnCloth(ghost))continue;
    var region=new LeaveZone{ball=id,hole=h,assumed=film.sunk.Count==0};
    double rank=double.MaxValue;
    for(int a=180;a<=740;a+=35)for(int j=-210;j<=210;j+=35){
     if(Math.Abs(j)>a*.42)continue;
     V p=ghost-axis*a+cross*j;
     if(p.x<95||p.x>W-95||p.y<95||p.y>H-95||!Clear(end,id,p,ghost))continue;
     double cost=(p-end[0]).len()*.48+(entry.aim-obj).len()*.45+Math.Abs(j)*1.7+Math.Abs(a-390)*.44;
     rank=Math.Min(rank,cost);region.points.Add(p);
    }
    rank-=Math.Min(100,region.points.Count);
    if(region.points.Count>=9&&rank<best){best=rank;choice=region;}
   }
  }
  return choice;
 }
}
partial class Desk {
 bool showZone=true,lessonError;
 LeaveZone zone;
 void DrawZone(){
  if(!showZone||zone==null||moveWhite)return;
  using(var brush=new SolidBrush(Color.FromArgb(72,255,228,134)))
  using(var shape=new System.Drawing.Drawing2D.GraphicsPath(System.Drawing.Drawing2D.FillMode.Winding)){
   foreach(var v in zone.points){var p=P(v);shape.AddEllipse(p.X-8,p.Y-8,16,16);}
   g.FillPath(brush,shape);
  }
 }
 void SaveLesson(byte[] snapshot){
  var d=duel;var f=duelTurn.film;
  var l=new Lesson{data=snapshot,eight=d.eight,tip=manualTip,dir=manualDir,cue=setup[0],power=duelTurn.power,note=d.notes.Last()};
  bool win=d.over&&!d.wasFoul&&(!d.eight||d.report.StartsWith("你获胜"));
  bool keep=!d.wasFoul&&(d.over?win:d.player==0);
  bool chance=!d.over&&!d.wasFoul&&Engine.DirectLooks(d.table,d.Targets(d.table,d.player)).Count>0;
  bool safe=!d.over&&!keep&&!d.wasFoul&&!chance;
  bool start=d.stroke==1;
  l.marks=new[]{start?(keep?1:0):-1,start||duelTurn.safety?-1:keep?1:0,keep&&!d.over?(chance?1:0):-1,
    d.wasFoul?0:1,!keep&&!d.over&&!d.wasFoul?(safe?1:0):-1,f.sunk.ContainsKey(0)?0:1};
  l.wrong=d.wasFoul||(d.over?!win:keep?!chance:!safe);
  try{l.Save();d.notes[d.notes.Count-1]+="|"+l.id;lessonError=false;}
  catch(Exception ex){lessonError=true;System.Diagnostics.Trace.WriteLine(ex);}
 }
}
