partial class Desk {
 // Calibrated with the same rack physics and stroke noise used in challenges.
 sealed class BreakSetup {
  public V cue=new V(610,350);
  public double shift=-40.25,spin=2,side;
  public int power=48;
  public bool tight=true;
 }
 static readonly BreakSetup nineDefault=new BreakSetup();
 static readonly BreakSetup nineSafe=new BreakSetup{cue=new V(610,310),shift=-39.05,power=46};
 // Longer spread along the table, retaining the two control options.
 static readonly BreakSetup nineSpread=new BreakSetup{cue=new V(610,320),shift=-39.55,power=68};
 BreakSetup otherBreak=nineSpread;
 bool NinePresetActive {get{return NineMode>=2;}}
 int NineMode {get{return discipline==9&&MatchesBreak(nineDefault)?2:discipline==9&&MatchesBreak(nineSafe)?3:discipline==9&&MatchesBreak(nineSpread)?4:hardBreak?1:0;}}
 bool MatchesBreak(BreakSetup setup){
  return hardBreak&&cueSpot.x==setup.cue.x&&cueSpot.y==setup.cue.y&&
    offset==setup.shift&&breakSpin==setup.spin&&breakSide==setup.side&&breakPower==setup.power;
 }
 void ApplyBreak(BreakSetup setup){
  cueSpot=setup.cue;offset=setup.shift;breakPower=setup.power;
  breakSpin=setup.spin;breakSide=setup.side;hardBreak=setup.tight;
 }
 void SwapNineBreak(){
  var saved=new BreakSetup{cue=cueSpot,shift=offset,power=breakPower,spin=breakSpin,side=breakSide,tight=hardBreak};
  ApplyBreak(otherBreak);otherBreak=saved;
 }
}
