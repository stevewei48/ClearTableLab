using System;
using System.Linq;
using System.Collections.Generic;

partial class Engine {
 // Only override a steep finish when a shorter, nearly straight corner is open.
 static Shot StraightEight(Dictionary<int,V> b,Shot current){
  if(current==null||current.ball!=8||current.Special||current.Bank||current.angle<32||current.hole%3==1)return current;
  V obj=b[8];
  int h=current.hole<3?current.hole+3:current.hole-3;
  var e=FindEntry(obj,h);
  if(e==null||e.margin<1||(e.aim-obj).len()>=(current.aim-obj).len())return current;
  V n=(e.aim-obj).unit(),g=obj-n*D,u=(g-b[0]).unit();
  double dist=(g-b[0]).len();
  if(dist<1||u.dot(n)<Math.Cos(15*Math.PI/180)||!OnCloth(g)||!Clear(b,8,b[0],g)||
     !Clear(b,8,obj,e.aim)||Sweep(b[0],u,dist).distance<dist-.001)return current;
  Shot pick=current;double best=double.MaxValue;
  foreach(int power in new[]{30,36,42,46,50,55,61,68,76}){
   foreach(double spin in new[]{0,-.65,.65,-1.2}){
    var s=TryShot(b,8,h,spin,0,power,e);
    if(s==null||s.moved.Count!=0||s.rails>1||!MovingClear(b,s))continue;
    double arrival=PocketSpeed(obj,e,s.impact*u.dot(n)*Transfer);
    if(arrival<350)continue;
    double cost=Math.Abs(arrival-760)/1200+.23*Math.Abs(spin)+.5*s.rails+.0003*(s.path.Last()-g).len();
    if(cost<best){best=cost;pick=s;}
   }
  }
  return pick;
 }
 static void CheckLastPocket(Dictionary<int,V> start,Route line){
  int last=line.shots.Count-1;
  if(last<0||line.shots[last].ball!=8||line.shots[last].angle<32)return;
  var table=start;
  for(int i=0;i<last;i++)table=After(table,line.shots[i]);
  var s=StraightEight(table,line.shots[last]);
  if(s==line.shots[last])return;
  line.shots=new List<Shot>(line.shots);line.shots[last]=s;
  line.balls=After(table,s);
  // Re-evaluate the requested pocket, without silently retargeting the eight.
  line.adjust=false;
  Evaluate(start,line,true);
  line.practice=line.stable<line.shots.Count;
 }
 internal static string IQ(Dictionary<int,V> table,IEnumerable<Shot> shots,bool won,bool group,out string hint,bool ordered=false){
  int left=ordered?table.Count-1:1+table.Keys.Count(i=>i!=0&&i!=8&&(i>8)==group);
  int played=0;double cut=0,position=0,risk=0;
  foreach(var s in shots){
   played++;
   if(s.live!=null){risk+=1;table=s.live.Frame(s.live.duration);continue;}
   cut+=Math.Min(1,Math.Max(0,s.angle-18)/40);
   risk+=Math.Min(1,Math.Max(0,Difficulty(table,s)-.35)/1.05);
   if(s.ball!=(ordered?9:8))position+=Math.Min(1,Math.Max(0,(s.path.Last()-s.ghost).len()-650)/1700+.12*s.rails+.08*Math.Abs(s.side));
   table=After(table,s);
  }
  if(played==0){hint="未完成进攻，按零分记";return "球商评分  0 / 100";}
  double loss=won?0:15+25*(1-Math.Min(1,played/(double)left));
  double a=20*cut/played,b=15*position/Math.Max(1,played-1),c=25*risk/played;
  int score=(int)Math.Round(Math.Max(0,100-loss-a-b-c));
  double max=Math.Max(Math.Max(a,b),Math.Max(c,loss));
  hint=max<.5?"选球稳，走位简洁":max==loss?"未清台，优先保留下杆":max==a?"大角度切球偏多":max==b?"母球走位偏远或吃库多":"部分进球容错偏小";
  return "球商评分  "+score+" / 100";
 }
}
partial class Desk {
 string lastIQ,otherIQ,iqHint;
 string PlaybackIQ(bool won,bool group,out string hint){
  if(opening||parts.Count==0){hint="未上手，没有进攻杆";return "球商评分  0 / 100";}
  return Engine.IQ(parts[0].start,parts.SelectMany(p=>p.route.shots).Take(playing+1),won,group,out hint,challenge&&Numbered);
 }
}
