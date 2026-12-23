using System;
using System.Linq;
using System.Collections.Generic;

partial class Engine {
 // Optimise the first shaky transition, including the previous setup shot.
 // Later guesses must not veto an otherwise playable prefix.
 static double TransitionScore(Route line){
  int n=line.shots.Count,attempts=line.samples;
  double penalty=0;
  for(int j=0;j<n;j++){
   double rate=line.through[j]/(double)Math.Max(1,attempts);
   penalty+=Math.Max(0,.74-rate);
   attempts=line.through[j];
  }
  return line.stable+.6*attempts/line.samples-penalty;
 }
 static Route RepairLeave(Dictionary<int,V> start,Route line){
  int j=line.stable;
  Route result=new Route{shots=line.shots.Take(j+1).ToList(),cost=line.cost,balls=start};
  foreach(var s in result.shots)result.balls=After(result.balls,s);
  Evaluate(start,result,false,80);
  for(int pass=0;pass<2;pass++){
   for(int i=j-1;i>=Math.Max(0,j-2);i--){
    var basis=result;
    for(int k=0;k<12;k++){
     int d=k%2==0?1:-1;
     int change=k<2?6:k<4?3:k<6?1:0;
     double spin=k==6||k==7?.45:k==8||k==9?.2:0;
     var test=Variant(start,basis,i,d*(pass==0?change:(change+1)/2),
      d*spin/(pass+1),k>=10?d*.45/(pass+1):0);
     if(test==null)continue;
     Evaluate(start,test,false,80);
     if(TransitionScore(test)>TransitionScore(result))result=test;
    }
   }
  }
  Evaluate(start,result);
  return result;
 }
 // Along the final approach, a small speed error moves the cue ball mostly
 // forward/backward. Use a separate perpendicular axis for line errors.
 public static V FinishAxis(Shot s){
  V end=s.path.Last();
  for(int i=s.path.Count-2;i>=0;i--){
   V v=end-s.path[i];
   if(v.len()>1)return v.unit();
  }
  return s.normal;
 }
 static bool Connects(Dictionary<int,V> b,V cue,Shot second,Shot third){
  if(!OnCloth(cue)||!Clear(b,0,cue,cue))return false;
  var table=new Dictionary<int,V>(b);
  table[0]=cue;
  var play=Attempt(table,second,new ErrorSample());
  if(play==null||Difficulty(table,play)>1.30)return false;
  if(third==null)return true;
  var next=After(table,play);
  var outShot=Attempt(next,third,new ErrorSample());
  return outShot!=null&&Difficulty(next,outShot)<=1.30;
 }
 static readonly V[] leaveOffsets={
  new V(60,0),new V(135,0),new V(-60,0),new V(-135,0),
  new V(0,45),new V(0,-45),new V(65,42),new V(65,-42),new V(-65,42),new V(-65,-42)
 };
 // Sample a local patch and retain only the connected component that
 // contains the predicted stop. A ball or rail can split the feasible set.
 public const int Cell=12;
 public static bool[,] LeaveMap(Dictionary<int,V> before,Route route,int index){
  const int u=20,v=12;
  var area=new bool[u*2+1,v*2+1];
  if(index<0||index+1>=route.shots.Count)return area;
  var shot=route.shots[index];
  var b=After(before,shot);
  V axis=FinishAxis(shot),cross=new V(-axis.y,axis.x);
  var second=route.shots[index+1];
  Shot third=index+2<route.shots.Count?route.shots[index+2]:null;
  var visited=new bool[2*u+1,2*v+1];
  var todo=new Queue<int>();
  Action<int,int> enqueue=(x,y)=>{
   if(x<0||y<0||x>2*u||y>2*v||visited[x,y])return;
   visited[x,y]=true;
   todo.Enqueue(x*100+y);
  };
  enqueue(u,v);
  while(todo.Count>0){
   int key=todo.Dequeue(),x=key/100,y=key%100;
   V cue=b[0]+axis*((x-u)*Cell)+cross*((y-v)*Cell);
   if(!Connects(b,cue,second,third))continue;
   area[x,y]=true;
   enqueue(x-1,y);enqueue(x+1,y);enqueue(x,y-1);enqueue(x,y+1);
  }
  return area;
 }
 static readonly int[] followPowers={24,35,48,62,80,96};
 // NextShot has already checked the direct line. Check the cushion and
 // actual speed, scratch and leave before counting a continuation.
 static Shot FollowStroke(Dictionary<int,V> b,Leave pick,Entry e,int power,double spin){
  V obj=b[pick.id],v=obj-(e.aim-obj).unit()*D-b[0];
  if(Sweep(b[0],v.unit(),v.len()).distance<v.len()-.001)return null;
  Shot s=TryShot(b,pick.id,pick.hole,spin,0,power,e);
  return s!=null&&Difficulty(b,s)<=1.30?s:null;
 }
 static void ScoreArea(Leave node,Leave parent,int depth,bool stripe,Dictionary<Tuple<V,int>,Entry> entries){
  if(node.id==0)return;
  var b=node.line.balls;
  var e=entries[Tuple.Create(b[node.id],node.hole)];
  V axis=FinishAxis(node.line.shots[depth]),cross=new V(-axis.y,axis.x);
  double best=4;
  foreach(int power in followPowers){
   foreach(double spin in new[]{0,-1.4,1.4}){
    var second=FollowStroke(b,node,e,power,spin);
    if(second==null)continue;
    Shot third=null;
    double cost=.08*second.rails+.15*second.moved.Count+.3*Difficulty(b,second);
    if(node.id!=8){
     var next=After(b,second);
     var pick=new Leave();
     double risk=NextShot(pick,next,stripe,entries,2);
     if(risk>=5)continue;
     cost+=.45*risk;
     if(cost>=best)continue;
     var target=entries[Tuple.Create(next[pick.id],pick.hole)];
     foreach(int p in followPowers){
      third=FollowStroke(next,pick,target,p,0);
      if(third!=null)break;
     }
     if(third==null)continue;
    }
    int hits=0,trials=0,total=leaveOffsets.Length+Math.Min(5,node.count);
    foreach(V off in leaveOffsets){
     if(Connects(b,b[0]+axis*off.x+cross*off.y,second,third))hits++;
     trials++;
     if(cost+3.0*(trials-hits)/total>=best)break;
    }
    if(cost+3.0*(trials-hits)/total>=best)continue;
    foreach(var actual in node.outcomes){
     if(actual==null)continue;
     if(Connects(actual,actual[0],second,third))hits++;
     if(++trials>=leaveOffsets.Length+5)break;
    }
    best=Math.Min(best,cost+3*(1-hits/(double)trials));
    if(best<.58)break;
   }
   if(best<.58)break;
  }
  node.area=best;
  node.score+=best+.3*parent.area-1.5*node.opened;
 }
}
