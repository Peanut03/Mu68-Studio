using System;
using System.Threading;

namespace Mu68Calibration {
 sealed class CalibrationRequired:InvalidOperationException {
  public CalibrationRequired(string message):base(message){}
 }

 // Volatile evidence of a single completed, uninterrupted four-key capture.
 // Used only for the calibration page status.
 sealed class CalibrationProof {
  readonly int[] ids=new int[4],peaks=new int[4];
  internal readonly string Path;
  int revoked;
  CalibrationProof(string path,PointData[] samples){
   Path=path;
   for(int i=0;i<4;i++){ids[i]=samples[i].Id;peaks[i]=samples[i].Peak;}
  }
  internal static CalibrationProof Complete(string path, PointData[] samples){
   if(String.IsNullOrEmpty(path)||!PointData.Complete(samples))
    throw new CalibrationRequired("校准不完整。请用同一把键盘重新测完 W、A、S、D。");
   return new CalibrationProof(path,samples);
  }
  internal void Revoke(){Interlocked.Exchange(ref revoked,1);}
  bool Matches(Profile p){
   if(p==null||Volatile.Read(ref revoked)!=0)return false;
   for(int i=0;i<4;i++)if(p.V[2+i]!=peaks[i]||p.V[13+i]!=ids[i])return false;
   return true;
  }
  internal bool Ready(Profile p){return Matches(p);}
 }
 static class ProfileWrite {
  internal static void Commit(Profile profile,bool permanent,Action<string> set,Action save){
   if(profile==null)throw new ArgumentNullException("profile");
   set(profile.Encode());
   if(permanent)save();
  }
 }
}
