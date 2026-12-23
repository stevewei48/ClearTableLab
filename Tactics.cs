using System;
using System.Linq;
using System.Collections.Generic;

class MatchPlan {
 public int lead,left,own,opponent;
 public double bias;
 public bool Chase {get{return left<=5&&lead< -4*left;}}
 public bool Protect {get{return left<=5&&lead>0;}}
 public bool Trap {get{return opponent==2&&!Chase;}}
 public MatchPlan(NineDuel d,double learned=0){
  int p=d.player;
  lead=d.score[p]-d.score[1-p];left=d.rounds-d.rack+1;
  own=d.rackFouls[p];opponent=d.rackFouls[1-p];bias=learned;
 }
 public MatchPlan(){left=40;}
 public double Threshold(bool defend){
  return (defend?.92:1.9)+bias+(Chase?.7:Protect?-.24:0)-(Trap?.65:0)-(own==2?.12:0);
 }
 public string Reason(bool safe){
  if(own==2)return "已有两犯，先确保合法碰球";
  if(Trap&&safe)return "对手两犯，封锁直接解球线路";
  if(Chase)return "剩余局数有限，落后方争取高分";
  if(Protect&&safe)return "尾局领先，控制对手上手机会";
  return safe?"压缩对手能看到的击球角度":"兼顾进球和下一个目标球的角度";
 }
}

partial class Engine {
 // Integrate the cue alone up to the first object. Rolling sections can
 // be swept in one step, but the sliding path curves after each cushion.
 static bool KickRay(Dictionary<int,V> b,int id,V axis,int power,out int rails,out double quality){
  V p=b[0],v=axis*Launch(power),q=new V();double length=0;
  quality=0;rails=0;
  for(int step=0;step<300&&rails<=3;step++){
   V slip=v-q;bool sliding=slip.len()>.001;
   double dt=sliding?Math.Min(.01,slip.len()/(3.5*Slide)):v.len()/Roll;
   V acc=sliding?slip.unit()*(-Slide):v.unit()*(-Roll);
   V delta=(v+acc*(dt*.5))*dt;
   double len=delta.len();if(len<.00001)return false;
   V dir=delta.unit();var hit=Sweep(p,dir,len);
   double dist=hit.distance;
   int first=-1;
   foreach(var k in b)if(k.Key!=0){
    V gap=k.Value-p;double along=dir.dot(gap);
    if(along<=0||along>dist+D)continue;
    double disc=D*D-gap.dot(gap)+along*along;
    if(disc<=0)continue;
    double t=Math.Max(0,along-Math.Sqrt(disc));
    if(t<dist){first=k.Key;dist=t;}
   }
   length+=dist;p=p+dir*dist;
   if(first!=-1){
    quality=length/3500+rails*.14-dir.dot((b[id]-p).unit())*.65;
    return first==id&&rails>0;
   }
   if(hit.hole>=0)return false;
   bool rail=dist<len;
   if(rail)dt*=sliding?dist/len:1-Math.Sqrt(Math.Max(0,1-dist/len));
   v=v+acc*dt;q=sliding?q-acc*(2.5*dt):v;
   if(!rail){if(!sliding)return false;continue;}
   rails++;v=v*.94-hit.normal*(1.71*v.dot(hit.normal));q=q*.62;p=p+hit.normal*.0001;
  }
  return false;
 }
 // Enumerate starting rays, then validate the most promising routes using
 // the full rolling, spin and rail solver. Only count cushions before contact.
 internal static DuelStroke KickBack(Dictionary<int,V> b,int id,bool defend,int seed,int repeats,MatchPlan plan,int only=0){
  var rays=new List<Tuple<double,int,V,int>>();
  for(int i=0;i<1080;i++){
   if((i&31)==0)breakToken.ThrowIfCancellationRequested();
   double theta=i*Math.PI/540;
   V axis=new V(Math.Cos(theta),Math.Sin(theta));
   foreach(int power in new[]{54,75,94}){
    int rails;double quality;
    if(KickRay(b,id,axis,power,out rails,out quality)&&(only==0||rails==only))
     rays.Add(Tuple.Create(quality,rails,axis,power));
   }
  }
  double best=-1e6;V chosen=new V();int strength=0,railsUsed=0;bool safe=false;
  foreach(var group in rays.GroupBy(r=>r.Item2)){
   var picked=new List<V>();
   foreach(var ray in group.OrderBy(r=>r.Item1)){
    if(picked.Any(p=>(p-ray.Item3).len()<.015))continue;
    picked.Add(ray.Item3);
    var f=FreeRoll(b,ray.Item3,Launch(ray.Item4),0,0,false,null);
    if(f.firstHit==id&&f.cueRails==ray.Item2&&!f.sunk.ContainsKey(0)&&(f.sunk.Count>0||f.railAfterHit)){
     bool pot=f.sunk.Count>0;
     double val=pot?(f.sunk.ContainsKey(9)?40:18):SafetyValue(f,id,false);
     if(!pot)val*=defend||plan.Trap?1.2:.83;
     // Reject fragile hits when a small aiming error would miss the first ball.
     foreach(double errSide in new[]{-.001,.001}){
      var dev=ray.Item3+new V(-ray.Item3.y,ray.Item3.x)*errSide;
      int k;double quality;
      if(!KickRay(b,id,dev.unit(),ray.Item4,out k,out quality)||k!=ray.Item2)val-=plan.own==2?24:7;
     }
     val-=ray.Item1+.12*f.cueRails;
     if(val>best){best=val;chosen=ray.Item3;strength=ray.Item4;railsUsed=f.cueRails;safe=!pot;}
    }
    if(picked.Count>=7)break;
   }
  }
  if(strength==0)return null;
  double err=Samples(seed)[0,0].aim*.00085*(1+4*repeats);
  var actual=FreeRoll(b,chosen+new V(-chosen.y,chosen.x)*err,Launch(strength),0,0,false,null);
  return new DuelStroke{action=railsUsed+" 库解球"+(safe?" · 反做":" · 拼进"),escape=true,safety=safe,power=strength,film=actual,merit=railsUsed+2};
 }

 // Compare alternative speeds and spins for the same pot. Rank how much
 // opportunity a small miss on either side would leave to the opponent.
 static Shot TwoWay(Dictionary<int,V> b,Shot shot,int id){
  var cache=new Dictionary<Tuple<V,int>,Entry>();
  var candidates=new List<Shot>{shot};
  foreach(int delta in new[]{-6,7})foreach(double spin in new[]{-1.0,0,1.0}){
   var s=TryShot(b,id,shot.hole,spin,0,shot.power+delta,shot.entry);
   if(s!=null&&s.power>0&&s.power<=100&&MovingClear(b,s))candidates.Add(s);
  }
  double best=double.MaxValue;Shot result=shot;
  foreach(var s in candidates){
   var after=After(b,s);int count;
   double cost=Difficulty(b,s)+(id==9?0:Lanes(after,false,cache,out count,MinimumBall(after)));
   V u=(s.ghost-b[0]).unit();
   foreach(double err in new[]{-.003,.003}){
    var f=FreeRoll(b,u+new V(-u.y,u.x)*err,Launch(s.power),s.spin*.60/.38,s.side,false,null);
    if(f.firstHit!=id||f.sunk.ContainsKey(0)||(!f.railAfterHit&&f.sunk.Count==0)){cost+=3;continue;}
    if(f.sunk.Count==0)cost+=Math.Max(0,1.2-.25*SafetyValue(f,id,false));
   }
   if(cost<best){best=cost;result=s;}
  }
  return result;
 }
}


