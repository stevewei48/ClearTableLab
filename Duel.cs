using System;
using System.Collections.Generic;
using System.Linq;

class DuelStroke {
 public Film film;
 public string action,reason;
 public string cueText;
 public int power;
 public bool safety,escape;
 public double merit;
}

// The referee consumes the actual end frame once, after each animation.
partial class NineDuel {
 public const int Length=40;
 public int rounds=Length;
 public bool human,defensive=true;
 public string Name(int p){return human?(p==0?"你":names[defensive?1:0]):names[p];}
 public bool Attack(int p){return human?p==1&&!defensive:p==0;}
 public static readonly string[] names={"强攻 AI","防守 AI"};
 public static readonly string[] awards={"普胜","小金","大金","冲进 9 号","三犯获胜"};
 public static readonly int[] points={4,7,10,7,2};
 public int[] score=new int[2],wins=new int[2],fouls=new int[2],defences=new int[2];
 public int[,] counts=new int[2,5];
 public int rack,player,stroke,visits,seed,level=5;
 public double bias;
 public int[] rackFouls=new int[2];
 public int escapeStreak;
 public bool hand,hasOne,over,wasFoul;
 public string report="",last="";
 public Dictionary<int,V> table;
 public readonly List<Tuple<double,string>> top=new List<Tuple<double,string>>();
 public readonly List<string> history=new List<string>();
 public bool Done {get{return over&&rack==rounds;}}
 public string Verdict {get{return score[0]==score[1]?"平局":Name(score[0]>score[1]?0:1)+" 获胜";}}
 public void Begin(){
  if(Done)throw new InvalidOperationException();
  group=-1;player=rack%2;rack++;rackFouls[0]=rackFouls[1]=0;over=hand=false;escapeStreak=stroke=visits=0;hasOne=true;table=null;
 }
 void Award(int winner,int type){
  int value=points[type];
  score[winner]+=value;wins[winner]++;counts[winner,type]++;over=true;hand=false;
  report=Name(winner)+" · "+awards[type]+" +"+value;
  last="第 "+rack+" 局  "+report;
  history.Add(last+"    "+score[0]+" : "+score[1]+"     犯规 "+rackFouls[0]+" : "+rackFouls[1]);
 }
 public void Resolve(DuelStroke turn){
  if(over)throw new InvalidOperationException();
  if(eight){ResolveEight(turn);return;}
  Film f=turn.film;
  var end=f.Frame(f.duration);
  bool start=stroke++==0;
  int id=start?1:table.Keys.Where(k=>k!=0).Min();
  bool pot=f.sunk.Keys.Any(k=>k!=0);
  int opponent=1-player;
  if(turn.safety)defences[player]++;
  if(Attack(player))escapeStreak=turn.escape?escapeStreak+1:0;
  string fault=!end.ContainsKey(0)?"母球落袋":f.firstHit==0?"未碰球":f.firstHit!=id?"先碰错球":
    !pot&&!f.railAfterHit?"未碰库":null;
  wasFoul=fault!=null;table=end;hand=false;
  if(fault!=null){
   rackFouls[player]++;fouls[player]++;
   if(rackFouls[player]>=3){Award(opponent,4);return;}
   score[opponent]++;hand=true;
   end.Remove(0);
   if(!end.ContainsKey(9))end[9]=Engine.DuelSpot(end);
   report=fault+" · "+Name(opponent)+" +1";
  }else if(!end.ContainsKey(9)){
   int type=start?3:visits==0?(id==9?2:1):hasOne&&id==9?1:0;
   Award(player,type);
   return;
  }else if(pot){
   report="进 "+string.Join("、",f.sunk.Keys.OrderBy(x=>x))+" 号 · 继续进攻";
   return;
  }else report=(start?"空冲":turn.safety?"防守交接":"未进球")+" · "+Name(opponent)+" 上手";
  visits++;player=opponent;hasOne=end.ContainsKey(1);
 }
}

partial class Engine {
 internal static V DuelSpot(Dictionary<int,V> b){
  for(int i=0;i<1800;i++)foreach(int sign in new[]{1,-1}){
   var p=new V(.75*W+i*sign,H/2);
   if(Inside(p)&&b.Values.All(x=>(x-p).len()>D+.1))return p;
  }
  throw new InvalidOperationException("无法复位");
 }
 static void PlaceDuelCue(Dictionary<int,V> b,int id){
  V obj=b[id];double best=double.MaxValue;V spot=new V();
  for(int h=0;h<6;h++){
   var e=FindEntry(obj,h);
   if(e==null||!Clear(b,id,obj,e.aim))continue;
   V n=(e.aim-obj).unit();
   foreach(int distance in new[]{310,200,125,80}){
    var p=obj-n*distance;
    if(!OnCloth(p)||!Clear(b,id,p,obj))continue;
    double cost=(e.aim-obj).len()+Math.Abs(310-distance);
    if(cost<best){spot=p;best=cost;}
   }
  }
  if(best==double.MaxValue){
   for(int x=90;x<W-60;x+=120)for(int y=90;y<H-60;y+=120){
    V p=new V(x,y);double cost=Math.Abs((p-obj).len()-270);
    if(cost<best&&(p-obj).len()>D+3&&Clear(b,id,p,obj)){spot=p;best=cost;}
   }
  }
  b[0]=best<double.MaxValue?spot:DuelSpot(b);
 }
 // Count unobstructed contact angles, including thin edges visible around a blocker.
 internal static int ContactWindows(Dictionary<int,V> b,int id){
  V obj=b[id],u=(obj-b[0]).unit(),v=new V(-u.y,u.x);
  int windows=0;
  for(int i=-5;i<=5;i++){
   double t=i*.19;
   V g=obj-(u*Math.Sqrt(1-t*t)+v*t)*D,d=g-b[0];
   if(OnCloth(g)&&d.dot(obj-g)>0&&Clear(b,id,b[0],g)&&Sweep(b[0],d.unit(),d.len()).distance>=d.len()-.01)windows++;
  }
  return windows;
 }
 static double SafetyValue(Film f,int id,bool canAttack){
  if(f.firstHit!=id||!f.railAfterHit||f.sunk.Count!=0)return -100;
  var end=f.Frame(f.duration);
  int count;
  double cost=Lanes(end,false,new Dictionary<Tuple<V,int>,Entry>(),out count,id);
  int edges=ContactWindows(end,id);
  if(canAttack&&(count>0||edges>3))return -100;
  return cost+(edges==0?6:0)-edges*.28+(end[0]-end[id]).len()/800-.4*count;
 }
 // Recheck the best safety with small aim errors before committing.

 static DuelStroke HideCue(Dictionary<int,V> b,int id,Random rng,bool canAttack,bool defend){
  V obj=b[id],u=(obj-b[0]).unit();
  double best=double.MinValue;V dir=new V();int power=0;
  var candidates=new List<Tuple<double,V,int>>();
  foreach(double cut in defend?new[]{-.96,.96,-.84,.84,-.68,.68,-.48,.48,-.23,.23,0}:new[]{-.9,.9,-.68,.68,-.4,.4,0}){
   breakToken.ThrowIfCancellationRequested();
   V ghost=obj-(u*Math.Sqrt(1-cut*cut)+new V(-u.y,u.x)*cut)*D;
   V aim=(ghost-b[0]).unit();
   if(!OnCloth(ghost)||!Clear(b,id,b[0],ghost))continue;
   foreach(int p in defend?new[]{19,26,34,43,53}:new[]{27,38,51}){
    Film preview=FreeRoll(b,aim,Launch(p),0,0,false,null);
    double value=SafetyValue(preview,id,canAttack);
    if(value>-90)candidates.Add(Tuple.Create(value,aim,p));
   }
  }
  foreach(var c in candidates.OrderByDescending(x=>x.Item1).Take(defend?4:1)){
   double value=c.Item1;V axis=c.Item2;
   if(defend)foreach(double delta in new[]{-.001,.001}){
    var check=FreeRoll(b,axis+new V(-axis.y,axis.x)*delta,Launch(c.Item3),0,0,false,null);
    value+=.45*SafetyValue(check,id,false);
   }
   if(value>best){best=value;dir=axis;power=c.Item3;}
  }
  if(power==0||canAttack&&best<0)return null;
  dir=dir+new V(-dir.y,dir.x)*(.002*(rng.NextDouble()-.5));
  return new DuelStroke{action="防守 · 限制下杆",safety=true,power=power,film=FreeRoll(b,dir,Launch(power),0,0,false,null)};
 }
 internal static DuelStroke DuelPlay(Dictionary<int,V> input,bool defence,bool hand,int seed,int streak=0,MatchPlan tactics=null){
  var planState=tactics??new MatchPlan();
  var move=DecideDuel(input,defence,hand,seed,streak,planState);
  move.reason=planState.Reason(move.safety);
  return move;
 }
 static DuelStroke DecideDuel(Dictionary<int,V> input,bool defence,bool hand,int seed,int streak,MatchPlan tactics){
  var b=new Dictionary<int,V>(input);
  int id=MinimumBall(b);
  if(hand)PlaceDuelCue(b,id);
  var rng=new Random(seed);
  var plan=OrderedPlan(b,Math.Min(tactics.left<=3?5:3,b.Count-1),3);
  Shot shot=plan.shots.FirstOrDefault();
  if(id!=9&&!tactics.Chase&&(shot==null||!defence&&Difficulty(b,shot)>.55)){
   var combo=OrderedCombos(b,id,true).OrderBy(s=>Difficulty(b,s)).FirstOrDefault();
   if(combo!=null&&(shot==null||Difficulty(b,combo)<1.3))shot=combo;
  }
  // An open finish is worth taking. Otherwise defend only if the leave is hard.
  double risk=shot==null?double.MaxValue:Difficulty(b,shot);
  bool difficult=shot==null||risk>tactics.Threshold(defence)||(!tactics.Chase&&(shot.angle>56||shot.Bank||shot.Special));
  if((defence||tactics.Trap||tactics.Protect)&&difficult&&(id!=9||shot==null)&&(!tactics.Chase||shot==null)){
   var safety=HideCue(b,id,rng,shot!=null,defence);
   if(safety!=null)return safety;
  }
  int repeats=defence||hand?0:Math.Min(streak,3);
  if(shot==null){
   if(ContactWindows(b,id)<=2){
    var kick=KickBack(b,id,defence,seed,repeats,tactics);
    if(kick!=null)return kick;
   }
   var desperate=LastAttack(b,true,false,null,seed,1+repeats*4);
   if(desperate!=null)return new DuelStroke{escape=true,action="强攻 · 解 "+id+" 号",power=desperate.power,film=desperate.live};
   return new DuelStroke{escape=true,action="解球 · "+id+" 号",power=48,film=FreeRoll(b,(b[id]-b[0]).unit()+new V(1,-1)*(.004*repeats*(rng.NextDouble()-.5)),Launch(48),0,0,false,null)};
  }
  if(!shot.Special&&!shot.Bank&&risk>.55&&!tactics.Chase)shot=TwoWay(b,shot,id);
  return ExecuteMove(b,shot,seed,repeats);
 }
 static DuelStroke ExecuteMove(Dictionary<int,V> b,Shot shot,int seed,int repeats){
  int id=shot.ball;
  Film film;
  int power=shot.power;
  if(shot.Special){
   if(shot.style==Kind.Jump&&repeats>0){
    var err=Samples(seed)[0,0];err.aim*=1+repeats*4;
    var jump=Attempt(b,shot,err);
    if(jump!=null)shot=jump;
    else return new DuelStroke{escape=true,action="解球 · "+id+" 号",power=power,film=FreeRoll(b,shot.ghost-b[0],Launch(power),0,0,false,null)};
   }
   film=Replay(b,shot);film.firstHit=shot.style==Kind.Combo?shot.entry.other:shot.ball;
  }else{
   V d=shot.ghost-b[0],u=d.unit();
   var err=Samples(seed)[0,0];
   double deviation=Spread(b,u,d.len(),shot)*err.aim/d.len();
   power=Math.Max(1,Math.Min(100,power+err.power));
    var tip=new V(shot.side+err.lateral,shot.spin+err.vertical);
    if(tip.len()>Math.Sqrt(8))tip=tip.unit()*Math.Sqrt(8);
    film=FreeRoll(b,u+new V(-u.y,u.x)*deviation,Launch(power),tip.y*(.60/.38),tip.x,false,null,false,true);
  }
  return new DuelStroke{cueText=shot.Stroke+(Math.Abs(shot.side)<.01?"":shot.side<0?"左塞":"右塞"),escape=shot.style==Kind.Jump,merit=(shot.Bank||shot.Special?4:0)+shot.angle/25+(b[0]-shot.ghost).len()/850,action=shot.Description,power=power,film=film};
 }
}
