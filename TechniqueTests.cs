using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
partial class Desk {
 void TestTechniques(){
  using(var bitmap=new Bitmap(1240,780))using(var canvas=Graphics.FromImage(bitmap)){
   Action draw=()=>{canvas.ResetTransform();Draw(canvas,1240,780);};
   Action<int,int> click=(x,y)=>{
    var e=new MouseEventArgs(MouseButtons.Left,1,x,y,0);
    OnMouseDown(e);OnMouseUp(e);draw();
   };
   foreach(var kind in new[]{Kind.Combo,Kind.Kiss,Kind.Jump}){
    ResetPlan();balls=new Dictionary<int,V>{{0,new V(750,400)},{8,new V(800,900)}};
    draw();click(902,41);
    if(kind==Kind.Combo)bitmap.Save("menu.png");
    click(701,300+39*((int)kind-1));
    if(technique!=kind||plans[0].shots.Count>0)throw new Exception("technique restriction");
    click(982,265);
    var route=plans[0];var s=route.shots.First();
    if(s.style!=kind||s.ball!=(kind==Kind.Combo?3:1))throw new Exception("technique demo");
    if(route.stable==0&&!route.practice)throw new Exception("practice warning");
    bitmap.Save(TechniqueName+".png");
    var f=Engine.Replay(balls,s);
    var end=f.Frame(f.duration);var expected=Engine.After(balls,s);
    if(f.sunk.Count!=1||end.Count!=expected.Count||end.Any(k=>(expected[k.Key]-k.Value).len()>.005))throw new Exception("trick replay");
    if(kind==Kind.Combo){
     double hit=f.tracks[3].First(k=>k.time>0).time;
     var touch=f.Frame(hit);
     if(s.entry.other!=1||Math.Abs((touch[1]-touch[3]).len()-2*Engine.R)>.01)throw new Exception("transmission");
     var invalid=new Dictionary<int,V>(balls);invalid[10]=invalid[1];invalid.Remove(1);
     if(Engine.Solve(invalid,false,false,false,kind)[0].shots.Count!=0)throw new Exception("wrong group");
    }
    if(kind==Kind.Kiss&&(!end.ContainsKey(10)||(end[10]-balls[10]).len()<1))throw new Exception("kiss");
    if(kind==Kind.Jump){
     var clear=new Dictionary<int,V>(balls);clear.Remove(9);
     if(f.peak<2*Engine.R||f.flightTime<=0||Engine.TryShot(clear,1,s.hole,0,0,s.power,s.entry)!=null)throw new Exception("flight");
     if((f.Frame(f.flightTime)[0]-s.landing).len()>.001)throw new Exception("landing");
     PlayShot(0);elapsed=wind+.5*f.flightTime;draw();bitmap.Save("腾空.png");ClosePlayer();
    }
    Tune(s);draw();
    if(trial==null||trial.style!=kind)throw new Exception("technique tuning");
    Console.WriteLine(kind+" "+route.through[0]+"/"+route.samples+" OK");
   }
  }
  using(var asyncDesk=new Desk(true)){
   var timer=System.Diagnostics.Stopwatch.StartNew();
   asyncDesk.Demo();asyncDesk.ResetPlan();
   asyncDesk.technique=Kind.Jump;asyncDesk.TechniqueDemo();
   while(asyncDesk.busy&&timer.ElapsedMilliseconds<30000){Application.DoEvents();System.Threading.Thread.Sleep(10);}
   if(asyncDesk.busy||asyncDesk.plans[0].shots[0].style!=Kind.Jump)throw new Exception("stale result");
   Console.WriteLine("Background search OK");
  }
 }
}
