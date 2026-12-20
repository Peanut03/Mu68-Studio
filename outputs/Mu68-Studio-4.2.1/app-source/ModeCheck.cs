using System;
namespace Mu68Calibration {
 sealed partial class Studio {
  static void VerifyModes(Studio w){
   var old=w.cfg;
   w.cfg=new Profile();w.testing=true;w.previewObs=false;w.ClearTest();
   try{
    var p=w.cfg.Player;
    foreach(int code in new[]{3,4,5,7,8,10,35,36,37,38,39,108,67,68,69,6,1,2,9,34,0}){
     var l=new ButtonLatches();var map=(byte[])p.Clone();var keys=new bool[135];
     map[32]=(byte)code;keys[129]=true;l.Update(map,keys);
     keys[129]=false;l.Update(map,keys);keys[32]=true;l.Update(map,keys);
     bool keep=code==6||code==1||code==2||code==9||code==34||code==0;
     Must(((l.Active&ButtonModes.Bit(33))!=0)==keep,"ADS "+code);
     keys[32]=false;l.Update(map,keys);
     Must(((l.Active&ButtonModes.Bit(33))!=0)==keep,"ADS release "+code);
    }
    Console.WriteLine("PASS ADS toggle and remaps");
    var model=new MouseModel();p[0]=1;
    Must(Profile.Parse(w.cfg.Encode()).Player[0]==1,"position round trip");
    Must(model.Step(w.cfg,1,1,1000)[0]==512,"ignore isolated motion");
    var displaced=model.Step(w.cfg,157,0,1000)[0];
    Must(displaced>760&&displaced<774&&model.Step(w.cfg,0,0,10000)[0]==displaced,"hold half stick");
    model.Center=true;Must(model.Step(w.cfg,0,0,60000)[0]<displaced&&model.Step(w.cfg,0,0,60000)[0]==512,"spring center");
    p[0]=0;
    Must(p[6]==41&&p[103]==2&&p[44]==1&&p[9]==3&&p[21]==3&&p[133]==0&&p[134]==0,"default crouch / jump / X / wheel");
    for(int n=0;n<256;n++){
     bool valid=n<=47||(n>64&&n<=253&&n!=66&&n!=97&&n!=118);
     Must(valid==ButtonModes.Valid(n),"encoding "+n);
     if(!valid||ButtonModes.IsTimed(n))continue;
     Must(ButtonModes.Encode(ButtonModes.Target(n),ButtonModes.IsToggle(n))==n,"canonical "+n);
    }
    Action<bool> c=down=>w.KeyboardReport(0x2E,down?0:1,67);
    Action<bool> ctrl=down=>w.KeyboardReport(0x1D,down?0:1,17);
    Action<bool> space=down=>w.KeyboardReport(0x39,down?0:1,32);
    Action<bool> crouch=on=>Must(w.controller.Bits==(on?2:0),"crouch "+on);
    Action<bool> jumping=withB=>Must(w.controller.Bits==(withB?3:1),"jump with B "+withB);
    c(true);c(true);c(false);crouch(true);
    Must(w.readings.recent.Text.Contains("切换"),"C label");
    ctrl(true);crouch(true);ctrl(false);crouch(false);
    Must(w.readings.recent.Text.Contains("按住"),"Ctrl label");
    ctrl(true);c(true);crouch(true);ctrl(false);crouch(false);c(false);crouch(false);
    ctrl(true);crouch(true);ctrl(false);crouch(false);
    c(true);c(false);space(true);jumping(true);space(false);crouch(false);
    c(true);space(true);jumping(true);space(false);crouch(false);c(false);
    space(true);c(true);c(false);space(true);jumping(true);space(false);crouch(true);
    ctrl(true);crouch(true);
    for(int i=0;i<8;i++){
     space(true);jumping(true);space(false);crouch(true);
    }
    space(true);jumping(true);ctrl(false);jumping(false);space(false);crouch(false);
    // A different hold must stay active after Space drops C's toggle.
    byte oldE=p[8];p[8]=2;
    c(true);c(false);w.Press(8,true);space(true);jumping(true);space(false);crouch(true);
    w.Press(8,false);crouch(false);
    // A different toggle source must retain ownership across Ctrl and Space.
    p[8]=41;w.Press(8,true);c(true);w.Press(8,false);c(false);
    ctrl(true);ctrl(false);crouch(true);space(true);jumping(true);space(false);crouch(true);
    c(true);c(false);crouch(false);p[8]=oldE;
    p[103]=3;p[44]=3;
    c(true);c(false);ctrl(true);ctrl(false);space(true);space(false);crouch(true);
    c(true);c(false);crouch(false);p[103]=2;p[44]=1;
    // Exercise the actual observer preview using the same assignments.
    w.previewChoice.SelectedIndex=1;
    w.cfg.Observer[6]=41;w.cfg.Observer[103]=2;w.cfg.Observer[44]=1;
    c(true);c(false);ctrl(true);ctrl(false);space(true);jumping(true);space(false);crouch(true);
    w.previewChoice.SelectedIndex=0;crouch(false);
    // Board diagnostics use single-frame snapshots, including simultaneous edges.
    var snap=new ButtonLatches();var held=new bool[135];held[6]=held[44]=true;
    snap.Update(p,held);Must(snap.Active==0,"simultaneous jump cancels C");
    snap.Clear();snap.Update(p,held,crouchSupported:false);Must(snap.Active==2,"legacy snapshot");
    snap.Clear();held[103]=true;snap.Update(p,held);
    Must(snap.Active==0&&Pad.Evaluate(w.cfg.V,p,held,new int[4],snap.Output(0))[0]==3,"simultaneous C / Ctrl / Space");
    Console.WriteLine("PASS crouch: C lock, Ctrl handoff, 8 held-crouch jumps, Space edges, remaps, shared B, observer, legacy and simultaneous snapshots");
    c(true);w.Press(41,true);w.Press(41,false);crouch(false);c(false);crouch(false);
    var a=(IntPtr)21;var b=(IntPtr)22;
    w.KeyboardReport(0x1D,0,17,a);w.KeyboardReport(0x1D,0,17,b);
    w.KeyboardReport(0x1D,1,17,a);crouch(true);
    w.RemoveInput(b);crouch(false);
    w.KeyboardReport(0x2E,0,67,a);w.KeyboardReport(0x2E,1,67,a);crouch(true);
    w.RemoveInput(a);crouch(false);
    for(int target=1;target<=39;target++){
     w.ClearTest();p[8]=p[10]=ButtonModes.Encode(target,true);p[9]=p[21]=(byte)target;
     Must(Profile.Parse(w.cfg.Encode()).Player[8]==p[8],"profile "+target);
     w.Press(8,true);w.Press(10,true);w.Press(8,false);w.Press(10,false);
     Must(w.latches.Active==ButtonModes.Bit(target),"overlapping toggles "+target);
     w.Press(9,true);w.Press(21,true);w.Press(8,true);w.Press(8,false);w.Press(9,false);
     Must(w.latches.Active==0,"toggle off while held "+target);
     int bits=target<=32?1<<(target-1):target==39?48:0;
     Must(w.controller.Bits==bits&&w.controller.LT==(target==33)&&w.controller.RT==(target==34)
       &&w.controller.Hat==(target>=35&&target<=38?90*(target-35):-1),"remaining hold "+target);
     w.Press(21,false);
     Must(w.controller.Bits==0&&!w.controller.LT&&!w.controller.RT&&w.controller.Hat==-1,"last release "+target);
    }
    p[133]=ButtonModes.Encode(3,true);
    w.MouseReport(1024,120,true);Must(w.controller.Bits==4,"wheel on");
    w.MouseReport(1024,120,true);Must(w.controller.Bits==0,"wheel off");
    c(true);c(false);w.previewChoice.SelectedIndex=1;w.previewChoice.SelectedIndex=0;
    w.ShowButtons();crouch(false);
    c(true);c(false);w.StopLocal();Must(!w.testing&&w.latches.Active==0,"preview stop");
   }finally{w.cfg=old;w.testing=false;w.previewObs=false;w.ClearTest();w.RefreshTest();}
   Console.WriteLine("PASS modes: C / left Ctrl, cross-device release, 39 shared hold and toggle targets, reset, profiles, wheel");
  }
 }
}
