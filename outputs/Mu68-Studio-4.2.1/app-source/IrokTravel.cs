using System;
using System.IO;

namespace Mu68Calibration {
 // IROK MG75V2 C12, MI_02, FF01:1. Windows prepends a zero report ID
 // to this unnumbered 64-byte report. Never send a device calibration command.
 static class IrokTravel {
  internal const string Model="IROK MG75V2 C12";
  internal const int None=0x8000;
  internal static readonly int[] Keys={26,4,22,7};
  internal static bool PathMatches(string path){
   return MuDevice.MatchPath(path)&&path.IndexOf("vid_2f81&pid_3007",StringComparison.OrdinalIgnoreCase)>=0;
  }
  internal static bool Sensor(int id){return id>None&&id<=None+255;}
  internal static bool Uses(int[] values){
   for(int i=13;i<=16;i++)if(Sensor(values[i]))return true;
   return false;
  }
  internal static void CheckFamily(int[] values){
   if(!Uses(values))return;
   for(int i=13;i<=16;i++)if(values[i]!=65535&&!Sensor(values[i]))
    throw new InvalidDataException("不能混用两把键盘的行程编号。换键盘后请先点击“重新测全部”。");
  }
  internal static int[] ForPreview(int[] values,bool irok){
   if(Uses(values)==irok)return values;
   // Preview on a different model must not replace the user's saved or edited values.
   var copy=(int[])values.Clone();var defaults=new Profile();
   for(int i=0;i<4;i++){
    // Retain edited peaks across sensor layouts.
    copy[13+i]=irok?None+Keys[i]:defaults.V[13+i];
   }
   return copy;
  }
  internal static byte[] Command(bool start){
   var packet=new byte[65];packet[1]=0x43;packet[2]=(byte)(start?1:0);return packet;
  }
  internal static bool Decode(byte[] packet,out int id,out int value){
   id=value=0;
   if(packet==null||packet.Length!=65||packet[0]!=0||packet[1]!=0xa0)return false;
   id=None+packet[2];
   int depth=packet[5]*256+packet[6];
   value=id==None?0:Math.Min(40,(depth+42)/85);
   return true;
  }
  // This device reports one depth at a time. Fill in only digitally held
  // directions, bounded by the live maximum. Never use this for calibration.
  internal static int Project(int id,int value,int[] settings,bool[] down,int[] raw){
   int mask=0;
   for(int i=0;i<4;i++){
    bool measured=id!=None&&settings[i+13]==id;
    bool assist=!measured&&settings[i+13]!=65535&&id!=None&&value>0&&down[Keys[i]];
    raw[i]=measured?value:assist?Math.Min(settings[i+2],value):0;
    if(assist)mask|=1<<i;
   }
   return mask;
  }
 }

 sealed partial class Studio {
  int[] liveSettings;
  long lastIrokFrame;
  int liveId,liveDepth;
  int[] ActiveSettings {get{return liveSettings??cfg.V;}}
  void OpenTravel(int index){
   mu=MuDevice.Open(()=>IsActive);
   if(index>=0 && mu.Irok!=IrokTravel.Uses(cfg.V))
    throw new IOException("当前配置属于另一款键盘。请点击“重新测全部”，完成后可单键重测。");
   liveSettings=IrokTravel.ForPreview(cfg.V,mu.Irok);
   liveId=IrokTravel.None;liveDepth=0;lastIrokFrame=-1;
   expire=time.ElapsedMilliseconds+135000;
  }
  void IrokFrame(int id,int value,long now){
   liveId=id;liveDepth=value;lastIrokFrame=now;
   if(testing)return;
   Array.Clear(raw,0,4);
   if(id==IrokTravel.None){
    if(sample!=null&&sample.Sensor>=0)sample.Feed(sample.Sensor,0,now,proposed);
    return;
   }
   HandleTravel(id,value,now);
  }
  void ProjectIrok(long now){
   if(lastIrokFrame<0||now-lastIrokFrame>20){liveId=IrokTravel.None;liveDepth=0;}
   int mask=IrokTravel.Project(liveId,liveDepth,ActiveSettings,held,raw);
   readings.Irok(mask);
  }
 }
}
