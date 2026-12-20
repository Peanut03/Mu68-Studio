using System;
namespace Mu68Calibration {
 sealed partial class Studio {
  // Exercise the actual HID -> sample -> next key -> proof path using only
  // local measurements. No opened MuDevice, keystroke injection, or serial port.
  static void VerifyCalibrationProgress(Studio w){
   var old=w.cfg;
   var ids=new[]{1001,1002,1003,1004};
   int checkedPaths=0;
   Action<string> present=p=>{Must(p=="offline-calibration","calibration device path");checkedPaths++;};
   Action<long> tick=now=>w.AdvanceCalibration(now,"offline-calibration",present);
   Action<int,long,int> stroke=(i,start,last)=>{
    int[] levels={2,7,23,40-i,25,last};
    for(int j=0;j<levels.Length;j++)w.HandleTravel(ids[i],levels[j],start+j*45);
   };
   Must(w.mu==null&&w.dev==null,"offline calibration fixture");
   w.cfg=new Profile();w.ClearDirty();w.ShowPage(2);
   w.peaks[0].Text="32";Must(w.cfg.V[2]==32&&w.cfg.V[3]==40&&w.calOnly,"manual peak");
   var board=new Profile();board.V[13]=501;board.V[3]=37;board.Player[8]=23;
   w.MergeCalibration(board);Must(w.cfg.V[2]==32&&w.cfg.V[13]==501&&w.cfg.V[3]==37&&w.cfg.Player[8]==23,"merge only manual peak");
   w.ShowPage(2);
   foreach(string bad in new[]{"","0","1","256","4.2","-8","abc"}){
    w.peaks[0].Text=bad;Must(w.peakErrors==1&&w.cfg.V[2]==32&&!w.export.IsEnabled,"invalid manual peak");
   }
   w.peaks[0].Text="2";w.peaks[3].Text="255";
   Must(w.peakErrors==0&&w.cfg.V[2]==2&&w.cfg.V[5]==255,"limits");
   w.SetAllPeaks(30);var round=Profile.Parse(w.cfg.Encode());
   for(int i=0;i<4;i++)Must(round.V[i+2]==30,"batch roundtrip");
   Must(IrokTravel.ForPreview(w.cfg.V,true)[2]==30&&w.cfg.V[13]==501,"alternate model preview retains manual peak");
   w.SetAllPeaks(40);Must(w.cfg.V[13]==501&&w.cfg.V[2]==40,"retain sensor");
   w.cfg=new Profile();w.ClearDirty();w.ShowPage(2);
   Console.WriteLine("PASS manual peaks, limits, batch, offline merge and profile roundtrip");
   w.proposed=new PointData[4];w.allKeys=true;
   w.NextKey(0,0);
   // A fast response within 220ms of the prompt used to be discarded.
   w.sample.Confirm('W',10);stroke(0,15,12);
   tick(410);Must(w.sample.Key==0&&!w.HasFreshCapture,"held W cannot progress");
   w.sample.Lift('W',440);tick(560);
   Must(w.sample.Key==0,"wait for stable release");
   tick(660);
   Must(w.sample.Key==1&&w.proposed[0].Zero==12&&w.proposed[0].KeyUpReturn&&
    w.calMsg.Text.Contains("2 / 4")&&w.calMsg.Text.Contains("A")&&!w.HasFreshCapture,"W key-up advances to A without a zero report");
   Must(w.cfg.V[13]!=ids[0],"partial measurement changed active settings");
   w.sample.Confirm('S',675);tick(700);
   string hint=w.calNote.Text;tick(980);
   Must(w.sample.Key==1&&w.proposed[0]!=null&&hint==w.calNote.Text&&hint.Contains("其他键"),"wrong key gives persistent retry");
   w.sample.Confirm('A',1000);tick(3000);
   Must(w.sample.Key==1&&w.calNote.Text.Contains("没有行程")&&w.proposed[1]==null,"digital-only input");
   stroke(1,3050,0);tick(5000);
   Must(w.sample.Key==1&&w.calNote.Text.Contains("没有确认"),"missing digital identity");
   stroke(1,5010,0);w.sample.Confirm('A',5500);tick(5550);
   Must(w.sample.Key==1&&w.calNote.Text.Contains("时间不匹配"),"unrelated pulse after a completed depth stroke");
   w.sample.Confirm('A',5600);stroke(1,5600,30);w.sample.Lift('A',5900);tick(7200);
   Must(w.sample.Key==1&&w.proposed[1]==null&&w.calNote.Text.Contains("回程不足"),"high residual must not pass");
   w.sample.Confirm('A',7210);w.HandleTravel(ids[0],20,7215);tick(7220);
   Must(w.sample.Key==1&&w.proposed[1]==null,"duplicate sensor");
   w.sample.Confirm('A',7230);w.HandleTravel(ids[1],40,7240);w.HandleTravel(ids[1],0,7400);tick(7550);
   Must(w.sample.Key==1&&w.proposed[1]==null,"insufficient sample count");
   // Fallback for an IME or missed down/up events. A single negative poll
   // cannot turn a return stroke into an early release.
   w.sample.ObserveTarget(true,7590);stroke(1,7600,8);
   w.sample.ObserveTarget(false,7840);w.sample.ObserveTarget(true,7845);tick(8100);
   Must(w.sample.Key==1,"transient negative poll");
   w.sample.Lift('A',8101);w.sample.ObserveTarget(true,8110);
   Must(w.sample.UpAt<0,"re-press cancels prior release");
   w.sample.ObserveTarget(false,8120);w.sample.ObserveTarget(false,8160);tick(8350);
   Must(w.sample.Key==2&&w.proposed[1].Zero==8&&!w.HasFreshCapture,"A to S with physical-state confirmation");
   w.sample.Confirm('S',8400);stroke(2,8400,1);w.sample.Lift('S',8625);tick(8725);
   Must(w.sample.Key==3&&w.proposed[2].Zero==1&&!w.proposed[2].KeyUpReturn&&!w.HasFreshCapture,"S to D with one unit residual");
   w.sample.Confirm('D',8800);stroke(3,8800,12);w.sample.Lift('D',9025);w.HandleTravel(ids[3],0,9100);
   tick(9150);Must(w.sample.Key==3,"late zero settling");
   tick(9220);Must(checkedPaths==1&&w.sample==null&&w.HasFreshCapture,"four complete measurements");
   for(int i=0;i<4;i++)Must(w.cfg.V[13+i]==ids[i]&&w.cfg.V[2+i]==40-i,"measured ids and peaks "+i);
   var invalid=PointData.Baseline();invalid[0]=new PointData(514,40,9,12);
   Must(!PointData.Complete(invalid),"unverified high last value");
   w.ClearDirty();w.cfg=old;w.allKeys=false;w.ShowPage(0);
   Console.WriteLine("PASS calibration progress: W residual to A, persistent retry, no fake zero, four distinct sensors, normal/late release, one proof");
  }
 }
}
