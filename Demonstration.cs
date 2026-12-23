using System;
using System.Collections.Generic;
using System.Linq;
partial class Engine {
 // In demonstration mode, backtrack before committing to a dead end.
 static bool FinishBranch(Dictionary<int,V> table,bool group,double[] weights,List<Shot> path,ref int budget,Random variation){
  if(budget--<=0)return false;
  var moves=new List<Move>();
  Choose(table,group,weights,variation,moves);
  foreach(var m in moves){
   path.Add(m.shot);
   if(m.shot.ball==8||FinishBranch(After(table,m.shot),group,weights,path,ref budget,variation))return true;
   path.RemoveAt(path.Count-1);
   if(budget<=0)break;
  }
  return false;
 }
 internal static RackRun DemoRack(Dictionary<int,V> start,double[] weights){
  RackRun best=null;
  for(int pass=0;pass<4&&best==null;pass++)
  foreach(bool group in new[]{false,true}){
   int budget=26;
   var line=new Route{balls=start,adjust=true,policy=LearnedPolicy};
   if(!FinishBranch(start,group,weights,line.shots,ref budget,pass==0?null:new Random(1751*pass)))continue;
   foreach(var s in line.shots)line.balls=After(line.balls,s);
   Evaluate(start,line,true);
   CheckLastPocket(start,line);
   line.practice=line.stable<line.shots.Count;
   if(best==null||line.success>best.line.success||line.success==best.line.success&&Effort(line)<Effort(best.line))
    best=new RackRun{group=group,line=line};
  }
  return best;
 }
}
