using System;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
partial class Desk {
 Form training;
 internal static string Gain(Engine.Batch r){
  int after=r.Better?r.newWins:r.oldWins;
  int extra=after-r.oldWins;
  return "练习球形清台率    "+(r.oldWins*.08).ToString("F2")+"%   →   "+(after*.08).ToString("F2")+"%"+
   "\n本批提升    "+(extra*.08).ToString("+0.00;−0.00;0.00")+" 个百分点    ·    多清 "+extra+" 局"+
   "\n"+(r.oldWins==0?"原清台次数为零，无法计算相对增幅":"相对提升    "+(extra*100.0/r.oldWins).ToString("F2")+"%")+"    ·    每组 1250 次模拟"+
   "\n对比未训练策略    "+((after-r.controlWins)*.08).ToString("+0.00;−0.00;0.00")+" 个百分点";
 }
 void OpenTraining(){
  if(training!=null){training.Activate();return;}
  var ui=training=new Form{Text="自主训练",ClientSize=new Size(536,487),StartPosition=FormStartPosition.CenterParent,
   BackColor=Color.White,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,Font=new Font("Microsoft YaHei UI",10)};
  var title=new Label{Text="三杆收尾训练",Left=24,Top=21,Width=460,Height=36,Font=new Font("Microsoft YaHei UI",15,FontStyle.Bold)};
  var info=new Label{Text="在 50 个随机球形上拟合 13 项走位评分参数，共模拟 10,000 次。\n另用 25 个新球形复测。各档独立保存，重启后可继续训练。",Left=25,Top=69,Width=472,Height=60};
  var bar=new ProgressBar{Left=26,Top=134,Width=460,Height=9,Maximum=13750};
  var status=new Label{Left=25,Top=165,Width=476,Height=245,Text="五档内置十万次训练结果。模型调整已有完整路线的最后三杆。\n关闭训练窗口会停止未完成的训练。"};
  var start=new Button{Text="开始训练",Left=332,Top=423,Width=154,Height=41,BackColor=C(blue),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
  var reset=new Button{Text="恢复原策略",Left=24,Top=423,Width=140,Height=41,FlatStyle=FlatStyle.Flat};
  var full=new CheckBox{Text="查看整局训练",Left=333,Top=19,Width=170,Height=37,Checked=true};
  ui.Controls.AddRange(new Control[]{title,info,bar,status,start,reset,full});
  var timer=new System.Windows.Forms.Timer{Interval=500};
  Action refresh=()=>{
   int level=requestedLevel,slot=full.Checked?level+3:level;
   bool rack=trainingSlot>5;
   int running=rack?trainingSlot-3:trainingSlot;
   title.Text=level+" 档  ·  "+(full.Checked?"整局训练":"三杆收尾");
   info.Text=full.Checked?"整局训练 128 局，另用相同的 64 局对比新旧策略。\n炸清次数增加时自动更新连清挑战，下一局生效。":"每批模拟 10,000 次，另用新球形复测。\n收尾权重用于下次路线分析，与整局训练轮流进行。";
   int max=rack?192:13750;
   bar.Maximum=max;bar.Value=Math.Min(max,trainingProgress);
   string phase=!trainingGate.IsSet?"训练已暂停":trainingIssue??(running+" 档  ·  "+(rack?"整局":"收尾")+"   "+trainingProgress+" / "+max);
   string total;
   try{long n=trainedCount[slot];if(n==0)n=Engine.Current(slot).batches*(full.Checked?128:10000);total="本档累计 "+n+(full.Checked?" 局":" 次");}
   catch(Exception ex){total=ex.Message;}
   status.Text=phase+"\n"+total+"    ·    关闭此窗口后继续后台训练\n\n"+
    (trainingReports[slot]??"本次启动后还没有完成这一类训练。")+
    (full.Checked&&lastGain[level]!=null?"\n最近更新    "+lastGain[level]:"");
   start.Text=trainingGate.IsSet?"暂停后台训练":"恢复后台训练";
  };
  start.Click+=(s,e)=>{ToggleTraining();refresh();};
  full.CheckedChanged+=(s,e)=>refresh();
  reset.Click+=(s,e)=>{
   int level=requestedLevel,slot=full.Checked?level+3:level;
   if(MessageBox.Show(ui,"清除所选准度档和训练类型的累计记录与权重？","恢复原策略",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
   try{
    lock(trainingSave){
     Engine.SaveModel(slot,new Engine.Model());generations[slot]++;
     trainedCount[slot]=0;trainingReports[slot]="已恢复原策略";
     if(slot>5)lastGain[level]=null;
    }
    refresh();
   }catch(Exception ex){MessageBox.Show(ui,ex.Message);}
  };
  timer.Tick+=(s,e)=>refresh();
  ui.FormClosed+=(s,e)=>{timer.Dispose();training=null;};
  refresh();timer.Start();ui.Show(this);
 }
}
