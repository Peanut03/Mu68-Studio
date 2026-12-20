using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Collections.Generic;
namespace Mu68Calibration {
 // The allowed descriptor ranges come from the linked 4.2.0 MI00 and MI02 ELFs.
 // Refuse all other templates. Never take an external image as the base.
 static partial class HardwareImage {
  internal const string Product="Xbox 360 for Windows Controller", Rev="0381";
  const int NameOffset=7724, RevOffset=124864+12, Size=130048, KeyOffset=7684;
  const string Hash="EC2B8C3EF4456F22AE40D183BAC1882729FA88E07356A2AABD8929A064F88E03";
  static readonly UnicodeEncoding Utf16=new UnicodeEncoding(false,false,true);
  internal static string Digest(byte[] b){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(b)).Replace("-","");}
  static void Require(bool ok){if(!ok)throw new InvalidDataException("固件完整性检查失败，请检查文件和 Studio 版本。");}
  // Both verified linker maps place the USB 2.0 device qualifier at 8048.
  const int DeviceOffset=RevOffset-12, QualifierOffset=8048;
  static void ReadClassPair(byte[] data,UsbOptions o){
   Require(data[DeviceOffset]==18&&data[DeviceOffset+1]==1&&data[QualifierOffset]==10&&data[QualifierOffset+1]==6);
   o.ReadClass(data,DeviceOffset);
   for(int j=4;j<7;j++)Require(data[DeviceOffset+j]==data[QualifierOffset+j]);
  }
  internal static string Error(string name,string rev){
   if(string.IsNullOrWhiteSpace(name)||name.Trim()!=name||name.Length>31)return "名称需要 1–31 个 UTF-16 单元，首尾不能有空格。";
   if(Regex.IsMatch(name,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]"))return "名称含有控制字符或隐藏字符。";
   try{Utf16.GetByteCount(name);}catch(EncoderFallbackException){return "请检查名称中的特殊字符。";}
   if(!Regex.IsMatch(rev,@"\A[0-9]{4}\z"))return "USB 修订号需要四位数字，例如 0382。";
   return null;
  }
  static byte[] Template(bool legacy){
   using(var s=typeof(HardwareImage).Assembly.GetManifestResourceStream(legacy?"StudioLegacy.hex":"StudioBase.hex"))
   using(var m=new MemoryStream()){s.CopyTo(m);return m.ToArray();}
  }
  static byte[] Records(byte[] src,byte[] replacement,out byte[] flat,int length=Size){
   flat=new byte[length];int pos=0;long high=0;bool end=false;var lines=new StringBuilder();
   using(var reader=new StringReader(Encoding.ASCII.GetString(src))){
    string line;
    while((line=reader.ReadLine())!=null){
     Require(!end&&line.StartsWith(":")&&line.Length>=11&&(line.Length%2)==1);
     var r=new byte[line.Length/2];int sum=0;
     for(int j=0;j<r.Length;j++){r[j]=Convert.ToByte(line.Substring(1+j*2,2),16);sum+=r[j];}
     int len=r[0];Require(len+5==r.Length&&(sum&255)==0);
     switch(r[3]){
      case 4: Require(len==2);high=((long)r[4]*256+r[5])*65536;break;
      case 5: Require(len==4&&r[4]==0x60&&r[5]==0&&r[6]==16&&r[7]==0);break;
      case 1: Require(len==0);end=true;break;
      case 0:
       Require(high+256*r[1]+r[2]==0x60000000L+pos&&pos+len<=length);
       Array.Copy(r,4,flat,pos,len);
       if(replacement!=null){
        Array.Copy(replacement,pos,r,4,len);sum=0;
        for(int j=0;j<len+4;j++)sum+=r[j];r[len+4]=unchecked((byte)-sum);
       }
       pos+=len;break;
      default:throw new InvalidDataException("HEX 记录无效。");
     }
     if(replacement!=null)lines.Append(':').Append(BitConverter.ToString(r).Replace("-","")).Append("\r\n");
    }
   }
   Require(end&&pos==length);return Encoding.ASCII.GetBytes(lines.ToString());
  }
  static void PutText(byte[] data,bool[] allowed,int offset,int size,string value){
   Require(data[offset]==size&&data[offset+1]==3);
   var buf=Utf16.GetBytes(value);Require(buf.Length<=size-2);
   data[offset]=(byte)(buf.Length+2);Array.Clear(data,offset+2,size-2);buf.CopyTo(data,offset+2);
   for(int n=0;n<size;n++)if(n!=1)allowed[offset+n]=true;
  }
  internal static byte[] Build(UsbOptions o){
   string error=o.Error();if(error!=null)throw new InvalidDataException(error);
   byte[] src=Template(o.Legacy),raw;Records(src,null,out raw);
   const string oldHash="549E321C946CF0CE4BC8E977A7C911CB9AA7F481F8B2A5FB3B613521C8F3D1F3";
   Require(Digest(raw)==(o.Legacy?oldHash:Hash)&&Utf16.GetString(raw,NameOffset+2,62)==Product);
   var result=(byte[])raw.Clone();var allowed=new bool[Size];
   var original=new UsbOptions();ReadClassPair(raw,original);Require(original.ClassCode==UsbOptions.StandardClass);
   var codes=o.ClassCode.Split('/');
   foreach(int at in new[]{DeviceOffset,QualifierOffset})for(int j=0;j<3;j++){
    allowed[at+4+j]=true;result[at+4+j]=Convert.ToByte(codes[j],16);
   }
   PutText(result,allowed,NameOffset,64,o.Name);PutText(result,allowed,7788,24,o.Maker);
   for(int j=0;j<4;j++)allowed[RevOffset-4+j]=true;
   BitConverter.GetBytes(Convert.ToUInt16(o.Vid,16)).CopyTo(result,RevOffset-4);
   BitConverter.GetBytes(Convert.ToUInt16(o.Pid,16)).CopyTo(result,RevOffset-2);
   allowed[RevOffset]=allowed[RevOffset+1]=true;
   result[RevOffset]=Convert.ToByte(o.Revision.Substring(2),16);result[RevOffset+1]=Convert.ToByte(o.Revision.Substring(0,2),16);
   o.Write(result,allowed,7816,false);o.Write(result,allowed,7932,true);
   byte[] temp,verify;var output=Records(src,result,out temp);Records(output,null,out verify);
   Require(verify.SequenceEqual(result));
   var check=new UsbOptions{Name=Utf16.GetString(verify,NameOffset+2,verify[NameOffset]-2),Maker=Utf16.GetString(verify,7790,verify[7788]-2),
    Revision=verify[RevOffset+1].ToString("X2")+verify[RevOffset].ToString("X2")};
   check.Vid=BitConverter.ToUInt16(verify,RevOffset-4).ToString("X4");
   check.Pid=BitConverter.ToUInt16(verify,RevOffset-2).ToString("X4");
   ReadClassPair(verify,check);
   check.ReadPair(verify.Skip(7816).Take(115).ToArray(),verify.Skip(7932).Take(115).ToArray());Require(check.Id==o.Id);
   for(int i=0;i<Size;i++)if(!allowed[i])Require(verify[i]==raw[i]);
   return output;
  }
  internal static UsbOptions Load(string path){
   if(new FileInfo(path).Length>512000)throw new InvalidDataException("文件过大，请选择本项目的 HEX。");
   if(new FileInfo(path).Length<300000)return OldImage.Load(path);
   byte[] bytes;try{Records(File.ReadAllBytes(path),null,out bytes);}catch(InvalidDataException){return V41Image.Load(path);}
   // Import descriptive fields only. Never install or retain a key found in a HEX.
   Array.Clear(bytes,KeyOffset,32);
   Require(bytes[NameOffset]>=4&&bytes[NameOffset]<=64&&bytes[7788]>=4&&bytes[7788]<=24);
   var options=new UsbOptions{Name=Utf16.GetString(bytes,NameOffset+2,bytes[NameOffset]-2),Maker=Utf16.GetString(bytes,7790,bytes[7788]-2),
     Revision=bytes[RevOffset+1].ToString("X2")+bytes[RevOffset].ToString("X2")};
   options.Vid=BitConverter.ToUInt16(bytes,RevOffset-4).ToString("X4");
   options.Pid=BitConverter.ToUInt16(bytes,RevOffset-2).ToString("X4");
   ReadClassPair(bytes,options);
   options.ReadPair(bytes.Skip(7816).Take(115).ToArray(),bytes.Skip(7932).Take(115).ToArray());
   byte[] reference;Records(Build(options),null,out reference);
   if(!reference.SequenceEqual(bytes))throw new InvalidDataException("该文件与两套 Studio 模板均不匹配，未载入。");
   return options;
  }
  internal static void SavePersonal(string path,UsbOptions options){
   if(!string.Equals(Path.GetExtension(path),".hex",StringComparison.OrdinalIgnoreCase))throw new IOException("请使用 .hex 扩展名。");
   byte[] template=Build(options),raw,original,verify,output=null;
   Records(template,null,out raw);
   Require(Encoding.ASCII.GetString(raw,KeyOffset-8,8)=="MU37KEY<"&&Encoding.ASCII.GetString(raw,KeyOffset+32,8)==">KEY37EN");
   Require(raw.Skip(KeyOffset).Take(32).All(x=>x==0));
   var key=AccountKey.Read(true);
   try{
    key.CopyTo(raw,KeyOffset);
    output=Records(template,raw,out original);Records(output,null,out verify);
    Require(verify.SequenceEqual(raw));Array.Clear(verify,KeyOffset,32);
    using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))f.Write(output,0,output.Length);
    Require(File.ReadAllBytes(path).SequenceEqual(output));
   }finally{Array.Clear(key,0,key.Length);Array.Clear(raw,KeyOffset,32);if(output!=null)Array.Clear(output,0,output.Length);}
  }
  internal static void Save(string path,string name,string rev){Save(path,new UsbOptions{Name=name,Revision=rev});}
  internal static void Save(string path,UsbOptions options){
   if(!string.Equals(Path.GetExtension(path),".hex",StringComparison.OrdinalIgnoreCase))throw new IOException("请使用 .hex 扩展名。");
   var output=Build(options);
   using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))f.Write(output,0,output.Length);
   Require(File.ReadAllBytes(path).SequenceEqual(output));
  }
 }
}
