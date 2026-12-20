using System;
using System.IO;
using System.Globalization;
namespace Mu68Calibration {
 sealed class UsbOptions {
  internal string Name=HardwareImage.Product,Maker="Teensyduino",Revision="0381",Current="100";
  internal string Vid="16C0",Pid="0487";
  internal const string StandardClass="EF/02/01";
  internal string DeviceClass="EF",SubClass="02",Protocol="01";
  internal string ClassCode{get{return (DeviceClass+"/"+SubClass+"/"+Protocol).ToUpperInvariant();}}
  internal void ReadClass(byte[] d,int start){
   DeviceClass=d[start+4].ToString("X2");SubClass=d[start+5].ToString("X2");Protocol=d[start+6].ToString("X2");
  }
  internal string Pair{get{return (Vid+":"+Pid).ToUpperInvariant();}}
  internal bool Custom{get{return Pair!="16C0:0487";}}
  internal bool Legacy,SelfPowered=true;
  // IN and OUT are log2(ms). Zero for CDC means the original mixed-speed defaults.
  internal int Input,Output,Notify;
  internal UsbOptions Copy(){return (UsbOptions)MemberwiseClone();}
  internal string Layout{get{return Legacy?"MI_02":"MI_00";}}
  internal string Id{get{return string.Join("\n",Pair,ClassCode,Name,Maker,Revision,Current,Layout,SelfPowered.ToString(),Input.ToString(),Output.ToString(),Notify.ToString());}}
  internal string Error(){
   var e=HardwareImage.Error(Name,Revision);if(e!=null)return e;
   if(!System.Text.RegularExpressions.Regex.IsMatch(ClassCode,@"\A[0-9A-F]{2}/[0-9A-F]{2}/[0-9A-F]{2}\z"))
    return "设备类别、子类别和协议各需两位十六进制数。";
   if(ClassCode.StartsWith("00/")&&ClassCode!="00/00/00")return "设备类别为 00 时，子类别和协议也必须为 00。";
   if(!System.Text.RegularExpressions.Regex.IsMatch(Pair,@"\A[0-9A-F]{4}:[0-9A-F]{4}\z")||Vid=="0000"||Pair.StartsWith("FFFF:"))
    return "VID 和 PID 各填四位十六进制数，VID 不能为 0000 或 FFFF。";
   if(Pair=="16C0:0478")return "此编号属于 Teensy 引导程序，请换用应用设备编号。";
   if(HardwareImage.Error(Maker,"0381")!=null||Maker.Length>11)return "厂商名称需要 1–11 个 UTF-16 单元，首尾不能有空格。";
   int ma;
   if(!int.TryParse(Current,NumberStyles.None,CultureInfo.InvariantCulture,out ma)||ma<2||ma>500||ma%2!=0||ma.ToString()!=Current)
    return "USB 总线取电声明须为 2–500 mA 的偶数。";
   if(Input<0||Input>4||Output<0||Output>4||Notify<0||Notify>5)return "请选择有效的轮询间隔。";
   return null;
  }
  static int Encode(int rate,bool high){return high?4+rate:1<<rate;}
  static int Decode(int value,bool high){
   for(int n=0;n<=4;n++)if(Encode(n,high)==value)return n;
   throw new InvalidDataException("间隔超出模板范围");
  }
  internal static int Endpoint(byte[] bytes,int start,int ep){
   int end=start+115;
   if(end>bytes.Length||bytes[start]!=9||bytes[start+2]!=115||bytes[start+3]!=0)throw new InvalidDataException("配置长度不匹配");
   for(int i=start;i<end;i+=bytes[i]){
    if(bytes[i]<2||i+bytes[i]>end)throw new InvalidDataException("描述符长度无效");
    if(bytes[i]==7&&bytes[i+1]==5&&bytes[i+2]==ep&&bytes[i+3]==3)return i+6;
   }
   throw new InvalidDataException("中断端点缺失");
  }
  internal void Write(byte[] image,bool[] allowed,int start,bool high){
   Action<int,int> set=(idx,value)=>{allowed[idx]=true;image[idx]=(byte)value;};
   set(start+7,SelfPowered?192:128);set(start+8,int.Parse(Current)/2);
   set(Endpoint(image,start,132),Encode(Input,high));set(Endpoint(image,start,4),Encode(Output,high));
   set(Endpoint(image,start,130),Notify==0?(high?5:16):Encode(Notify-1,high));
  }
  internal void ReadPair(byte[] full,byte[] high){
   if(full.Length!=115||high.Length!=115||full[7]!=high[7]||full[8]!=high[8]||(full[7]!=128&&full[7]!=192))throw new InvalidDataException("供电字段不一致");
   SelfPowered=full[7]==192;Current=(full[8]*2).ToString();
   Legacy=full[10]==11;if((high[10]==11)!=Legacy)throw new InvalidDataException("布局不一致");
   Func<int,int> read=ep=>{
    int f=full[Endpoint(full,0,ep)],h=high[Endpoint(high,0,ep)];
    if(ep==130&&f==16&&h==5)return -1;
    int v=Decode(f,false);
    if(v!=Decode(h,true))throw new InvalidDataException("高速与全速间隔不一致");
    return v;
   };
   Input=read(132);Output=read(4);Notify=read(130)+1;
  }
 }
}
