using System;
using System.IO;
namespace Mu68Calibration {
 internal static class RampTrace {
  internal static readonly int[] Steps={0,1,1,1,1,1,1,1,1,2,3,6,12,20,20,20,20,20,
       19,19,19,19,19,19,19,19,15,8,4,2,1,0};
  internal static long[] Expected(int mode){
   var result=new long[Steps.Length];
   var motion=new KeyRamp();
   for(int i=0;i<result.Length;i++)result[i]=(long)(32767f*motion.Step(Steps[i],40,1000,mode)+.5f);
   return result;
  }
  internal static void Verify(int mode,long[] actual){
   var expected=Expected(mode);
   if(actual==null||actual.Length!=expected.Length)throw new InvalidDataException("左杆过渡测试帧数不符。");
   for(int i=0;i<expected.Length;i++)
    if(actual[i]<0||actual[i]>32767||Math.Abs(actual[i]-expected[i])>1)
     throw new InvalidDataException("左杆过渡第 "+(i+1)+" 帧不符。预期 "+expected[i]+"，板端 "+actual[i]+"。");
  }
 }
 sealed partial class Studio{
  static void VerifyKeyRamp(){
   var p=new Profile();string old=p.EncodeBase();
   Must(Profile.Parse(old).Ramp==1&&p.Encode()==old,"legacy depth mode");
   foreach(int mode in new[]{0,1,2}){
    p.Ramp=mode;
    var copy=Profile.Parse(p.Encode());
    Must(copy.Ramp==mode && copy.EncodeBase()==old,"per-profile ramp");
    var response=RampTrace.Expected(mode);
    RampTrace.Verify(mode,response);
    Must(response[0]==0&&response[8]==819&&response[17]==16384&&response[25]==15564&&response[31]==0,"trace settled");
    if(mode!=0)Must(response[1]>0&&response[1]<819&&response[18]<16384&&response[18]>15564,"two way interpolation");
    else Must(response[1]==819&&response[18]==15564,"unfiltered");
    response[8]+=4;
    bool mismatch=false;
    try{RampTrace.Verify(mode,response);}catch(InvalidDataException){mismatch=true;}
    Must(mismatch,"reject mismatched trace");
    for(int peak=2;peak<=255;peak++){
     var k=new KeyRamp();
     for(int i=0;i<=peak;i++){
      float val=0;
      for(int j=0;j<8;j++)val=k.Step(i,peak,1000,mode);
      Must(Math.Abs(val-i/(float)peak)<0.000001,"settled travel");
     }
     Must(k.Step(0,peak,1000,mode)==0,"neutral");
    }
   }
   bool denied=false;try{Profile.Parse(old+" R3");}catch(InvalidDataException){denied=true;}
   Must(denied,"invalid ramp import");
   Console.WriteLine("PASS adaptive left: modes, trace checks, old profiles and 2..255 calibration peaks");
  }
 }
}
