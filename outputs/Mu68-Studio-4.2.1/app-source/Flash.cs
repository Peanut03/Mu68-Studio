using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Management;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace Mu68Calibration {
 static partial class HardwareImage {
  internal static byte[] Standalone(Profile p){
   const int size=94208,slot=7676;
   byte[] src,raw,check;
   using(var stream=typeof(HardwareImage).Assembly.GetManifestResourceStream("Standalone.hex"))
   using(var ms=new MemoryStream()){stream.CopyTo(ms);src=ms.ToArray();}
   Records(src,null,out raw,size);
   Require(Digest(raw)=="0970BA2B3551A779BB864FEE5A602570C35498A633E55F35EEE962F8C5F84BA8");
   Require(Encoding.ASCII.GetString(raw,slot,8)=="MU38CFG<"&&raw.Skip(slot+8).Take(792).All(x=>x==0));
   byte[] data=Encoding.ASCII.GetBytes(" "+p.EncodeBase());
   Require(data.Length<789&&p.Ramp>=0&&p.Ramp<=2);
   raw[slot+8]=(byte)'P';raw[slot+9]=(byte)p.Ramp;data.CopyTo(raw,slot+10);
   byte[] output=Records(src,raw,out check,size);
   Records(output,null,out check,size);
   Require(check.SequenceEqual(raw));
   Require(Profile.Parse(Encoding.ASCII.GetString(check,slot+11,data.Length-1)).EncodeBase()==p.EncodeBase());
   return output;
  }
  internal static UsbOptions PairedOptions(){
   return new UsbOptions{DeviceClass="00",SubClass="00",Protocol="00",Maker="Microsoft"};
  }
  internal static void Recovery(string path){
   var key=AccountKey.Read(false);Array.Clear(key,0,key.Length);
   SavePersonal(path,PairedOptions());
   Require(Load(path).Id==PairedOptions().Id);
  }
 }
 static class BoardFlash {
  internal static string Root {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Mu68 Studio","firmware-420");}}
  internal static string Loader(){
   var dir=new DirectoryInfo(Path.GetDirectoryName(typeof(BoardFlash).Assembly.Location));
   for(int i=0;dir!=null&&i<4;i++,dir=dir.Parent){
    var path=Path.Combine(dir.FullName,@"work\pjrc-cli\teensy_loader_cli.exe");
    if(File.Exists(path)&&HardwareImage.Digest(File.ReadAllBytes(path))=="0EAD7F2484283841036252F2A7A0267EEE0518623C2A24D1B728C81DC2E7D658")return path;
   }
   throw new IOException("未找到已核验的 Teensy Loader，请从原项目目录运行。");
  }
  static bool Present(){
   int count=0;bool ok=false;
   using(var q=new ManagementObjectSearcher("SELECT PNPDeviceID FROM Win32_PnPEntity WHERE ConfigManagerErrorCode=0 AND PNPDeviceID LIKE 'USB%VID_16C0&PID_0478%'"))
   using(var found=q.Get())foreach(ManagementObject dev in found)using(dev){
    var id=(string)dev["PNPDeviceID"];
    if(!id.StartsWith(@"USB\VID_16C0&PID_0478\",StringComparison.OrdinalIgnoreCase))continue;
    count++;ok=id.Equals(@"USB\VID_16C0&PID_0478\0015399D",StringComparison.OrdinalIgnoreCase);
   }
   if(count>1||count==1&&!ok)throw new IOException("检测到其他烧录设备。请只连接原配 Teensy 4.1。");
   return count==1;
  }
  internal static void Write(string path,string hash){
   var loader=Loader();
   var timer=Stopwatch.StartNew();
   while(!Present()){
    if(timer.ElapsedMilliseconds>60000)throw new IOException("未检测到原板进入烧录模式，未写入。可重新点击烧录。");
    Thread.Sleep(350);
   }
   if(HardwareImage.Digest(File.ReadAllBytes(path))!=hash||!Present())throw new IOException("设备或文件变化，已停止。");
   var info=new ProcessStartInfo(loader,"--mcu=TEENSY41 -v \""+path+"\""){CreateNoWindow=true,UseShellExecute=false};
   using(var proc=Process.Start(info)){
    proc.WaitForExit();if(proc.ExitCode!=0)throw new IOException("烧录工具报告失败，请保持接线，短按 Program 后重试恢复。");
   }
   Thread.Sleep(3200);
  }
 }
 sealed partial class Studio {
  TextBlock flashStatus;
  void FlashPage(){
   PageTitle(body,"固件切换","Teensy 4.1   ·   13910050   ·   使用实体 Program 键确认。切换前请退出游戏。");
   var first=Card(body);
   Section(first,"无串口手柄版");
   string mode=cfg.SignedRc?"RC "+cfg.RcMs.ToString("+0.0;-0.0;0.0")+" ms":ModeName(cfg);
   T(first,String.Format("{0}   /   {1} DPI   /   右杆 {2:0.00}×   /   W A S D  {3} · {4} · {5} · {6}",mode,cfg.V[0],cfg.V[18]*.01,cfg.V[2],cfg.V[3],cfg.V[4],cfg.V[5]),14,Teal,true);
   T(first,(cfg.Inverse?"反曲线已启用    /    ":"")+String.Format("反死区    左杆 {0:0.0}%    /    右杆 {1:0.0}%",cfg.V[19]*.1,cfg.V[20]*.1),13,Muted);
   Hint(first,"烧录当前编辑值，独立运行时不提供串口。会自动备份配置文件，板上的永久配置不变。离线时请先导入自己的配置，避免使用默认值。");
   var buttons=Stack(first,true);buttons.Margin=M(0,10);
   B(buttons,"烧录当前配置 · 移除串口",()=>StartFlash(false),Teal,White);
   B(buttons,"仅导出无串口 HEX",()=>ExportImage(false));
   var second=Card(body);Section(second,"加密串口版");
   Hint(second,"恢复后使用板上原来的永久配置。需要沿用无串口版参数时，导入其备份再临时应用或保存。个人恢复 HEX 含配对密钥，请勿分享。");
   var tools=Stack(second,true);tools.Margin=M(0,10);
   B(tools,"生成恢复串口 HEX",()=>ExportImage(true),Ink,White);
   B(tools,"直接恢复加密串口",()=>StartFlash(true));
   B(tools,"打开备份目录",()=>{Directory.CreateDirectory(BoardFlash.Root);Process.Start("explorer.exe","\""+BoardFlash.Root+"\"");});
   var state=Card(body);
   flashStatus=T(state,"就绪   ·   先点击烧录，确认后再短按一次 Program。",14,Teal,true);
   Hint(state,"无串口版读取板上已永久保存的输入协议。两种版本使用本机已配对的 USB 参数（16C0:0487，00/00/00）。设备管理页未写入的 USB 改动不会带入。烧录中请勿拔线。");
  }
  void ExportImage(bool restorePort){
   var dlg=new SaveFileDialog{FileName=(restorePort?"Private-Restore-":"Gamepad-")+DateTime.Now.ToString("yyyyMMdd-HHmmss"),DefaultExt=".hex",Filter="Teensy HEX|*.hex"};
   if(dlg.ShowDialog(this)!=true)return;
   if(File.Exists(dlg.FileName))throw new IOException("请使用新的文件名。");
   if(restorePort)HardwareImage.Recovery(dlg.FileName);
   else{
    byte[] bytes=HardwareImage.Standalone(cfg);
    using(var file=new FileStream(dlg.FileName,FileMode.CreateNew,FileAccess.Write))file.Write(bytes,0,bytes.Length);
   }
   flashStatus.Text="已生成并校验   "+dlg.FileName;
  }
  void StartFlash(bool restorePort){
   if(busy||polling||monitorBoard||testing||mu!=null)return;
   BoardFlash.Loader();
   var snapshot=Profile.Parse(cfg.Encode());
   if(!Ask((restorePort?"将覆盖程序，恢复加密串口并使用板上原有永久配置。":"将覆盖程序，使用当前完整编辑值，包括尚未保存的修改。串口将消失。")+
    "\n确认后请在 60 秒内短按一次原板 Program 键。烧录期间不要断电。"))return;
   var folder=Path.Combine(BoardFlash.Root,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
   Directory.CreateDirectory(folder);
   var file=Path.Combine(folder,"editor.mu68");
   File.WriteAllText(file,"MU68-STUDIO-3\n"+snapshot.Encode());
   var path=Path.Combine(folder,restorePort?"private.hex":"gamepad.hex");
   var msg=flashStatus;
   DropDevice();msg.Text="正在校验固件，准备烧录…";
   Run(()=>{
    try{
     if(restorePort)HardwareImage.Recovery(path);
     else{
      var key=AccountKey.Read(false);Array.Clear(key,0,key.Length);
      var data=HardwareImage.Standalone(snapshot);File.WriteAllBytes(path,data);
      if(!File.ReadAllBytes(path).SequenceEqual(data))throw new IOException("固件文件校验失败");
     }
     string hash=HardwareImage.Digest(File.ReadAllBytes(path));
     Dispatcher.Invoke(new Action(()=>msg.Text="请在 60 秒内短按一次 Program。板子进入烧录模式后将自动写入，请勿断电。"));
     BoardFlash.Write(path,hash);
     if(restorePort){using(var probe=new Device()){probe.Read();return "恢复成功，已验证 "+probe.PortName+" 加密读取。点击连接板子即可使用。";}}
     using(var query=new ManagementObjectSearcher("SELECT PNPDeviceID FROM Win32_PnPEntity WHERE ConfigManagerErrorCode=0 AND PNPDeviceID LIKE 'USB%VID_16C0&PID_0487%'"))
     using(var devices=query.Get()){
      var ids=devices.Cast<ManagementObject>().Select(x=>(string)x["PNPDeviceID"]).ToArray();
      if(!ids.Contains(@"USB\VID_16C0&PID_0487\13910050")||ids.Any(x=>x.Contains("&MI_01")))throw new IOException("已写入，尚未确认无串口设备重新上线。");
     }
     return "无串口版烧录成功。配置备份："+file;
    }catch(Exception ex){Dispatcher.Invoke(new Action(()=>msg.Text="未能完成验证："+ex.GetBaseException().Message));throw;}
    finally{if(restorePort&&File.Exists(path))File.Delete(path);}
   },result=>{msg.Text=result;Note(result);});
  }
 }
}