using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
namespace Mu68Calibration {
 sealed partial class Studio {
  static void Snapshot(FrameworkElement frame,int w,int h,string name){
   frame.Measure(new Size(w,h));frame.Arrange(new Rect(0,0,w,h));frame.UpdateLayout();
   var img=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);img.Render(frame);
   var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(img));
   using(var f=File.Create(name+".png"))enc.Save(f);
  }
  static void CheckReadings(Studio w){
   var v=w.controller;
   var panel=w.readings;
   for(int i=0;i<2;i++){
    int x=i==0?v.X:v.Z,y=i==0?v.Y:v.Rz;
    Must(panel.disks[i].X==x&&panel.disks[i].Y==y,"disc "+i);
    double horizontal=(x-512)/(x<512?512.0:511.0);
    double vertical=(y-512)/(y<512?512.0:511.0);
    double magnitude=Math.Min(1,Math.Sqrt(horizontal*horizontal+vertical*vertical));
    Must(panel.mags[i].Text==(100*magnitude).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+"%","magnitude "+i);
    Must(panel.coords[i].Text.Contains(x.ToString())&&panel.coords[i].Text.Contains(y.ToString()),"coordinate label "+i);
    Must(panel.triggers[i].Text==((i==0?v.LT:v.RT)?"按下":"—"),"trigger "+i);
   }
   Must(v.Hat<0?panel.hat.Text=="—":panel.hat.Text.Contains(v.Hat+"°"),"hat reading");
   Must((panel.buttons.Text=="无")==(v.Bits==0),"button list");
  }
  static void CheckDepth(Studio w,int forward,int left,int back,int right){
   int[] expected={forward,left,back,right};
   for(int i=0;i<4;i++)Must(w.readings.depth[i].Text==expected[i].ToString(),"travel "+"WASD"[i]);
  }
  static void VerifyController(Studio w,bool render){
   KeyboardSource.Verify();
   var view=w.controller;
   var ui=(FrameworkElement)w.Content;
   w.testing=true;
   try {
    w.RefreshTest();
    Action neutral=()=>{
     Must(view.Bits==0&&view.Hat==-1&&!view.LT&&!view.RT&&view.X==512&&view.Y==512&&view.Z==512&&view.Rz==512,"rest");
     CheckReadings(w);CheckDepth(w,0,0,0,0);
    };
    Action<int> check=a=>{
     a=ButtonModes.Target(a);
     int bits=a>0&&a<=32?1<<(a-1):a==39?48:a==42?128:0;
     Must(view.Bits==bits&&view.LT==(a==33)&&view.RT==(a==34),"action "+a);
     Must(view.Hat==(a>=35&&a<=38?90*(a-35):-1),"direction "+a);
     Must(view.X==(a==44?1023:a==46?0:512)&&view.Y==(a==43?0:a==45?1023:512),"stick "+a);
     CheckReadings(w);
    };
    foreach(bool obs in new[]{false,true}){
     w.previewObs=obs;
     var map=obs?w.cfg.Observer:w.cfg.Player;
     for(int id=4;id<135;id++){
      w.ClearTest();w.Press(id,true);check(map[id]);
      w.Press(id,false);
      if(ButtonModes.IsTimed(map[id])){check(map[id]);w.ClearTest();}
      if(ButtonModes.IsToggle(map[id])){check(map[id]);w.Press(id,true);w.Press(id,false);}
      neutral();
     }
     for(byte n=0;n<=103;n++){
      if(!ButtonModes.Valid(n)||ButtonModes.IsTimed(n))continue;
      w.ClearTest();map[8]=n;
      w.KeyboardReport(0x12,0,0x45);check(n);
      w.KeyboardReport(0x12,0,0x45);check(n);
      w.KeyboardReport(0x12,1,0x45);
      if(ButtonModes.IsToggle(n)){check(n);w.KeyboardReport(0x12,0,0x45);w.KeyboardReport(0x12,1,0x45);}
      neutral();
     }
     map[8]=0;
    }
    w.previewObs=false;w.ClearTest();
    string emptyRecent=w.readings.recent.Text;
    w.KeyboardReport(0x21,0,0x46);check(3);
    Must(w.readings.buttons.Text.Contains("X")&&w.readings.recent.Text.Contains("F"),"F maps to X");
    w.KeyboardReport(0x13,0,0x52);w.KeyboardReport(0x21,1,0x46);check(3);
    Must(w.readings.buttons.Text.Contains("X")&&w.readings.recent.Text.Contains("R"),"R keeps X held");
    w.KeyboardReport(0x13,1,0x52);neutral();
    Must(w.readings.recent.Text.Contains("R"),"last source remains after release");
    w.MouseReport(1024,120,true);neutral();
    Must(w.readings.recent.Text.Contains(Pad.Sources[133]),"unbound wheel up");
    w.MouseReport(1024,-120,true);neutral();
    Must(w.readings.recent.Text.Contains(Pad.Sources[134]),"unbound wheel down");
    w.MouseReport(1,0,false);neutral();
    for(int i=0;i<5;i++){
     w.ClearTest();w.MouseReport(1<<(2*i),0,true);check(w.cfg.Player[128+i]);
     w.MouseReport(2<<(2*i),0,false);if(i==1){check(40);w.MouseReport(4,0,true);w.MouseReport(8,0,false);}
     neutral();
    }
    w.ClearTest();w.RefreshTest();w.KeyboardReport(0x11,0,0x57);w.KeyboardReport(0x13,0,0x52);
    w.KeyboardReport(0x2c,0,0x5A);w.MouseReport(1,0,true);
    Must(view.Y==0&&view.Bits==52&&view.RT,"W R Z mouse");
    CheckReadings(w);CheckDepth(w,40,0,0,0);
    foreach(string label in new[]{"X","LB","RB"})Must(w.readings.buttons.Text.Contains(label),"combo "+label);
    if(render){
     Snapshot(ui,1160,874,"studio-gamepad");
     Snapshot(ui,992,566,"studio-small");
    }
    w.previewChoice.SelectedIndex=1;neutral();
    Must(w.previewObs&&w.readings.recent.Text==emptyRecent,"switch to observer");
    w.Press(13,true);check(1);
    w.previewChoice.SelectedIndex=0;neutral();
    Must(!w.previewObs&&w.readings.recent.Text==emptyRecent,"switch to player");
    w.ClearTest();w.Press(82,true);w.Press(79,true);
    Must(view.Direction(0)&&view.Direction(90)&&!view.Direction(180)&&!view.Direction(270),"diagonal");
    CheckReadings(w);
    w.Press(80,true);Must(view.Hat==0,"opposite directions");CheckReadings(w);
    w.ClearTest();w.cfg.V[13]=65535;w.previewObs=true;w.cfg.Observer[26]=43;w.Press(26,true);check(43);
    w.previewObs=false;w.ClearTest();w.cfg=new Profile();
    w.testing=false;w.monitorBoard=true;w.RefreshTest();
    w.BoardDisplay(new long[]{512,499,768,512,1,90,1,0,0,0,4,-1,0,0,7,0});
    CheckReadings(w);CheckDepth(w,1,0,0,0);
    Must(w.readings.buttons.Text.Contains("X")&&!w.readings.recent.Text.Contains("F")&&!w.readings.recent.Text.Contains("R"),"board X has no keyboard source");
    w.BoardDisplay(new long[]{768,742,512,512,1,91,1,20,19,40,4,-1,0,0,7,0});
    CheckReadings(w);CheckDepth(w,1,20,19,40);
    w.BoardDisplay(new long[]{768,742,512,512,1,92,2,20,20,40,4,-1,0,0,7,0});
    CheckReadings(w);CheckDepth(w,2,20,20,40);
    w.BoardDisplay(new long[]{0,512,512,1023,1,0,0,0,0,0,0xffffffffL,315,1,1,7,0});
    for(int i=1;i<=32;i++)Must(view.Down(i),"board button "+i);
    Must(view.Direction(0)&&view.Direction(270)&&view.Rz==1023&&view.X==0&&view.LT&&view.RT,"board");
    CheckReadings(w);CheckDepth(w,0,0,0,0);
    Must(w.readings.buttons.Text.Contains("32"),"button 32 is listed");
    if(render)Snapshot(ui,992,566,"studio-all-buttons");
    w.StopMonitor();neutral();
   }finally{w.monitorBoard=false;w.testing=false;w.ClearTest();w.RefreshTest();}
   Console.WriteLine("PASS controller: 131 sources x 2 profiles, 84 actions x 2, raw events, holds, wheel, directional pad, 32 board buttons");
   Console.WriteLine("PASS split view: discs, magnitudes, travel, triggers, hat, buttons, recent input, profile changes and board snapshots");
  }
 }
}
