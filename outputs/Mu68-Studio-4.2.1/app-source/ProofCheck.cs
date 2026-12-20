using System;
using System.IO;

namespace Mu68Calibration {
 sealed partial class Studio {
  // Only in-memory callbacks. Never create a Device or open a HID interface.
  static void ExpectCalibrationBlock(Action operation,string label){
   try { operation(); }
   catch(CalibrationRequired){return;}
   Must(false,label+" was not blocked");
  }

  static PointData SimulateCapture(int index,int sensor,int peak,char key,PointData[] points){
   var sample=new TravelCapture(index,0);
   sample.Confirm(key,300);
   int[] values={2,6,12,peak,10,4,0};
   for(int i=0;i<values.Length;i++)sample.Feed(sensor,values[i],300+40*i,points);
   Must(sample.Finish(555)==null,"release must settle");
   return sample.Finish(700);
  }

  static void VerifyCalibrationUI(Studio w){
   var old=w.cfg;
   w.cfg=new Profile();
   w.ShowPage(2);
   Must(!w.HasFreshCapture,"no initial capture");
   w.proposed=PointData.Baseline();
   w.allKeys=false;
   Must(w.FinishProof(15,"dummy",x=>{})==null,"four individual attempts");
   w.allKeys=true;
   Must(w.FinishProof(7,"dummy",x=>{})==null,"interrupted sequence");
   w.proof=w.FinishProof(15,"dummy",x=>{});
   w.StopLocal();w.ShowPage(2);
   Must(w.HasFreshCapture&&w.saveState.Text.Contains("直接保存"),"measured state survives navigation");
   w.ClearDirty(true);w.ShowPage(1);
   w.cfg.Player[8]=11;w.Changed();
   Must(w.HasFreshCapture,"editing mapping invalidated proof");
   w.cfg.V[3]=39;w.Changed();w.cfg.V[3]=40;w.Changed();
   Must(!w.HasFreshCapture,"manual peak edits invalidate measurement status");
   w.proof=CalibrationProof.Complete("dummy",PointData.Baseline());
   w.ClearDirty();
   Must(!w.HasFreshCapture,"loading configuration invalidates proof");
   w.cfg=old;w.ShowPage(0);
  }

  static void VerifyProof(){
   const string path="test-keyboard-1";
   var profile=new Profile();
   var points=new PointData[4];
   Must(SimulateCapture(0,610,40,'A',points)==null,"wrong key");
   Must(SimulateCapture(0,610,40,'?',points)==null,"unconfirmed key");
   for(int i=0;i<4;i++){
    // Includes no capture, a single remeasurement and an interrupted sequence.
    ExpectCalibrationBlock(()=>CalibrationProof.Complete(path,points),"partial calibration "+i);
    points[i]=SimulateCapture(i,610+i,40-i,"WASD"[i],points);
    Must(points[i]!=null&&points[i].Peak==40-i,"valid sample "+i);
    profile.V[2+i]=points[i].Peak;
    profile.V[13+i]=points[i].Id;
   }
   Must(SimulateCapture(1,610,40,'A',points)==null,"same sensor twice");
   ExpectCalibrationBlock(()=>CalibrationProof.Complete("",points),"missing keyboard");
   var duplicate=(PointData[])points.Clone();duplicate[1]=points[0];
   ExpectCalibrationBlock(()=>CalibrationProof.Complete(path,duplicate),"repeated sensor");

   int writes=0,saves=0;
   Action save=()=>saves++;
   Action<Profile,bool> commit=(p,permanent)=>ProfileWrite.Commit(p,permanent,
     encoded=>{Must(encoded==p.Encode(),"profile echo");writes++;},save);
   var plain=new Profile();
   commit(plain,true);commit(plain,true);
   Must(writes==2&&saves==2,"repeat save without capture");
   var imported=Profile.Parse(profile.Encode());imported.V[2]=35;
   commit(imported,true);commit(imported,false);
   Must(writes==4&&saves==3,"import / single edit / temporary");
   try{ProfileWrite.Commit(plain,true,x=>{throw new IOException();},save);Must(false,"echo error");}catch(IOException){}
   plain.V[0]=0;
   try{commit(plain,true);Must(false,"invalid settings");}catch(InvalidDataException){}
   Must(writes==4&&saves==3,"no save on validation or transport failure");
   Console.WriteLine("PASS direct saves, repeat, import, single edit, temporary, invalid profile and failed echo");
  }
 }
}
