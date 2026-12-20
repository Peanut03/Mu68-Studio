using System;
using System.IO;
namespace Mu68Calibration {
 sealed partial class Studio {
  static void VerifyIrok(Studio w){
   const string path=@"\\?\hid#vid_2f81&pid_3007&mi_02#device";
   Must(IrokTravel.PathMatches(path)&&!MuDevice.MatchPath(path.Replace("mi_02","mi_01"))&&
    !IrokTravel.PathMatches(path.Replace("3007","3008")),"IROK interface");
   var inv=new KeyboardInventory();
   inv.Add("k","2F81:3007",IrokTravel.Model,null);
   inv.Add("k","2F81:3007",IrokTravel.Model,path);
   inv.Add("m","3554:F503","VGN",null);inv.Build();
   Must(inv.Model==IrokTravel.Model&&inv.Count==1&&inv.Path==path&&inv.Labels.Length==2,"composite HID merge");
   inv.Add("k2","0416:7372","Mu68","path2");inv.Build();
   Must(inv.Count==2&&inv.Path==null,"no ambiguous device");
   foreach(bool active in new[]{true,false}){
    byte[] cmd=IrokTravel.Command(active);
    Must(cmd.Length==65&&cmd[0]==0&&cmd[1]==67&&cmd[2]==(active?1:0)&&Array.TrueForAll(cmd,x=>x==0||x==1||x==67),"IROK telemetry command");
    Must(MuDevice.Command(active).Length==64,"Mu command length");
   }
   var f=new byte[65];f[1]=0xa5;
   int id,value;
   Must(!IrokTravel.Decode(f,out id,out value)&&!IrokTravel.Decode(new byte[64],out id,out value),"ignore ACK/truncated");
   f[1]=0xa0;f[2]=26;f[3]=255;f[4]=120;
   for(int i=0;i<=65535;i++){
    f[5]=(byte)(i/256);f[6]=(byte)i;
    Must(IrokTravel.Decode(f,out id,out value)&&id==32794&&value==Math.Min(40,(int)Math.Floor(i/85.0+0.5)),"IROK scaling");
   }
   var old=w.cfg;
   w.cfg=new Profile();w.ClearDirty();w.ShowPage(2);
   var slots=IrokTravel.ForPreview(w.cfg.V,true);
   Must(slots[13]==32794&&slots[14]==32772&&w.cfg.V[13]==514,"preview does not edit");
   var down=new bool[135];var raw=new int[4];
   down[26]=down[7]=true;
   Must(IrokTravel.Project(32794,20,slots,down,raw)==8&&raw[0]==20&&raw[3]==20,"WD auxiliary direction");
   down[26]=false;
   Must(IrokTravel.Project(32775,19,slots,down,raw)==0&&raw[0]==0&&raw[3]==19,"no stale W");
   Must(IrokTravel.Project(32768+225,40,slots,down,raw)==8&&raw[3]==40,"modifier covers D");
   Must(IrokTravel.Project(32768,0,slots,down,raw)==0&&Array.TrueForAll(raw,x=>x==0),"neutral clears");
   bool blocked=false;
   try{var p=new Profile();p.V[13]=32794;p.Validate();}catch(InvalidDataException){blocked=true;}
   Must(blocked,"mixed profiles");
   w.proposed=new PointData[4];w.allKeys=true;w.liveSettings=slots;w.NextKey(0,0);
   for(int k=0;k<4;k++){
    long t=k*1000+100;
    w.IrokFrame(32768,0,t-50);
    w.sample.Confirm(names[k],t);
    int j=0;
    foreach(int depth in new[]{220,700,1500,3400,1700,270,0}){
     f[2]=(byte)(depth==0?0:IrokTravel.Keys[k]);f[5]=(byte)(depth/256);f[6]=(byte)depth;
     Must(IrokTravel.Decode(f,out id,out value),"IROK movement");
     w.IrokFrame(id,value,t+j++*46);
    }
    w.sample.Lift(names[k],t+295);w.IrokFrame(32768,0,t+415);
    w.AdvanceCalibration(t+420,path,x=>Must(x==path,"IROK proof path"));
    if(k<3)Must(w.sample.Key==k+1&&!w.HasFreshCapture,"IROK next key");
   }
   Must(w.HasFreshCapture&&IrokTravel.Uses(w.cfg.V)&&w.cfg.V[16]==32775,"IROK calibration");
   w.ClearDirty();w.cfg=old;w.allKeys=false;w.ShowPage(0);
   Console.WriteLine("PASS IROK interface, 65536 depths, single-key measurement, chord assistance, release, four-key calibration");
  }
 }
}
