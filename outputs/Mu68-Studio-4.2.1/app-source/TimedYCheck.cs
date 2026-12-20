using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Mu68Calibration {
 sealed partial class Studio {
  static void VerifyTimedY(Studio w){
   var old=w.cfg;w.cfg=new Profile();var p=w.cfg;
   Must(p.RequiresDuration&&p.Player[32]==111&&p.Player[30]==4&&p.Player[31]==4&&p.Player[91]==0,"3 default 0.8s");
   var k=new bool[135];var l=new ButtonLatches();
   Action<int,bool,long> edge=(id,down,now)=>{k[id]=down;l.Update(p.Player,k,false,now);};
   Func<long,int> bits=now=>Pad.Evaluate(p.V,p.Player,k,new int[4],l.Output(now))[0];
   for(int t=1;t<=150;t++){
    p.Player[32]=ButtonModes.TimedCode(t);l.Clear();
    var encoded=Profile.Parse(p.Encode());
    Must(encoded.RequiresTimedY&&encoded.RequiresDuration==(t!=15)&&ButtonModes.Tenths(encoded.Player[32])==t,"timer profile "+t);
    edge(32,true,10);edge(32,false,11);
    Must(bits(10+t*100-1)==8&&bits(10+t*100)==0,"timer boundary "+t);
   }
   p.Player[32]=47;l.Clear();Must(p.RequiresTimedY&&!p.RequiresDuration,"legacy fixed 1.5");
   edge(32,true,100);edge(32,false,101);
   Must(bits(101)==8&&bits(1599)==8&&bits(1600)==0,"1ms tap holds until 1500ms");
   edge(32,true,2000);edge(32,true,2200);
   Must(bits(3499)==8&&bits(3500)==0&&bits(4200)==0,"repeat suppressed");
   edge(32,false,4250);edge(32,true,4300);edge(32,false,4350);
   edge(32,true,5500);edge(32,false,5560);
   Must(bits(5800)==8&&bits(6999)==8&&bits(7000)==0,"new press restarts Y");
   edge(30,true,7100);edge(32,true,7150);edge(32,false,7200);edge(30,false,7400);
   Must(bits(7400)==8,"ordinary Y release does not break timer");
   edge(31,true,8600);Must(bits(8650)==8,"ordinary Y held after expiry");edge(31,false,8700);
   Must(bits(8700)==0,"Y last release");
   p.Player[8]=ButtonModes.Encode(4,true);edge(8,true,9000);edge(8,false,9010);edge(32,true,9100);edge(32,false,9200);
   Must(bits(10600)==8,"timed Y leaves toggle on");edge(8,true,10610);edge(8,false,10620);Must(bits(10620)==0,"independent toggle");
   edge(32,true,11000);edge(41,true,11010);edge(41,false,11020);Must(bits(11020)==0,"Esc cancels timer");
   edge(32,false,11100);edge(32,true,11200);l.Update(p.Player,k,true,11250);Must(bits(11250)==0,"device disconnect cancel");
   p.Player[8]=0;p.Player[32]=4;
   var legacy=p.Encode();w.ShowPage(1);
   Func<string,ComboBox> field=tag=>ControlsOf<ComboBox>(w.body).Single(c=>tag.Equals(c.Tag));
   var mode=field("mode-32");var target=field("target-32");
   Must(!p.RequiresTimedY&&mode.SelectedIndex==0&&mode.Items.Count==3&&field("mode-31").Items.Count==2,"legacy 3 stays hold");
   mode.SelectedIndex=2;Must(p.RequiresTimedY&&Profile.Parse(p.Encode()).Player[32]==111,"Y timer UI");
   target.SelectedIndex=3;Must(mode.Items.Count==2&&p.Player[32]==3,"changing target clears timer");
   target.SelectedIndex=4;Must(p.Encode()==legacy,"round trip hold");
   ControlsOf<Button>(w.body).Single(b=>"undo-32".Equals(b.Tag)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Must(p.Player[32]==111&&mode.SelectedIndex==2,"3 restore");
   var input=ControlsOf<TextBox>(w.body).Single(c=>"duration-seconds".Equals(c.Tag));
   Action<string> click=name=>ControlsOf<Button>(w.body).Single(c=>name.Equals(c.Tag)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Must(input.Text=="0.8","default seconds");
   input.Text="0.1";Must(p.Player[32]==104&&mode.SelectedIndex==2,"0.1 typing");
   click("duration-increase");Must(input.Text=="0.2"&&p.Player[32]==105,"up");
   input.Text="15";Must(p.Player[32]==253,"maximum");
   click("duration-decrease");Must(input.Text=="14.9"&&p.Player[32]==252,"down");
   input.Text="1.5";Must(p.Player[32]==47&&!p.RequiresDuration,"fixed timing");
   foreach(string invalid in new[]{"0.0","15.1","1.25","-0.2","","NaN","1e1"}){
    input.Text=invalid;Must(w.durationInvalid&&!w.export.IsEnabled&&p.Player[32]==47,"invalid duration "+invalid);
   }
   input.Text="2,3";Must(!w.durationInvalid&&p.Player[32]==126&&w.export.IsEnabled,"comma");
   click("duration-default");Must(p.Player[32]==111&&input.Text=="0.8","restore 0.8");
   input.Text="2.7";Must(p.Player[32]==130&&mode.Text.Contains("2.7"),"duration in dropdown");
   foreach(var map in new[]{p.Player,p.Observer}){
    int pos=map==p.Player?31:32;byte prior=map[pos];map[pos]=47;
    bool denied=false;try{p.Encode();}catch(InvalidDataException){denied=true;}map[pos]=prior;
    Must(denied,"timed output outside player 3");
   }
   w.ShowPage(3);w.testing=true;w.ClearTest();
   w.KeyboardReport(0x51,0,0x63);w.KeyboardReport(0x51,1,0x63);Must(w.controller.Bits==0,"numpad excluded");
   w.KeyboardReport(4,0,0x33);w.KeyboardReport(4,1,0x33);
   Must(w.controller.Bits==8&&w.readings.recent.Text.Contains("2.7"),"custom timer preview");
   w.ClearTest();w.ShowButtons();Must(w.controller.Bits==0,"clear preview");
   w.testing=false;w.cfg=old;w.ClearDirty();
   Console.WriteLine("PASS 150 durations, 0.8s default, old 1.5s, editor, repeats, restart, Y overlap, reset, device, UI");
  }
 }
}
