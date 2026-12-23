using System;
using System.IO;
using System.Collections.Generic;
using System.Windows.Forms;

static class DuelStore {
 internal static string PathName {get{return Path.Combine(Engine.modelDir,"duel-state-v1.bin");}}
 static string HumanPath {get{return Path.Combine(Engine.modelDir,"human-nine-v1.bin");}}
 static string EightPath {get{return Path.Combine(Engine.modelDir,"human-eight-v1.bin");}}
 internal static void Write(NineDuel d){
  Directory.CreateDirectory(Engine.modelDir);
  var path=d.eight?EightPath:d.human?HumanPath:PathName;
  string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  using(var w=new BinaryWriter(File.Create(tmp)))Pack(w,d);
  if(File.Exists(path))File.Replace(tmp,path,path+".bak");else File.Move(tmp,path);
 }
 internal static void Pack(BinaryWriter w,NineDuel d){
   w.Write(d.eight?20261223:d.human?20261222:20261221);
   if(d.eight)w.Write(d.group);
   if(d.human){w.Write(d.rounds);w.Write(d.defensive);}
   w.Write(d.rack);w.Write(d.player);w.Write(d.stroke);w.Write(d.visits);w.Write(d.escapeStreak);
   w.Write(d.hand);w.Write(d.hasOne);w.Write(d.over);w.Write(d.report);w.Write(d.last);
   w.Write(d.seed);w.Write(d.level);w.Write(d.bias);
   for(int p=0;p<2;p++){
    w.Write(d.score[p]);w.Write(d.wins[p]);w.Write(d.fouls[p]);w.Write(d.defences[p]);w.Write(d.rackFouls[p]);
    for(int i=0;i<5;i++)w.Write(d.counts[p,i]);
   }
   w.Write(d.top.Count);foreach(var item in d.top){w.Write(item.Item1);w.Write(item.Item2);}
   w.Write(d.history.Count);foreach(string line in d.history)w.Write(line);
   w.Write(d.table==null?0:d.table.Count);
   if(d.table!=null)foreach(var item in d.table){w.Write(item.Key);w.Write(item.Value.x);w.Write(item.Value.y);}
   if(d.human){w.Write(d.notes.Count);foreach(string note in d.notes)w.Write(note);}
 }
 static NineDuel Read(string path){
  using(var r=new BinaryReader(File.OpenRead(path))){
   bool eight=path==EightPath||path==EightPath+".bak";
   bool human=eight||path==HumanPath||path==HumanPath+".bak";
   return Unpack(r,eight,human);
  }
 }
 internal static NineDuel Unpack(BinaryReader r,bool eight,bool human=true){
   if(r.ReadInt32()!=(eight?20261223:human?20261222:20261221))throw new InvalidDataException();
   int group=eight?r.ReadInt32():-1;
   if(group< -1||group>1)throw new InvalidDataException();
   int rounds=human?r.ReadInt32():40;
   bool defensive=!human||r.ReadBoolean();
   if(rounds!=1&&rounds!=6&&rounds!=40)throw new InvalidDataException();
   var d=new NineDuel{eight=eight,group=group,human=human,rounds=rounds,defensive=defensive,rack=r.ReadInt32(),player=r.ReadInt32(),stroke=r.ReadInt32(),visits=r.ReadInt32(),escapeStreak=r.ReadInt32(),
    hand=r.ReadBoolean(),hasOne=r.ReadBoolean(),over=r.ReadBoolean(),report=r.ReadString(),last=r.ReadString(),
    seed=r.ReadInt32(),level=r.ReadInt32(),bias=r.ReadDouble()};
   if(d.rack<1||d.rack>rounds||d.player<0||d.player>1||d.stroke<0||d.level<3||d.level>5)throw new InvalidDataException();
   for(int p=0;p<2;p++){
    d.score[p]=r.ReadInt32();d.wins[p]=r.ReadInt32();d.fouls[p]=r.ReadInt32();d.defences[p]=r.ReadInt32();d.rackFouls[p]=r.ReadInt32();
    for(int i=0;i<5;i++)d.counts[p,i]=r.ReadInt32();
   }
   int top=r.ReadInt32();if(top<0||top>10)throw new InvalidDataException();
   for(int i=0;i<top;i++)d.top.Add(Tuple.Create(r.ReadDouble(),Path.GetFileName(r.ReadString())));
   int n=r.ReadInt32();
   if(n!=d.rack-(d.over?0:1)||n!=d.wins[0]+d.wins[1])throw new InvalidDataException();
   for(int i=0;i<n;i++)d.history.Add(r.ReadString());
   int count=r.ReadInt32();
   if(count<0||count>(eight?16:10))throw new InvalidDataException();
   if(count>0)d.table=new Dictionary<int,V>();
   for(int i=0;i<count;i++){
    int id=r.ReadInt32();V pos=new V(r.ReadDouble(),r.ReadDouble());
    if(id<0||id>(eight?15:9)||!Engine.OnCloth(pos))throw new InvalidDataException();
    d.table.Add(id,pos);
   }
   if(!d.over&&d.stroke>0&&(d.table==null||!d.table.ContainsKey(eight?8:9)||d.table.ContainsKey(0)==d.hand))throw new InvalidDataException();
   if(human&&r.BaseStream.Position<r.BaseStream.Length){
    int lines=r.ReadInt32();if(lines<0||lines>10000)throw new InvalidDataException();
    for(int i=0;i<lines;i++)d.notes.Add(r.ReadString());
   }
   return d;
 }
 internal static NineDuel Load(bool human=false,bool eight=false){
  var path=eight?EightPath:human?HumanPath:PathName;
  if(!File.Exists(path))return null;
  try{return Read(path);}catch(Exception){return Read(path+".bak");}
 }
}
partial class Desk {
 bool saveError;
 void Checkpoint(){
  try{DuelStore.Write(duel);saveError=false;}
  catch(Exception ex){System.Diagnostics.Trace.WriteLine(ex);saveError=true;}
 }
 void ChooseDuel(){
  NineDuel saved=null;
  try{saved=DuelStore.Load();}catch(Exception){
   if(MessageBox.Show(this,"无法读取对战存档。要开始新比赛吗？","对战存档",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
  }
  if(saved!=null&&!saved.Done){
   var choice=MessageBox.Show(this,"第 "+saved.rack+" 局   "+saved.score[0]+" : "+saved.score[1]+"\n继续上次对战？选择“否”将用新比赛替换存档。","九球 AI 对战",MessageBoxButtons.YesNoCancel);
   if(choice==DialogResult.Cancel)return;
   if(choice==DialogResult.Yes){ResumeDuel(saved);return;}
  }
  BeginDuel();
 }
 void ResumeDuel(NineDuel d){
  ClosePlayer();drag=-1;adjust=Adjust.None;duelError=null;invalidTurns=0;
  duel=d;duelCancel=new System.Threading.CancellationTokenSource();
  if(d.over){StartDuelRack();return;}
  if(HumanTurn){PrepareHuman();return;}
  if(d.stroke==0){StartTurn(MatchBreak());return;}
  var frozen=new Film(d.table,new V(1,0));
  duelTurn=new DuelStroke{film=frozen,action="恢复比赛"};
  shooter=d.player;opening=false;settled=true;waitDuel=0;
  movie=frozen;elapsed=wind;paused=false;watch.Restart();ticker.Start();QueueDuel();
 }
}
