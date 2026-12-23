using System;
using System.IO;
using System.Media;
using System.Collections.Generic;

struct Impact {
 public double time,speed;
 public int kind;
}
static class TableAudio {
 const int Hz=24000;
 static readonly Dictionary<int,float[]> cache=new Dictionary<int,float[]>();
 static float[] Voice(int kind,int level){
  int key=kind*32+level;
  float[] a;
  if(cache.TryGetValue(key,out a))return a;
  int index=kind==3?(level<6?3:level<13?4:5):kind==4?6:kind==1&&level>=12?7:kind==0&&level>=15?8:kind;
  byte[] bytes=Convert.FromBase64String(Recordings.data[index]);
  short[] samples=new short[bytes.Length/2];
  Buffer.BlockCopy(bytes,0,samples,0,bytes.Length);
  double step=.965+.0035*level;
  a=new float[(int)((samples.Length-1)/step)];
  for(int i=0;i<a.Length;i++){
   double at=i*step;int j=(int)at;
   a[i]=(float)((samples[j]+(samples[j+1]-samples[j])*(at-j))/32768);
  }
  cache[key]=a;return a;
 }
 public static MemoryStream Render(List<Impact> events,double from,double rate){
  if(events==null)return null;
  int length=0;
  foreach(var e in events)if(e.time>=from)length=Math.Max(length,(int)((e.time-from)*Hz/rate)+Hz/2);
  if(length==0)return null;
  var mix=new float[length];
  foreach(var e in events){
   if(e.time<from)continue;
   double strength=Math.Min(1,e.speed/(e.kind==3?2400:3600));
   float gain=(float)((e.kind==2?.64:e.kind==0?.82:1)*(.105+.83*Math.Sqrt(strength)));
   var wave=Voice(e.kind,(int)Math.Round(strength*20));
   int start=(int)((e.time-from)*Hz/rate);
   for(int i=0;i<wave.Length;i++)mix[start+i]+=gain*wave[i];
  }
  var stream=new MemoryStream(44+length*2);
  var w=new BinaryWriter(stream);
  w.Write(0x46464952);w.Write(36+length*2);w.Write(0x45564157);w.Write(0x20746d66);
  w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(Hz);w.Write(Hz*2);w.Write((short)2);w.Write((short)16);
  w.Write(0x61746164);w.Write(length*2);
  foreach(float s in mix)w.Write((short)(30000*s/(1+Math.Abs(s))));
  w.Flush();stream.Position=0;return stream;
 }
}
partial class Desk{
 bool audible=true;
 SoundPlayer speaker;
 MemoryStream track;
 void Quiet(){
  if(speaker!=null){speaker.Stop();speaker.Dispose();speaker=null;}
  if(track!=null){track.Dispose();track=null;}
 }
 void SyncAudio(){
  Quiet();
  if(duelFast||!audible||movie==null||paused||Finished||!Visible)return;
  try{
   track=TableAudio.Render(movie.sounds,elapsed-wind,rate);
   if(track==null)return;
   speaker=new SoundPlayer(track);speaker.Load();speaker.Play();
  }catch(Exception ex){System.Diagnostics.Trace.WriteLine(ex);audible=false;Quiet();}
 }
}

