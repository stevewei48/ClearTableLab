using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

partial class Desk {
 sealed class Scores {
  internal int games,wins,streak,best;
  internal string result,iq;
  internal static Scores Read(string path){
   string[] s=File.ReadAllLines(path);
   if(s.Length!=7||s[0]!="ClearTable-1")throw new InvalidDataException();
   var v=new Scores{games=int.Parse(s[1]),wins=int.Parse(s[2]),streak=int.Parse(s[3]),best=int.Parse(s[4]),result=s[5]==""?null:s[5],iq=s[6]==""?null:s[6]};
   if(v.games<v.wins||v.wins<v.best||v.best<v.streak||v.streak<0)throw new InvalidDataException();
   return v;
  }
  internal void Write(string path,bool recovered){
   string temp=path+".tmp";
   File.WriteAllLines(temp,new[]{"ClearTable-1",games.ToString(),wins.ToString(),streak.ToString(),best.ToString(),result??"",iq??""},System.Text.Encoding.UTF8);
   if(File.Exists(path))File.Replace(temp,path,recovered?null:path+".bak");
   else File.Move(temp,path);
  }
 }
 bool useScores;
 string scoreWarning;
 void StartScores(){
  useScores=true;
  SyncScores(null,false,null,null);
 }
 void SyncScores(bool? won,bool reset,string reason,string iq){
  if(!useScores)return;
  string path=Path.Combine(Engine.modelDir,(Numbered?"pool-"+discipline+"-":"")+(withErrors?"streak-errors.txt":"streak-route.txt"));
  try{
   using(var mutex=new Mutex(false,"Local\\ClearTableLab.Scores.v1")){
    try{if(!mutex.WaitOne(1500))throw new IOException();}catch(AbandonedMutexException){}
    try{
     Directory.CreateDirectory(Engine.modelDir);
     bool recovered=false;
     Scores s;
     if(reset)s=new Scores();
     else if(!File.Exists(path)&&!File.Exists(path+".bak"))s=new Scores();
     else{
      try{s=Scores.Read(path);}
      catch(Exception){s=Scores.Read(path+".bak");recovered=true;}
     }
     if(won.HasValue){
      s.games++;
      if(won.Value){s.wins++;s.best=Math.Max(s.best,++s.streak);}else s.streak=0;
      s.result=reason;s.iq=iq;
     }
     if(won.HasValue||reset||recovered)s.Write(path,recovered);
     completed=s.games;wins=s.wins;streak=s.streak;record=s.best;previousResult=s.result;lastIQ=s.iq;
     scoreWarning=recovered?"已从备份恢复成绩":null;
    }finally{mutex.ReleaseMutex();}
   }
  }catch(Exception ex){
   System.Diagnostics.Trace.WriteLine(ex);
   scoreWarning="成绩存档异常，请检查存档目录";
  }
 }
 void ConfirmResetStats(){
  if(MessageBox.Show(this,"清零当前模式的连清纪录和累计成绩？另一模式不受影响。","清零成绩",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.OK)ResetStats();
 }
}
