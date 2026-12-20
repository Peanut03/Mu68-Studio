using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Threading.Tasks;
using Microsoft.Win32;
namespace Mu68Calibration {
 sealed partial class Studio {
  UsbOptions hw=new UsbOptions();
  StackPanel hardwareActions;
  string hwMessage,hwPort,hwBaseline=new UsbOptions().Id;
  int hwGeneration;
  bool hwEdited,hwPending;
  static TextBlock HwField(Panel group,string label){
   var row=GridCols(group,108,0);row.Margin=M(0,5,0,5);
   T(At(row,0),label,13,Muted);return T(At(row,1),"—",14,Ink,true);
  }
  static TextBox HwInput(Panel group,string initial){
   return Add(group,new TextBox{Text=initial,Padding=M(9,7,9,7),Foreground=Ink,FontSize=15,Margin=M(0,5,0,3),BorderBrush=Line,MinHeight=36,VerticalContentAlignment=VerticalAlignment.Center});
  }
  static StackPanel HwColumn(Grid grid,int col,string label){
   var group=At(grid,col);T(group,label,13,Muted).Margin=M(0,0,0,4);return group;
  }
  static string HwRate(int value){return (1<<value)+" ms";}
  void HardwarePage(HardwareInfo snapshot=null){
   int generation=++hwGeneration;
   var head=GridCols(body,0,-1,-1);
   T(At(head,0),"设备管理",25,Ink,true);
   var portPanel=At(head,1,true);portPanel.Margin=M(0,0,14);
   T(portPanel,"下次连接",13,Muted).Margin=M(0,0,9);
   var ports=Choose(portPanel,new[]{hwPort??"自动选择"},0,i=>{},130);ports.IsEnabled=false;
   ports.ToolTip="仅选择 Studio 下次连接的串口，不更改 Windows 的端口号。";
   B(At(head,2),"刷新设备",()=>ShowPage(4));
   var info=Card(body,9);var title=GridCols(info,0,-1);
   T(At(title,0),"当前 USB 设备",16,Ink,true);
   var state=T(At(title,1),"正在读取…",13,Muted,true);
   var fields=GridCols(info,0,20,0);fields.Margin=M(0,5);
   var a=At(fields,0);var b=At(fields,2);
   var prod=HwField(a,"产品名称");var makerRead=HwField(a,"厂商名称");
   var vid=HwField(a,"VID / PID");var serial=HwField(a,"USB 序列号");
   var rev=HwField(b,"设备修订号");var pad=HwField(b,"手柄接口");var port=HwField(b,"Studio 串口");var powerRead=HwField(b,"供电声明");
   var timing=T(info,"",12,Muted);timing.Margin=M(0,6,0,0);
   var editor=Card(body,10);var top=GridCols(editor,0,-1);
   T(At(top,0),"编辑固件副本",16,Ink,true);
   var tag=T(At(top,1),"",13,Teal,true);
   var classes=GridCols(editor,0,12,0,12,0,12,215);classes.Margin=M(0,8);
   var cls=HwInput(HwColumn(classes,0,"设备类别"),hw.DeviceClass);
   var sub=HwInput(HwColumn(classes,2,"子类别"),hw.SubClass);
   var protocol=HwInput(HwColumn(classes,4,"设备协议"),hw.Protocol);
   cls.CharacterCasing=sub.CharacterCasing=protocol.CharacterCasing=CharacterCasing.Upper;
   var presets=Stack(HwColumn(classes,6,"快速填入  ·  十六进制"),true);presets.Margin=M(0,5);
   var classHint=T(editor,"",12,Gold);
   var inputs=GridCols(editor,0,16,247);inputs.Margin=M(0,8);
   var name=HwInput(HwColumn(inputs,0,"产品名称  ·  最多 31 位"),hw.Name);
   var maker=HwInput(HwColumn(inputs,2,"厂商名称  ·  最多 11 位"),hw.Maker);
   var ids=GridCols(editor,0,16,0,16,0);ids.Margin=M(0,6);
   var vendor=HwInput(HwColumn(ids,0,"VID  ·  十六进制"),hw.Vid);
   var product=HwInput(HwColumn(ids,2,"PID  ·  十六进制"),hw.Pid);
   vendor.CharacterCasing=product.CharacterCasing=CharacterCasing.Upper;
   var version=HwInput(HwColumn(ids,4,"USB 修订号  ·  四位数字"),hw.Revision);
   var config=GridCols(editor,0,16,196,16,152);config.Margin=M(0,7);
   var layout=Choose(HwColumn(config,0,"手柄 / 串口布局"),new[]{"手柄 MI_00    /    串口 MI_01","手柄 MI_02    /    串口 MI_00"},hw.Legacy?1:0,i=>{});
   var supply=Choose(HwColumn(config,2,"USB 供电声明"),new[]{"自供电","总线供电"},hw.SelfPowered?0:1,i=>{});
   var current=HwInput(HwColumn(config,4,"总线取电上限 (mA)"),hw.Current);current.Margin=M();
   var rates=GridCols(editor,0,16,0,16,0);rates.Margin=M(0,12,0,0);
   var choices=new[]{"1 ms  ·  1000 Hz","2 ms  ·  500 Hz","4 ms  ·  250 Hz","8 ms  ·  125 Hz","16 ms  ·  62.5 Hz"};
   var input=Choose(HwColumn(rates,0,"手柄输入  IN"),choices,hw.Input,i=>{});
   var output=Choose(HwColumn(rates,2,"手柄反馈  OUT"),choices,hw.Output,i=>{});
   var notify=Choose(HwColumn(rates,4,"串口状态通知"),new[]{"原版  ·  高速 2 / 全速 16 ms","1 ms","2 ms","4 ms","8 ms","16 ms"},hw.Notify,i=>{});
   var validation=T(editor,"",13,Muted);validation.Margin=M(0,10,0,0);
   var actions=hardwareActions;
   HardwareInfo active=null;bool filling=false;
   Action validate=null;
   Action<UsbOptions,bool> fill=(o,fromDevice)=>{
    filling=true;
    try{
     hw=o.Copy();name.Text=hw.Name;maker.Text=hw.Maker;version.Text=hw.Revision;vendor.Text=hw.Vid;product.Text=hw.Pid;
     cls.Text=hw.DeviceClass;sub.Text=hw.SubClass;protocol.Text=hw.Protocol;
     layout.SelectedIndex=hw.Legacy?1:0;supply.SelectedIndex=hw.SelfPowered?0:1;current.Text=hw.Current;
     input.SelectedIndex=hw.Input;output.SelectedIndex=hw.Output;notify.SelectedIndex=hw.Notify;
    }finally{filling=false;}
    hwEdited=!fromDevice;hwMessage=null;if(fromDevice)hwBaseline=hw.Id;
    validate();
   };
   var use=B(actions,"填入设备值",()=>{if(active!=null&&active.Values!=null){fill(active.Values,true);Note("已填入设备描述符。");}});
   use.IsEnabled=false;
   B(actions,"恢复模板",()=>{fill(new UsbOptions{Legacy=hw.Legacy,Revision=hw.Legacy?"0380":"0381"},false);Note("已恢复所选接口布局的出厂模板值。");});
   B(actions,"载入 HEX",()=>{
    var picker=new OpenFileDialog{Filter="Studio 固件|*.hex",Title="读取项目 HEX 中的可编辑字段"};
    if(picker.ShowDialog(this)!=true)return;
    var o=HardwareImage.Load(picker.FileName);
    if(hwPending&&!Ask("用文件中的 USB 设置替换当前草稿？"))return;
    fill(o,false);Note("已从已校验的 HEX 载入字段，未写入设备。");
   });
   var generate=B(actions,"生成并校验固件",()=>SaveHardware(active,ports),Teal,White);
   validate=()=>{
    hwPending=hw.Id!=hwBaseline;
    var error=hw.Error();generate.IsEnabled=error==null;
    tag.Text="Teensy 4.1   /   4.2.0   /   "+hw.Layout;
    classHint.Text=hw.ClassCode==UsbOptions.StandardClass?"EF/02/01   ·   原版复合设备，串口使用接口关联描述符。":
     (hw.ClassCode=="00/00/00"?"00/00/00   ·   由各接口声明类别。":"自定义设备类别。")+"Windows 可能无法加载串口或手柄驱动，请保留原版固件。";
    classHint.Foreground=hw.ClassCode==UsbOptions.StandardClass?Muted:Gold;
    bool changed=active!=null&&active.Values!=null&&active.Values.Legacy!=hw.Legacy;
    bool extra=active!=null&&active.Values!=null&&(active.Values.Current!=hw.Current||active.Values.SelfPowered!=hw.SelfPowered);
    validation.Text=error??(changed?"切换布局可能改变 COM 号。烧录后请切回自动选择并刷新。":extra?"供电声明须匹配实际接线和耗电，不会提高供电能力。":"名称 "+hw.Name.Length+"/31    ·    厂商 "+hw.Maker.Length+"/11    ·    轮询是请求间隔，实际速率由主机和固件决定。");
    validation.Foreground=error!=null||changed||extra?Gold:Muted;
    if(error==null&&hw.Custom){
     validation.Text="自定义编号 "+hw.Pair+"   ·   仅限有权使用的编号。Windows 可能重新分配串口并匹配其他驱动。";
     validation.Foreground=Gold;
    }
   };
   Action update=()=>{
    if(filling)return;
    hwEdited=true;hwMessage=null;hw.Name=name.Text;hw.Maker=maker.Text;hw.Revision=version.Text;
    hw.Vid=vendor.Text.ToUpperInvariant();hw.Pid=product.Text.ToUpperInvariant();
    hw.DeviceClass=cls.Text;hw.SubClass=sub.Text;hw.Protocol=protocol.Text;
    hw.SelfPowered=supply.SelectedIndex==0;hw.Current=current.Text;
    hw.Input=input.SelectedIndex;hw.Output=output.SelectedIndex;hw.Notify=notify.SelectedIndex;
    if(hw.Legacy!=(layout.SelectedIndex==1)){
     hw.Legacy=layout.SelectedIndex==1;
     if(hw.Revision==(hw.Legacy?"0381":"0380"))version.Text=hw.Legacy?"0380":"0381";
    }
    validate();Note("正在编辑固件副本，板上程序和键鼠配置保持不变。");
   };
   Action<string> setCode=code=>{
    var parts=code.Split('/');filling=true;
    try{cls.Text=parts[0];sub.Text=parts[1];protocol.Text=parts[2];}finally{filling=false;}
    update();
   };
   B(presets,"EF/02/01",()=>setCode(UsbOptions.StandardClass),Tint,Blue);
   B(presets,"00/00/00",()=>setCode("00/00/00"),Tint,Blue);
   foreach(var box in new[]{name,maker,version,current,vendor,product,cls,sub,protocol})box.TextChanged+=(o,e)=>update();
   foreach(var list in new[]{layout,supply,input,output,notify})list.SelectionChanged+=(o,e)=>update();
   validate();
   Hint(body,"生成 HEX 后需用外部工具烧录。按实际接线填写供电声明。接口切换可能改变 COM 号，厂商名不改变 VID 或认证。");
   Note(hwMessage??"设备信息公开可读。配置与监测需加密连接。配对 HEX 含密钥，请勿分享。");
   Action<HardwareInfo> show=h=>{
    if(disposed||generation!=hwGeneration||page!=4)return;
    active=h;state.Text=h.Status;state.Foreground=h.Online?Teal:Gold;
    var items=new System.Collections.Generic.List<string>{"自动选择"};items.AddRange(h.Ports);
    if(hwPort!=null&&!items.Contains(hwPort))items.Add(hwPort);
    ports.ItemsSource=items;ports.SelectedIndex=hwPort==null?0:items.IndexOf(hwPort);ports.IsEnabled=items.Count>1;
    ports.SelectionChanged+=(sender,e)=>{if(ports.SelectedIndex<0)return;hwPort=ports.SelectedIndex==0?null:(string)ports.SelectedItem;Note("本窗口下次连接将使用"+(hwPort??"自动选择")+"，不更改 Windows 端口号。");};
    prod.Text=h.Product??"—";vid.Text=h.Pair==null?"—":h.Pair.Replace(":"," / ");serial.Text=h.Serial??"—";
    rev.Text=h.Revision??"—";pad.Text=h.Controller??"—";port.Text=h.Port??"—";
    if(h.ReadClassCode!=null)state.Text+="    ·    设备类别 "+h.ReadClassCode;
    var o=h.Values;use.IsEnabled=h.Online&&o!=null;
    if(o!=null){
     makerRead.Text=o.Maker;powerRead.Text=(o.SelfPowered?"自供电":"总线供电")+"   ·   "+o.Current+" mA";
     timing.Text=h.Detail+"    /    手柄输入 "+HwRate(o.Input)+"    ·    反馈 "+HwRate(o.Output)+"    ·    串口通知 "+(o.Notify==0?"高速 2 ms / 全速 16 ms":HwRate(o.Notify-1));
     if(!hwEdited)fill(o,true);
    }else{
     timing.Text=h.Online?"扩展描述符不可用，编辑区保留模板或草稿。"+h.Detail:"编辑区显示模板或本地草稿。";
    }
    validate();
   };
   if(snapshot==null)ReadHardware(show);else show(snapshot);
  }
  async void ReadHardware(Action<HardwareInfo> show){
   HardwareInfo h;
   try{h=await Task.Run(()=>HardwareInfo.Read());}
   catch(Exception ex){h=new HardwareInfo{Status="读取失败 · "+ex.Message};}
   if(!Dispatcher.HasShutdownStarted)await Dispatcher.InvokeAsync(new Action(()=>show(h)));
  }
  void SaveHardware(HardwareInfo active,ComboBox ports){
   if(hw.Custom){
    if(active==null||!active.Online||active.Serial==null){Note("请先单独连接目标 Teensy 并刷新，Studio 需要序列号来关联新编号。",true);return;}
    if(HardwareInfo.Conflict(hw.Pair,active.Serial)){Note("另一台在线设备正在使用这组编号，请选择独立的设备编号。",true);return;}
    if(!Ask("确认你有权使用 "+hw.Pair+"，并在本机将它与板子 "+active.Serial+" 关联？\n这会生成固件文件。更改编号可能影响驱动或串口，无法获得厂商认证。"))return;
   }
   var dialog=new SaveFileDialog{FileName="Teensy41-"+hw.Layout+"-"+hw.Revision+"-"+hw.ClassCode.Replace("/","")+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".hex",DefaultExt=".hex",Filter="Teensy 4.1 固件|*.hex",Title="保存新固件，请使用新的文件名"};
   if(dialog.ShowDialog(this)!=true)return;
   if(File.Exists(dialog.FileName)){Note("已保留原文件，请换一个新文件名。",true);return;}
   if(hw.Custom){
    var live=HardwareInfo.Read();
    if(!live.Online||live.Serial!=active.Serial||HardwareInfo.Conflict(hw.Pair,live.Serial)){Note("设备连接有变化，请刷新后重试。",true);return;}
   }
   if(!Ask("为当前 Windows 账户生成配对固件？文件含板端密钥，请勿共享或放在公共目录。生成不会写入板子。"))return;
   HardwareImage.SavePersonal(dialog.FileName,hw);
   if(hw.Custom){
    try{HardwareInfo.Remember(hw,active.Serial);}
    catch(Exception ex){Note("HEX 已生成，但无法保存本机关联。请先不要烧录。"+ex.Message,true);return;}
   }
   if(active!=null&&(hw.Pair!=active.Pair||(active.Values!=null&&hw.Legacy!=active.Values.Legacy))){
    hwPort=null;ports.SelectedIndex=0;
   }
   hwBaseline=hw.Id;hwPending=false;hwMessage="已校验并另存，未烧录。"+dialog.FileName;Note(hwMessage);
  }
 }
}
