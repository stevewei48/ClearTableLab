using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

partial class Engine {
 [ThreadStatic] internal static CancellationToken breakToken;
}

partial class Desk {
 class GroupLine {
  public List<Route> plans;
  public int left;
  public Route top {get{return plans[0];}}
  public bool full {get{return top.stable>0&&top.shots[top.stable-1].ball==8;}}
  public int first {get{return top.stable==0?0:(int)Math.Round(100.0*top.through[0]/top.samples);}}
  public int clear {get{return !full?0:(int)Math.Round(100.0*top.success/top.samples);}}
  public double value {
   get{
    if(top.stable==0)return 0;
    if(full)return 2+top.success/(double)top.samples;
    // Sum of prefix survival probabilities is the expected number potted.
    double expected=top.through.Take(top.stable).Sum()/(double)top.samples;
    double follow=Math.Max(0,top.continuation)*top.through[top.stable-1]/top.samples;
    return .01+Math.Max(0,expected+.35*follow-.35*top.trappedPenalty)/left;
   }
  }
 }
 class BreakReview {
  public Film film;
  public Dictionary<int,V> table;
  public int level;
  public GroupLine[] lines;
  public Engine.RackRun run;
  public bool failed,rescuing;
  public CancellationTokenSource cancel=new CancellationTokenSource();
  public int pick {
   get{
    double a=lines[0].value,b=lines[1].value;
    if(a==0&&b==0)return -1;
    if(a==b)return lines[1].first>lines[0].first?1:0;
    return b>a?1:0;
   }
  }
  public string reason {
   get{
    if(pick<0)return "两组都缺少可靠首杆，先考虑防守";
    var a=lines[pick];var b=lines[1-pick];
    if(a.full&&!b.full)return "能连续打到黑八";
    if(a.full)return a.clear==b.clear?"两组模拟清台率接近":"模拟清台率更高";
    if(b.top.stable==0)return "另一组缺少可靠首杆";
    if(Math.Abs(a.value-b.value)<.025)return "两组接近，可按习惯选择";
    if(a.top.stable>b.top.stable)return "可连续推荐的杆数更多";
    if(a.top.trappedPenalty<b.top.trappedPenalty)return "更容易处理剩余难球";
    if(a.left<b.left)return "剩球更少，预计清台进度更高";
    return "综合进球把握和后续走位更好";
   }
  }
 }
 BreakReview reviewing,retained;
 static GroupLine EvaluateGroup(BreakReview job,bool group){
  int saved=Engine.AimLevel;
  try{
   Engine.breakToken=job.cancel.Token;
   Engine.breakToken.ThrowIfCancellationRequested();
   Engine.AimLevel=job.level;
   var b=new Dictionary<int,V>(job.table);
   return new GroupLine{plans=Engine.Solve(b,group),left=1+b.Keys.Count(id=>id!=0&&id!=8&&(id>8)==group)};
  }finally{Engine.breakToken=CancellationToken.None;Engine.AimLevel=saved;}
 }
 async void ReviewBreak(Film film){
  if(reviewing!=null&&reviewing.film==film)return;
  if(reviewing!=null)reviewing.cancel.Cancel();
  reviewing=null;
  var end=film.Frame(film.duration);
  int ordered=Numbered?discipline:0;
  if(ordered!=0?NumberFault(end)!=null:!end.ContainsKey(0)||!end.ContainsKey(8))return;
  var job=new BreakReview{film=film,table=end,level=Engine.AimLevel};
  reviewing=job;
  try{
   if(challenge){
    bool realistic=withErrors;
    int seed=breakNoise.Next();
    var currentWeights=ordered!=0?null:Engine.RackWeights(job.level);
    job.run=await Task.Run(()=>{
     var old=Engine.breakToken;int previous=Engine.AimLevel;
     try{Engine.breakToken=job.cancel.Token;Engine.AimLevel=job.level;
      if(ordered!=0)return Engine.OrderedRun(end,realistic,seed);
      return realistic?Engine.PlayRack(end,seed,currentWeights,allowRescue:true):Engine.DemoRack(end,currentWeights);
     }finally{Engine.breakToken=old;Engine.AimLevel=previous;}
    });
    if(job.run==null&&!job.cancel.IsCancellationRequested)
     {
      job.rescuing=true;
      job.lines=await Task.WhenAll(Task.Run(()=>EvaluateGroup(job,false)),Task.Run(()=>EvaluateGroup(job,true)));
      if(job.pick<0)job.run=await Task.Run(()=>Engine.RescueOpening(job.table,job.level,job.cancel.Token));
      job.rescuing=false;
     }
   }else job.lines=await Task.WhenAll(Task.Run(()=>EvaluateGroup(job,false)),Task.Run(()=>EvaluateGroup(job,true)));
  }catch(OperationCanceledException){return;}
  catch(Exception){job.failed=true;}
  if(IsDisposed||job.cancel.IsCancellationRequested)return;
  if(retained==job){
   busy=false;
   if(!job.failed)ShowGroup(job,job.pick<0?(stripe?1:0):job.pick);
  }
  Invalidate();
 }
 void ShowGroup(BreakReview job,int index){
  stripe=index==1;choice=step=0;detail=tuning=false;
  plans=job.lines[index].plans;Invalidate();
 }
 void KeepBreak(int index){
  var job=reviewing;
  reviewing=null;
  UseBreak();
  if(job==null||job.failed)return;
  retained=job;
  if(job.lines==null){busy=true;return;}
  ShowGroup(job,index);
 }
 void DrawGroups(BreakReview job){
  T("定色建议",946,146,20,ink,true);
  T("准度 "+job.level+" 档",1122,146,14,muted);
  string potted=string.Join("、",job.film.sunk.Keys.OrderBy(id=>id));
  T(potted==""?"冲球未进球 · 供下一手参考":"冲进 "+potted+" 号",946,192,14,muted);
  Divider(946,219,241);
  if(job.lines==null){
   T(job.failed?"本次分析未完成":"正在比较全色和花色",946,270,17,ink,true);
   T(job.failed?"可保留球形后重新分析":"可先保留球形，后台继续计算",946,309,14,muted);
   Btn("保留球形",946,664,242,()=>KeepBreak(0),true,47);
  }else{
   int choose=job.pick;
   T(choose<0?"暂不定色":choose==0?"建议全色":"建议花色",946,259,23,choose<0?orange:green,true);
   T(job.reason,946,296,14,muted);
   for(int i=0;i<2;i++){
    int n=i,y=329+i*116;
    GroupLine line=job.lines[i];Route r=line.top;
    Box(939,y,255,104,n==choose?sky:soft,13);
    T(i==0?"全色":"花色",954,y+23,16,ink,true);
    T(line.full?"模拟清台 "+line.clear+"%":"可接 "+r.stable+" / "+line.left+" 杆",1118,y+23,14,n==choose?blue:ink,true,true);
    if(r.stable>0){
     T("首杆 "+r.shots[0].ball+" 号 · "+r.shots[0].Destination,954,y+53,14,ink);
     T("首杆模拟通过 "+line.first+"%",954,y+81,13,muted);
    }else T("未找到可靠进攻路线",954,y+59,14,muted);
    Hit(939,y,255,104,()=>KeepBreak(n));
   }
   T("点选任一组查看路线，杆数含黑八",1067,571,13,muted,false,true);
   Btn(choose<0?"保留球形":choose==0?"查看全色路线":"查看花色路线",946,664,242,()=>KeepBreak(choose<0?(stripe?1:0):choose),true,47);
  }
  Word("重新摆球",946,614,242,BeginBreak);
 }
}

