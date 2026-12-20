using System;
using System.IO;
using System.Text;
using System.Management;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Linq;
namespace Mu68Calibration {
 sealed partial class HardwareInfo {
  internal string Pair;
  const string DefaultPair="16C0:0487";
  static readonly string PairFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Mu68 Studio","devices.txt");
  static HashSet<string> Remembered(){
   var r=new HashSet<string>(StringComparer.Ordinal);
   if(File.Exists(PairFile))foreach(string s in File.ReadLines(PairFile)){
    if(Regex.IsMatch(s,@"\A[0-9A-F]{4}:[0-9A-F]{4}/[0-9]{1,10}\z"))r.Add(s);
   }
   return r;
  }
  internal static void Remember(UsbOptions opt,string serial){
   if(!opt.Custom||opt.Error()!=null||!Regex.IsMatch(serial??"",@"\A[0-9]{1,10}\z"))throw new InvalidDataException("无法关联当前板子。");
   string record=opt.Pair+"/"+serial;
   if(Remembered().Contains(record))return;
   Directory.CreateDirectory(Path.GetDirectoryName(PairFile));
   File.AppendAllText(PairFile,record+Environment.NewLine,Encoding.ASCII);
   if(!Remembered().Contains(record))throw new IOException("未能记录设备关联。");
  }
  static string Lookup(string id,out string pair,out string serial){
   var m=Regex.Match((id??"").ToUpperInvariant(),@"\AUSB\\VID_([0-9A-F]{4})&PID_([0-9A-F]{4})\\([0-9]{1,10})\z");
   pair=m.Groups[1].Value+":"+m.Groups[2].Value;serial=m.Groups[3].Value;
   return m.Success?pair+"/"+serial:null;
  }
  internal static bool Matches(string id,HashSet<string> records){
   string pair,serial;string key=Lookup(id,out pair,out serial);
   return key!=null&&(pair==DefaultPair||records.Contains(key));
  }
  static string ParentId(string child){
   uint n,p;var name=new StringBuilder(512);
   if(CM_Locate_DevNodeW(out n,child,0)!=0||CM_Get_Parent(out p,n,0)!=0||CM_Get_Device_IDW(p,name,512,0)!=0)return "";
   return name.ToString().ToUpperInvariant();
  }
  internal static bool CustomPort(string id){
   if(!Regex.IsMatch(id,@"\AUSB\\VID_[0-9A-F]{4}&PID_[0-9A-F]{4}&MI_0[01]\\",RegexOptions.IgnoreCase))return false;
   var registered=Remembered();if(registered.Count==0)return false;
   string parent=ParentId(id);
   return Matches(parent,registered)&&id.StartsWith(parent.Split('\\')[0]+"\\"+parent.Split('\\')[1]+"&",StringComparison.OrdinalIgnoreCase);
  }
  internal static bool Conflict(string pair,string serial){
   string filter="USB\\\\VID_"+pair.Substring(0,4)+"&PID_"+pair.Substring(5)+"%";
   using(var q=new ManagementObjectSearcher("SELECT DeviceID FROM Win32_PnPEntity WHERE DeviceID LIKE '"+filter+"' AND Present=TRUE"))
   using(var rows=q.Get())foreach(ManagementObject row in rows)using(row){
    var id=(string)row["DeviceID"];
    if(id.IndexOf("&MI_",StringComparison.OrdinalIgnoreCase)>=0||id.IndexOf("&IG_",StringComparison.OrdinalIgnoreCase)>=0)continue;
    if(!id.EndsWith("\\"+serial,StringComparison.OrdinalIgnoreCase))return true;
   }
   return false;
  }
 }
}
