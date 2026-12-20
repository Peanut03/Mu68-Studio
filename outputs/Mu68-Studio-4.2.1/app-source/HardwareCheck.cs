using System;
using System.IO;
using System.Linq;
namespace Mu68Calibration {
 sealed partial class Studio {
  static void VerifyHardwareOptions(){
   foreach(var val in new[]{"0","00","GG","00/00","EF "})Must(new UsbOptions{DeviceClass=val}.Error()!=null,"class validation");
   foreach(bool legacyLayout in new[]{false,true}){
    foreach(var code in new[]{"00/00/00","ef/02/01","FF/AB/12"}){
     var c=code.Split('/');var opt=new UsbOptions{DeviceClass=c[0],SubClass=c[1],Protocol=c[2],Legacy=legacyLayout};
     string path="class-"+opt.Layout+"-"+code.Replace("/","")+".hex";
     HardwareImage.Save(path,opt);Must(HardwareImage.Load(path).Id==opt.Id,"class pair");
    }
   }
   Console.WriteLine("PASS device class and qualifier, 2 layouts, defaults, zero, manual, invalid input");
   foreach(var invalid in new[]{"","123","12345","0000","FFFF","0x2B","01GG"})Must(new UsbOptions{Vid=invalid}.Error()!=null,"VID format");
   Must(new UsbOptions{Pid="AAAZ"}.Error()!=null,"PID format");
   Must(new UsbOptions{Pid="0478"}.Error()!=null,"bootloader");
   var known=new System.Collections.Generic.HashSet<string>{"F00D:00DA/123400"};
   Must(HardwareInfo.Matches(@"USB\VID_F00D&PID_00DA\123400",known)&&
        !HardwareInfo.Matches(@"USB\VID_F00D&PID_00DA\123401",known)&&
        !HardwareInfo.Matches(@"USB\VID_0002&PID_00DA\123400",known),"recognition keyed to board");
   foreach(bool old in new[]{false,true}){
    var opts=new UsbOptions{Vid="f00d",Pid="00da",Legacy=old};
    var raw=HardwareImage.Build(opts);
    Must(raw.Length>0,"custom IDs in memory");
   }
   var bad=new UsbOptions{Maker="123456789012"};
   Must(bad.Error()!=null,"long manufacturer");bad.Maker="  ";Must(bad.Error()!=null,"empty manufacturer");
   bad.Maker="开发";foreach(string value in new[]{"-2","0","1","3","502",""," 100","01","100.0"}){bad.Current=value;Must(bad.Error()!=null,"current "+value);}
   bad.Current="100";bad.Notify=6;Must(bad.Error()!=null,"notify");
   bad.Notify=0;bad.Input=5;Must(bad.Error()!=null,"input");
   var orig=HardwareImage.Load("default.hex");Must(orig.Id==new UsbOptions().Id,"default");
   Must(HardwareImage.Load("test.hex").Name=="Mu68 键鼠转换器","UTF16");
   var legacy=new UsbOptions{Legacy=true,Revision="0380"};
   HardwareImage.Save("legacy.hex",legacy);Must(HardwareImage.Load("legacy.hex").Id==legacy.Id,"legacy");
   for(int layout=0;layout<2;layout++){
    for(int i=0;i<6;i++){
     var v=new UsbOptions{Legacy=layout!=0,SelfPowered=i%2==0,Current=i%2==0?"2":"500",Input=i%5,Output=4-i%5,Notify=i,Name="测试 USB 控制器",Maker="自制手柄",Revision="0402"};
     string file="roundtrip-"+layout+"-"+i+".hex";
     HardwareImage.Save(file,v);Must(HardwareImage.Load(file).Id==v.Id,"round trip");
    }
   }
   var lines=File.ReadAllLines("default.hex");string r=lines[1];var x=Convert.ToByte(r.Substring(9,2),16);
   lines[1]=r.Substring(0,9)+((x+1)&255).ToString("X2")+r.Substring(11);File.WriteAllLines("bad-check.hex",lines);
   int rejected=0;try{HardwareImage.Load("bad-check.hex");}catch(InvalidDataException){rejected++;}
   lines[1]=lines[1].Substring(0,r.Length-2)+((Convert.ToByte(r.Substring(r.Length-2),16)+255)&255).ToString("X2");
   File.WriteAllLines("other.hex",lines);try{HardwareImage.Load("other.hex");}catch(InvalidDataException){rejected++;}
   Must(rejected==2,"modified program");Console.WriteLine("PASS VID/PID, serial binding, both layouts, USB names, power, 12 round trips, corrupt record and modified program");
  }
 }
}
