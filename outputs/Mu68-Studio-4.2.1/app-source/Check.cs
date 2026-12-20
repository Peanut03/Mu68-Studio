using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Mu68Calibration{
 sealed partial class Studio{
  static void Must(bool ok,string s){if(!ok)throw new InvalidDataException(s);}
  static void VerifyInputRule(){
   var rule=InputRule.Example();string txt=rule.Text();
   Must(InputRule.Parse(txt).Wire()==rule.Wire(),"rule roundtrip");
   Must(rule.Sample("01 F4 01 00 00 00 00 E8 03").Contains("W  20"),"frame sample");
   var keyed=new InputRule(new[]{4660,17185,2,65281,1,4,1,2,1,0,1000,1,3,5,7,60,1,2,40,20});
   Must(keyed.Sample("01 03 01 F4")=="A  20","keyed sample");
   foreach(var bad in new[]{txt+"w=1",txt+"command=FF",txt.Replace("width=2","width=3"),txt.Replace("a=3","a=1"),txt.Replace("page=0xFF01","page=1"),txt.Replace("timeoutMs=60","timeoutMs=1")}){
    bool rejected=false;try{InputRule.Parse(bad);}catch(InvalidDataException){rejected=true;}Must(rejected,"invalid import accepted");
   }
   var folder=Path.Combine(Path.GetDirectoryName(typeof(Studio).Assembly.Location),"协议模板");
   if(Directory.Exists(folder))foreach(string f in Directory.GetFiles(folder,"*.muhid"))Must(InputRule.Parse(File.ReadAllText(f)).V[0]==4660,"bundled template");
   Console.WriteLine("PASS HID profile codec, samples and rejection cases");
  }
  static void VerifyAdaptive(){
   VerifyInputRule();
   var q=new Profile();q.Player[1]=4;
   new byte[]{38,6,15,26}.CopyTo(q.Observer,0);
   Must(Math.Abs(MouseModel.Custom(q,.15)-.25)<1e-9&&Math.Abs(MouseModel.Custom(q,.375)-.5)<1e-9,"inverse points");
   q.SelectMode(6);Must(q.RcMs==0,"RC starts at zero");
   for(int rc=0;rc<=40;rc++){
    q.Player[1]=(byte)rc;
    var copy=Profile.Parse(q.Encode());
    Must(copy.Inverse&&copy.RcMs==(rc-20)*.5,"RC inverse codec");
    var mm=new MouseModel();int start=mm.Step(q,2,0,1000)[0],rawRc=Pad.Mouse(q.V,2,0,1000,q)[0];
    Must(rc==20?start==rawRc:rc<20?start>rawRc:start<rawRc,"RC sign");
    for(int i=0;i<200;i++)mm.Step(q,2,0,1000);
    Must(Math.Abs(mm.Step(q,2,0,1000)[0]-rawRc)<=1,"RC steady");
    Must(mm.Step(q,-2,0,1000)[0]<512,"RC reverse");
    for(int i=0;i<3;i++)Must(mm.Step(q,0,0,1000)[0]<=512,"no rebound");
    Must(mm.Step(q,0,0,1000)[0]==512,"RC reset");
   }
   q.SelectMode(3);Must(q.Player[1]==4,"original EMA span");
   q.SelectMode(6);Must(q.RcMs==10&&HardwareImage.Standalone(q).Length>100000,"bake RC");
   q.Observer[1]=15;bool flat=false;try{q.Validate();}catch(InvalidDataException){flat=true;}Must(flat,"flat segment");
   Console.WriteLine("PASS inverse, RC all signs and settings, curve persistence, standalone, switch back");
   var anti=new Profile();
   var legacy=anti.Encode();
   Must(!legacy.Contains(" A0,0")&&Profile.Parse(legacy).V[20]==0,"legacy anti");
   foreach(var bad in new[]{" A1"," A301,0"," A0,-1"," A1,2 R3"," A0,2 A3,4"}){
    bool rejected=false;try{Profile.Parse(legacy+bad);}catch(InvalidDataException){rejected=true;}
    Must(rejected,"anti invalid "+bad);
   }
   for(int i=0;i<=300;i++){
    anti.V[19]=i;anti.V[20]=300-i;anti.Ramp=i%3;
    var decoded=Profile.Parse(anti.Encode());Must(decoded.V.SequenceEqual(anti.V)&&decoded.Ramp==anti.Ramp,"anti codec");
    var output=Pad.Evaluate(anti.V,anti.Player,new bool[135],new[]{1,0,0,0},false,false);
    Must(Math.Abs(512-output[5]-512*(.025+.975*i/1000))<.51,"anti left");
    var z0=Pad.Mouse(anti.V,0,0,1000);Must(z0[0]==512&&z0[1]==512,"zero input");
   }
   anti.V[19]=0;anti.V[20]=50;anti.V[0]=1016;anti.V[1]=1000;
   Must(Pad.Mouse(anti.V,1,0,1000)[0]==550,"2.5% to 7.375%");
   new byte[]{39,5,15,30}.CopyTo(anti.Observer,0);
   anti.Player[0]=5;
   Must(new MouseModel().Step(anti,10,0,1000)[0]==598,"anti after custom");
   Must(HardwareImage.Standalone(anti).Length>100000,"anti baked");
   Console.WriteLine("PASS anti-deadzone 301 levels, custom order, settings, legacy, standalone");
   var p=new Profile();p.V[1]=247;p.V[18]=101;p.Player[0]=2;
   var m=new MouseModel();int z=0;
   for(int i=0;i<16;i++)z=m.Step(p,i%2==0?1:0,0,1000)[0];
   Must(z>537&&z<549,"adaptive low speed");
   Must(m.Step(p,-1,0,1000)[0]<512,"reverse");
   for(int i=0;i<3;i++)z=m.Step(p,0,0,1000)[0];
   Must(z==512,"stop");
   p.Player[1]=8;p.Player[2]=4;p.Player[3]=2;p.Ramp=2;
   Must(Profile.Parse(p.Encode()).Encode()==p.Encode(),"roundtrip");
   Must(HardwareImage.Standalone(p).Length>100000,"baked");
   new byte[]{39,8,19,31}.CopyTo(p.Observer,0);
   Must(Math.Abs(MouseModel.Custom(p,.25)-.2)<.0001,"curve");
   for(int mode=2;mode<=5;mode++){
    p.Player[0]=(byte)mode;var mm=new MouseModel();
    Must(mm.Step(p,8,0,1000)[0]==1023&&mm.Step(p,-8,0,1000)[0]==0,"reversal");
    for(int i=0;i<4;i++)z=mm.Step(p,0,0,1000)[0];
    Must(z==512&&HardwareImage.Standalone(p).Length>100000,"stop and encode");
   }
   Console.WriteLine("PASS filters, profile and standalone HEX");
  }
  static int Verify(string[] args){
   if(args[0]=="--check-hardware"){
    var h=HardwareInfo.Read();
    Console.WriteLine(String.Join(" | ",h.Product,h.Revision,h.Controller,h.Port,h.Serial,h.Detail,h.ReadClassCode,h.Values==null?"unavailable":h.Values.Id));
    Must(HardwareImage.Error("","0381")!=null&&HardwareImage.Error("bad","00ff")!=null&&HardwareImage.Error(new string('x',32),"0382")!=null,"invalid inputs");
    Must(HardwareImage.Error("键鼠转换器","0382")==null,"UTF16");
    HardwareImage.Save("default.hex",HardwareImage.Product,HardwareImage.Rev);
    HardwareImage.Save("test.hex","Mu68 键鼠转换器","0382");
    VerifyHardwareOptions();
    bool rejected=false;try{HardwareImage.Save("test.hex","Test","0383");}catch(IOException){rejected=true;}
    Must(rejected,"overwrite blocked");
    var hw=new Studio();hw.ShowPage(4,h);
    Must(hw.nav[4].Background==Pale&&!hw.hwPending&&hw.save.Visibility==Visibility.Collapsed,"hardware page");
    var view=(FrameworkElement)hw.Content;
    view.Measure(new Size(1050,930));view.Arrange(new Rect(0,0,1050,930));view.UpdateLayout();
    var shot=new RenderTargetBitmap(1050,930,96,96,PixelFormats.Pbgra32);shot.Render(view);
    var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(shot));
    using(var stream=File.Create("hardware.png"))encoder.Save(stream);
    hw.clock.Stop();hw.Close();return 0;
   }
   if(args[0]=="--compare-turns"&&args.Length==2){CompareTurns(args[1]);return 0;}
   if(args[0]=="--keyboards"){
    var list=KeyboardInventory.Scan();
    Console.WriteLine("Detected USB devices: "+list.Labels.Length+" / travel: "+list.Count);
    foreach(string label in list.Labels)Console.WriteLine(label);
    if(list.Count==1)MuDevice.AssertPresent(list.Path);
    return 0;
   }
   if(args[0]=="--check-board"){
    using(var d=new Device()){
     Profile p=d.Read();
     Console.WriteLine("IROK firmware support="+d.CheckSupport());
     if(d.AdsCancelSupported){Must(d.TestAds(),"ADS cancel board");Console.WriteLine("PASS ADS cancel 22/22");}
     Console.WriteLine("Crouch handoff="+d.CrouchSupported);
     Console.WriteLine("Left ramp supported="+d.RampSupported+" mode="+p.Ramp);
     Console.WriteLine("Button modes="+d.ModesSupported+" C="+p.Player[6]+" LCtrl="+p.Player[103]+" Space="+p.Player[44]);
     Console.WriteLine("Timed Y supported="+d.TimedYSupported+" keys 1/2/3="+p.Player[30]+"/"+p.Player[31]+"/"+p.Player[32]+" numpad3="+p.Player[91]);
     Console.WriteLine("Adjustable duration="+d.DurationSupported+" 3->Y time="+ButtonModes.Seconds(p.Player[32])+"s");
     Console.WriteLine("Port "+d.PortName+", profile matches studio defaults="+(p.Encode()==new Profile().Encode()));
     Console.WriteLine(Diagnostics.Run(d));
     Console.WriteLine("State "+String.Join(",",d.Axes()));
    }
    return 0;
   }
   if(args[0]!="--render"&&args[0]!="--test")return 2;
   VerifyProof();VerifyKeyRamp();VerifyAdaptive();VerifyManual();
   var w=new Studio();w.cfg=new Profile();w.Width=1160;w.Height=842;
   if(args[0]=="--render"){w.keyboards=KeyboardInventory.Scan();w.PaintKeyboard();}
   var frame=(FrameworkElement)w.Content;
   var c=new Profile();Must(c.Encode()==Profile.Parse(c.Encode()).Encode(),"profile round-trip");
   var keys=new bool[135];var travel=new int[4];
   for(int i=0;i<=40;i++){
    travel[0]=i;
    var a=Pad.Evaluate(c.V,c.Player,keys,travel,false,false);
    Must(a[5]==512-(int)Math.Round(i*512.0/40),"W "+i);
   }
   Must(c.V[12]==1,"1ms");
   foreach(int i in new[]{0,1,2,3,5,6,7,8,9}){
    if(i==0)w.cfg=ManualLinear.Fallback();else if(i==1)w.cfg=new Profile();
    w.cfg.V[20]=i==6?50:0;
    if(i==6||i==8){w.cfg.SelectMode(6);w.cfg.Player[1]=18;new byte[]{38,6,15,26}.CopyTo(w.cfg.Observer,0);}
    else if(w.cfg.SignedRc){w.cfg.SelectMode(2);Array.Clear(w.cfg.Observer,0,4);}
    w.ShowPage(i==6||i==8?0:i==7?6:i==9?7:i);
    if(i==7){w.ShowPerf(new long[14],null,1);w.ShowPerf(new long[]{510,510,500,0,0,0,0,510,60,1020,4,512,512,2},new[]{100,0},1);Must(w.csv.Count==2,"performance CSV");}
    frame.Measure(new Size(1160,874));frame.Arrange(new Rect(0,0,1160,874));frame.UpdateLayout();
    if(i==8){w.scroller.ScrollToBottom();frame.UpdateLayout();}
    if(i==0&&args[0]=="--render"){w.scroller.ScrollToVerticalOffset(510);frame.UpdateLayout();var shot=new RenderTargetBitmap(1160,874,96,96,PixelFormats.Pbgra32);shot.Render(frame);var outPng=new PngBitmapEncoder();outPng.Frames.Add(BitmapFrame.Create(shot));using(var f=File.Create("studio-steady.png"))outPng.Save(f);w.scroller.ScrollToTop();frame.UpdateLayout();}
    if(args[0]=="--render"){
     var img=new RenderTargetBitmap(1160,874,96,96,PixelFormats.Pbgra32);img.Render(frame);
     var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(img));
     using(var f=File.Create("studio-"+i+".png"))enc.Save(f);
    }
   }
   w.cfg.Player[0]=2;w.ShowPage(3);
   for(int i=0;i<200;i++)w.CollectTrace(i,i%2,0);
   w.TraceMouse(201);
   Must(w.traceRaw.Points.Count==160&&w.traceResult.Points.Count==160&&w.traceB.Any(v=>v>512),"live trace");
   w.ClearTest();
   w.cfg.Player[0]=0;w.ShowPage(3);VerifyMapping(w);
   VerifyTimedY(w);
   w.ShowPage(0);
   w.SetSpeed(1270);Must(w.cfg.V[1]==1270,"preset high");w.SetSpeed(170);Must(w.cfg.V[1]==170,"preset normal");
   w.ShowPage(2);
   w.calMask=2;w.cfg.V[3]=38;
   var previous=new Profile();previous.V[2]=35;previous.Player[8]=23;w.MergeCalibration(previous);
   Must(w.cfg.V[3]==38&&w.cfg.V[2]==35&&w.cfg.Player[8]==23,"single calibration merge");
   w.cfg=new Profile();w.ClearDirty();w.ShowPage(3);
   w.Press(9,true);w.Press(21,true);w.Press(9,false);w.TestFrame();
   Must(w.held[21]&&!w.held[9],"F/R overlap");
   w.Press(21,false);w.Press(129,true);w.Press(129,false);Must(w.lt,"LT latch");
   w.Press(41,true);Must(!w.lt,"reset");
   w.ClearTest();VerifyModes(w);
   w.ClearTest();VerifyController(w,args[0]=="--render");VerifyRelease(w,args[0]=="--render");VerifyCalibrationUI(w);VerifyCalibrationProgress(w);VerifyIrok(w);VerifyTurns(w,args[0]=="--render");w.clock.Stop();w.ClearDirty();w.Close();
   Console.WriteLine("PASS UI pages, 41 travel levels, profile, F/R, toggle, reset");
   return 0;
  }
 }
}
