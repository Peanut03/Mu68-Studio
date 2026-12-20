using System;
using System.Windows;
namespace Mu68Calibration {
 sealed partial class Studio {
  // Exercise the same display path as a real magnetic preview, with a
  // deterministic frame duration independent of the Windows UI timer.
  static void VerifyRampPreview(Studio w){
   var v=w.controller;
   foreach(int mode in new[]{1,2}){
    int frames=mode==1?4:8;
    w.ClearTest();w.cfg.Ramp=mode;
    w.ApplyTravel(770,1,1);w.TestFrame(1000);
    int first=v.X;
    Must(first>499&&first<512&&v.Y==512,"fractional first A frame");
    CheckDepth(w,0,1,0,0);CheckReadings(w);
    w.Press(44,true);w.ShowButtons();w.Press(44,false);
    Must(v.X==first,"button events must not advance movement");
    for(int i=1;i<frames;i++){
     int previous=v.X;w.TestFrame(1000);
     Must(v.X<=previous&&v.X>=499,"A ramp monotone");
    }
    Must(v.X==499,"one unit settles");
    w.ApplyTravel(770,2,11);w.TestFrame(16000);
    Must(v.X==486,"UI frame catches up");
    w.ApplyTravel(770,1,27);w.TestFrame(1000);
    Must(v.X>486&&v.X<499&&w.raw[1]==1,"fractional return");
    w.ApplyTravel(770,0,28);w.TestFrame(1000);
    Must(v.X==512,"true zero interrupts return");
    w.Press(4,true);w.ApplyTravel(770,1,29);w.TestFrame(1000);
    Must(v.X==first,"zero cleared ramp history");
    w.Press(4,false);w.RecoverTravel(w.time.ElapsedMilliseconds+80);w.ShowButtons();
    Must(v.X==512&&w.raw[1]==0,"release guard clears cached ramp immediately");
    w.ApplyTravel(514,20,112);w.TestFrame(60000);
    Must(v.Y==256,"long frame no lingering interpolation");
    w.ApplyTravel(770,1,172);w.TestFrame(1000);
    Must(v.X==first&&v.Y==256,"independent physical keys");
    w.Press(41,true);w.Press(41,false);
    Must(v.X==512&&v.Y==512,"menu reset clears partial movement");
    w.ClearTest();w.TestFrame(1000);
    Must(v.X==512&&v.Y==512,"clear leaves no motion");
   }
   Console.WriteLine("PASS magnetic preview: 1 ms press and return, steady depths, slow UI, event redraw, independent keys, recovery and reset");
  }
  static void VerifyRelease(Studio w,bool render){
   var guard=new PreviewRelease();
   for(int i=0;i<4;i++){
    guard.Clear();
    guard.Sample(i,0,1,10);
    Must(!guard.Recover(i,false,1,9000),"shallow untouched");
    guard.Pressed(i);
    Must(!guard.Recover(i,true,12,15000),"hold");
    guard.Released(i,16000);
    Must(!guard.Recover(i,false,12,16047),"grace window");
    Must(guard.Recover(i,false,12,16048),"stale value cleared");
    Must(!guard.Recover(i,false,12,17000),"one-shot recovery");
    guard.Released(i,18000);guard.Sample(i,30,19,18030);
    Must(!guard.Recover(i,false,19,18048),"slow return");
    guard.Sample(i,19,13,18070);guard.Sample(i,13,20,18072);
    Must(!guard.Recover(i,false,20,20000),"analog press resumed");
    guard.Released(i,21000);guard.Sample(i,20,0,21012);guard.Sample(i,0,1,21013);
    Must(!guard.Recover(i,false,1,22000),"new shallow press");
    guard.Released(i,23000);guard.Pressed(i);
    Must(!guard.Recover(i,false,40,25000),"quick re-press");
   }
   guard.Track(104,16,true);
   Must(guard.Tracked(104)==160&&!guard.ConfirmUp(104,false,50)&&!guard.ConfirmUp(104,true,70),"left shift state");
   Must(!guard.ConfirmUp(104,false,75)&&guard.ConfirmUp(104,false,95),"missing shift key-up");
   guard.Track(104,16,false);
   Must(guard.Tracked(104)==0,"forget shift");
   // Unopened dummy handle selects analog mode. No real input or device I/O.
   w.cfg=new Profile();w.cfg.Ramp=0;w.previewObs=false;w.testing=true;w.mu=new MuDevice();
   try{
    w.ClearTest();w.RefreshTest();
    var v=w.controller;
    w.KeyboardReport(0x1E,0,65);w.KeyboardReport(0x2A,0,16);
    w.ApplyTravel(770,12,w.time.ElapsedMilliseconds);w.ShowButtons();
    Must(v.X==358&&v.Down(9)&&w.readings.depth[1].Text=="12","reproduce screenshot A+LS");
    w.RecoverTravel(w.time.ElapsedMilliseconds+90000);w.ShowButtons();
    Must(v.X==358,"held A must not decay");
    w.KeyboardReport(0x1E,1,65);w.KeyboardReport(0x2A,1,16);
    w.RecoverTravel(w.time.ElapsedMilliseconds+80);w.ShowButtons();
    Must(v.X==512&&!v.Down(9)&&w.readings.depth[1].Text=="0","release A and LS");
    if(render)Snapshot((FrameworkElement)w.Content,1134,807,"studio-released");
    w.ClearTest();
    for(int m=0;m<=40;m++){
     w.ApplyTravel(770,m,50+m);w.RecoverTravel(50000);w.ShowButtons();
     Must(v.X==512-(int)Math.Round(m*512.0/40)&&w.raw[1]==m,"A linear "+m);
    }
    w.Press(4,true);w.Press(4,false);w.ApplyTravel(770,0,w.time.ElapsedMilliseconds);w.ShowButtons();
    Must(v.X==512,"no delay for zero report");
    w.ApplyTravel(770,1,w.time.ElapsedMilliseconds);w.RecoverTravel(w.time.ElapsedMilliseconds+50000);w.ShowButtons();
    Must(v.X==499,"new one unit");
    w.Press(4,true);w.Press(26,true);
    w.ApplyTravel(770,12,w.time.ElapsedMilliseconds);w.ApplyTravel(514,20,w.time.ElapsedMilliseconds);
    w.Press(4,false);w.RecoverTravel(w.time.ElapsedMilliseconds+80);w.ShowButtons();
    Must(v.X==512&&v.Y==256&&w.raw[0]==20,"independent A / W release");
    w.protectRelease=false;w.Press(26,false);w.RecoverTravel(w.time.ElapsedMilliseconds+80);w.ShowButtons();
    Must(v.Y==256,"raw-only mode");
    w.protectRelease=true;w.ClearTest();w.ShowButtons();
    Must(v.X==512&&v.Y==512&&v.Bits==0,"reset");
    VerifyRampPreview(w);
   }finally{w.mu.Dispose();w.mu=null;w.testing=false;w.protectRelease=true;w.cfg=new Profile();w.ClearTest();w.RefreshTest();}
   Console.WriteLine("PASS release: A=12 X=358 + LS, release X=512 LS off, 41 A levels, shallow hold, full hold, re-press, missing key-up, raw only");
  }
 }
}
