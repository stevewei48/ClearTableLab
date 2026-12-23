using System;
using System.Linq;
using System.Collections.Generic;

partial class NineDuel {
 public bool eight;
 // Group of the human. -1 is an open table, 0 solids, 1 stripes.
 public int group=-1;
 public List<string> notes=new List<string>();
 public int GroupOf(int p){return group<0?-1:group^p;}
 public static int Colour(int id){return id==0||id==8?-1:id>8?1:0;}
 public string GroupName(int p){return group<0?"未定色":GroupOf(p)==0?"全色":"花色";}
 public int[] Targets(Dictionary<int,V> b,int p){
  var ids=b.Keys.Where(i=>i>0).OrderBy(i=>i);
  if(!eight)return ids.Take(1).ToArray();
  var legal=ids.Where(i=>i!=8&&(group<0||Colour(i)==GroupOf(p))).ToArray();
  return legal.Length==0?new[]{8}:legal;
 }
 void FinishEight(int winner,string why){
  over=true;hand=false;score[winner]++;wins[winner]++;
  report=Name(winner)+"获胜 · "+why;
  last="第 "+rack+" 局  "+report;
  history.Add(last+"    "+score[0]+" : "+score[1]);
 }
 void ResolveEight(DuelStroke t){
  var f=t.film;
  bool start=stroke++==0;
  bool legal=start?f.firstHit!=8:Targets(table,player).Contains(f.firstHit);
  int other=1-player;
  var pots=f.sunk.Where(k=>k.Key!=0).OrderBy(k=>k.Value).Select(k=>k.Key).ToArray();
  table=f.Frame(f.duration);
  if(t.safety)defences[player]++;
  string foul=!table.ContainsKey(0)?"母球落袋":f.firstHit==0?"未碰球":!legal?"先碰错球":
   pots.Length==0&&!f.railAfterHit?"未碰库":null;
  wasFoul=foul!=null;hand=false;
  if(wasFoul){fouls[player]++;rackFouls[player]++;}
  if(!table.ContainsKey(8)){
   if(start)table[8]=Engine.DuelSpot(table);
   else{
    bool win=legal&&f.firstHit==8&&!wasFoul;
    FinishEight(win?player:other,win?"打进黑八":f.firstHit==8&&legal?"黑八犯规":"提前进黑八");return;
   }
  }
  if(wasFoul){
   table.Remove(0);hand=true;report=foul+" · "+Name(other)+"获得自由球";
  }else{
   if(!start&&group<0&&pots.Length>0)group=Colour(pots[0])^player;
   if(start?pots.Length>0:pots.Any(id=>Colour(id)==GroupOf(player))){
    report=start?"开球有进 · 继续选色":"进 "+string.Join("、",pots)+" 号 · 继续打"+GroupName(player);return;
   }
   report=(pots.Length>0?"只进对方球":start?"空冲":"未进球")+" · "+Name(other)+"上手";
  }
  visits++;player=other;
 }
}

partial class Engine {
 internal static DuelStroke EightPlay(NineDuel d){
  var b=new Dictionary<int,V>(d.table);
  var ids=d.Targets(b,d.player);
  var rng=new Random(d.seed);
  if(d.hand){
   double best=double.MaxValue;V spot=new V();
   foreach(int k in ids){
    b.Remove(0);PlaceDuelCue(b,k);
    if(!Inside(b[0])||b.Any(x=>x.Key!=0&&(x.Value-b[0]).len()<D))continue;
    int n;double value=Lanes(b,k>8,new Dictionary<Tuple<V,int>,Entry>(),out n,k);
    if(value<best){best=value;spot=b[0];}
   }
   b.Remove(0);b[0]=best<double.MaxValue?spot:DuelSpot(b);
  }
  Move choice=null;
  foreach(bool stripe in ids.Select(i=>i==8?d.GroupOf(d.player)==1:i>8).Distinct()){
   var move=Choose(b,stripe,null,null);
   if(move!=null&&ids.Contains(move.shot.ball)&&(choice==null||move.cost<choice.cost))choice=move;
  }
  int id=ids.OrderByDescending(k=>ContactWindows(b,k)).ThenBy(k=>(b[k]-b[0]).len()).First();
  if(choice==null||d.defensive&&Difficulty(b,choice.shot)>1.05){
   DuelStroke safety=null;double best=double.MaxValue;
   foreach(int k in ids.OrderByDescending(i=>ContactWindows(b,i)).Take(d.defensive?3:1)){
    var s=HideCue(b,k,rng,false,false);
    if(s==null||s.film.firstHit!=k||s.film.sunk.Count!=0||!s.film.railAfterHit)continue;
    var end=s.film.Frame(s.film.duration);
    int n;double risk=0;
    foreach(bool stripe in d.Targets(end,1-d.player).Select(i=>i==8?d.GroupOf(1-d.player)==1:i>8).Distinct()){
     double cost=Lanes(end,stripe,new Dictionary<Tuple<V,int>,Entry>(),out n);
     risk+=n+(4-cost)*.4;
    }
    if(risk<best){best=risk;safety=s;}
   }
   if(safety!=null&&(choice==null||best<.5)){safety.reason="压缩对方可直接进攻的球路";return safety;}
  }
  if(choice!=null){
   var s=ExecuteMove(b,choice.shot,d.seed,0);
   s.reason=choice.shot.ball==8?"清完本组，收黑八":"进攻 "+choice.shot.ball+" 号，兼顾下一杆";return s;
  }
  if(ContactWindows(b,id)<=2){
   var kick=KickBack(b,id,d.defensive,d.seed,0,new MatchPlan());
   if(kick!=null){kick.reason="绕开挡球，争取合法首碰";return kick;}
  }
  return new DuelStroke{film=FreeRoll(b,b[id]-b[0],Launch(35),0,0,false,null),power=35,action="解 "+id+" 号",reason="先碰本组球"};
 }
}
