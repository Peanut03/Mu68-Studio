using System;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
namespace Mu68Calibration {
 sealed partial class HardwareInfo {
  internal string Product,Revision,Serial,Port,Controller,Status;
  internal bool Online;
  internal string[] Ports=new string[0];
  [StructLayout(LayoutKind.Sequential)]struct Key{public Guid fmt;public uint pid;}
  [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]static extern uint CM_Locate_DevNodeW(out uint node,string id,uint flags);
  [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]static extern uint CM_Get_DevNode_PropertyW(uint node,ref Key key,out uint type,byte[] data,ref uint size,uint flags);
  static string BusName(string id){
   uint node,type,size=1024;var buffer=new byte[size];
   var key=new Key{fmt=new Guid("540B947E-8B40-45BC-A8A2-6A0B894CBDA2"),pid=4};
   if(CM_Locate_DevNodeW(out node,id,0)!=0||CM_Get_DevNode_PropertyW(node,ref key,out type,buffer,ref size,0)!=0||type!=18)return null;
   return Encoding.Unicode.GetString(buffer,0,(int)size).TrimEnd('\0');
  }
  internal static HardwareInfo Read(){
   var h=new HardwareInfo();int boards=0;string boardId=null;
   var registered=Remembered();
   using(var q=new ManagementObjectSearcher(@"SELECT DeviceID,Service,Name,HardwareID,ConfigManagerErrorCode FROM Win32_PnPEntity WHERE DeviceID LIKE 'USB\\VID_%' AND Present=TRUE"))
   using(var devices=q.Get()){
    foreach(ManagementObject d in devices)using(d){
     string id=(d["DeviceID"] as string??"").ToUpperInvariant();
     if(Matches(id,registered)){
      boards++;boardId=id;Lookup(id,out h.Pair,out h.Serial);h.Product=BusName(id);
      var rev=Regex.Match(string.Join(" ",d["HardwareID"] as string[]??new string[0]),@"REV_([0-9A-Fa-f]{4})");
      if(rev.Success)h.Revision=rev.Groups[1].Value;
      h.Online=Convert.ToUInt32(d["ConfigManagerErrorCode"])==0;
     }
     var mi=Regex.Match(id,@"^USB\\VID_[0-9A-F]{4}&PID_[0-9A-F]{4}&(MI_[0-9A-F]{2})\\");
     if(!mi.Success||!Matches(ParentId(id),registered))continue;
     var label=mi.Groups[1].Value+"   ·   "+d["Service"];
     if(Convert.ToUInt32(d["ConfigManagerErrorCode"])!=0)label+="   ·   异常";
     var port=Regex.Match(d["Name"] as string??"",@"\((COM[0-9]+)\)");
     if(port.Success)h.Port=port.Groups[1].Value+"   ·   "+label;
     if((d["Service"] as string??"").StartsWith("xusb",StringComparison.OrdinalIgnoreCase))h.Controller=label;
    }
   }
   if(boards!=1)return new HardwareInfo{Ports=Device.AvailablePorts(),Status=boards==0?"未检测到转换器，可离线生成固件":"多块设备在线，请单独连接以读取描述符"};
   h.Ports=Device.AvailablePorts();
   h.Status=!h.Online?"设备状态异常":h.Controller==null||h.Port==null?"部分接口未就绪":"已识别转换器";
   if(h.Online)h.ReadUsb(boardId);
   return h;
  }
 }
}
