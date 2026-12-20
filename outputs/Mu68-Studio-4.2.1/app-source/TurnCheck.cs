using System;
using System.IO;
using System.Windows;
using System.Linq;

namespace Mu68Calibration {
 sealed partial class Studio {
  static void CompareTurns(string path){
   int group=-1,count=0,worst=0,ones=0,groups=0;TurnModel sim=null;
   foreach(var row in File.ReadLines(path)){
    var n=Array.ConvertAll(row.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries),int.Parse);
    Must(n.Length==12,"oracle row");
    if(n[0]!=group){
     int[] v=new Profile().V;
     group=n[0];groups++;v[0]=n[1];v[1]=n[2];v[9]=n[3];v[10]=n[4];v[11]=n[5];v[12]=n[6];v[18]=n[7];
     sim=new TurnModel(v,new TurnReference{Cm360=20});
    }
    sim.Step(n[8],n[9]);count++;
    int diff=Math.Max(Math.Abs(sim.Z-n[10]),Math.Abs(sim.Rz-n[11]));
    Must(diff<=1,"firmware deviation group "+group+" row "+count+" diff "+diff);
    if(diff>0)ones++;worst=Math.Max(worst,diff);
   }
   Must(count>0,"oracle empty");
   Console.WriteLine("PASS turns vs C++ firmware: groups="+groups+" frames="+count+" different="+ones+" max HID error="+worst);
  }
  static void VerifyTurns(Studio w,bool render){
   var r=TurnReference.Parse(800,"mouse_sensitivity \"2.957857\"\r\nm_acceleration \"0\"\r\n");
   Must(Math.Abs(r.Cm360-17.564928)<.00001&&!r.Measured,"mouse reference");
   Must(TurnReference.Parse(800,"mouse_sensitivity \"0\"").Cm360==30,"missing or zero scale fallback");
   var p=new Profile();var raw=p.V;
   r.Seconds=r.Cm360/17;
   Must(Math.Abs(r.IdealGain(raw)-1)<.00001,"gain independent of simulated output");
   var m=new TurnModel(raw,r);
   for(int i=0;i<1000;i++){m.Add(i,1,-1);m.Add(i,1,0);}
   m.Advance(1000);
   Must(Math.Abs(m.X-130.145708)<.001&&m.Error<.5&&m.Clipped==0&&m.Moving==1000,"2D near-linear track");
   Must(Math.Abs(m.MouseRate-m.StickRate)<.5,"matching turn rate");
   double x=m.X,u=m.U;m.Advance(10000000);
   Must(m.Z==512&&m.Rz==512&&m.MouseRate<1e-6&&m.StickRate<1e-6&&m.X==x&&m.U==u,"stop keeps both positions");
   for(int i=0;i<1000;i++)m.Step(12,0);
   Must(m.Clipped==1000&&m.X-m.U>400&&m.X>720&&m.U>360&&m.Deflection==1,"limited above full speed, no wrap losses");
   Must(TurnModel.Wrap(181)==-179&&TurnModel.Wrap(-541)==179,"compass seam");
   raw[12]=6;m=new TurnModel(raw,r);m.Add(0,18,0);m.Advance(1);double early=m.U;
   m.Finish(2);Must(Math.Abs(m.U-6*early)<.0001,"filter tail");m.Advance(20);Must(m.Z==512,"filter returns");
   raw[12]=1;raw[9]=30;m=new TurnModel(raw,r);m.Step(1,0);
   Must(m.X>0&&m.U==0,"deadzone");
   w.cfg=new Profile();w.ClearDirty();var before=w.cfg.Encode();
   w.cfg.V[12]=2;w.cfg.V[9]=2;
   var test=new TurnWindow(w,w.cfg.V,TurnReference.Parse(800,"mouse_sensitivity \"2.957857\"\nm_acceleration \"0\""));
   Must(test.Model!=null,"initial state");
   test.Fit();Must(test.Values[18]==97&&test.Values[12]==1&&test.Values[9]==0&&w.cfg.V[18]==100&&w.cfg.V[9]==2,"local trial only");
   test.Restore();Must(test.Values.SequenceEqual(w.cfg.V),"undo trial");
   w.cfg=new Profile();w.ClearDirty();
   Must(w.cfg.Encode()==before&&!w.dirty,"unchanged original");
   test.Close();
   var view=new TurnWindow(w,w.cfg.V,TurnReference.Parse(800,"mouse_sensitivity \"2.957857\"\nm_acceleration \"0\""));
   if(render){
    var f=(FrameworkElement)view.Content;
    Snapshot(f,1280,800,"studio-turns-ready");
    for(int j=0;j<700;j++){
     int a=j<230?3:j<345?9:j<405?2:-3;
     int b=j<230?-2:j<345?2:j<405?3:1;
     view.Trial.Input(view.Model,j,a,b);
    }
    view.Trial.Stop(view.Model,702);view.Fresh(true);
    Snapshot(f,1440,900,"studio-turns");Snapshot(f,1024,600,"studio-turns-small");
   }
   view.Fresh();
   for(int i=0;i<240;i++){view.Trial.Input(view.Model,i,1,0);view.Trial.Input(view.Model,i,2,0);}
   view.Trial.Stop(view.Model,267);
   double mouse=view.Model.X,sim=view.Model.U,err=view.Model.Error;
   view.Fit();
   Must(view.Model.X==mouse&&view.Model.U!=sim&&view.Model.Error<err,"replay uses same mouse, new gain improves error");
   view.Restore();Must(view.Model.U==sim&&view.Model.X==mouse,"same recording restores same outcome");
   view.adjust[4].Value=2;Must(view.Values[18]==200&&view.Model.Clipped==240,"higher gain saturates earlier");
   double fullTurn=view.Model.U;
   view.adjust[4].Value=3;Must(view.Model.U==fullTurn,"gain cannot exceed full yaw");
   view.adjust[5].Value=51;Must(view.Values[1]==510&&view.Model.Clipped==0&&view.Model.U==sim,"full speed re-scales capped input");
   view.adjust[6].Value=720;
   Must(!view.Reference.Measured&&view.Reference.Yaw==720&&view.Model.U==2*sim&&view.Values[18]==300,"game rate simulation only");
   view.Restore();
   Must(view.Model.U==sim&&view.Model.X==mouse&&view.Values[1]==170&&view.Reference.Yaw==360,"restore after all sliders");
   Must(Math.Abs(view.Model.RequiredYaw-195.21856)<.001&&Math.Abs(view.Model.PeakCm-9.525)<.001,"peak speed demand");
   view.Fresh();
   for(int i=0;i<100;i++)view.Trial.Input(view.Model,i,12,0);
   view.Trial.Stop(view.Model,135);view.Fresh(true);
   Must(view.Model.Clipped==100&&view.Model.Error>40,"fast turn exceeds default ceiling");
   view.PreviewPeak();
   Must(view.Model.Clipped==0&&view.Model.Error<.12&&view.Reference.Yaw>780&&!view.Reference.Measured&&view.Values[1]==381,"peak trial catches fast turn in ideal model");
   view.Restore();Must(view.Model.Clipped==100&&view.Values[1]==170&&view.Reference.Yaw==360,"undo virtual ceiling");
   view.Fit();
   w.proof=CalibrationProof.Complete("turn-check",PointData.Baseline());
   Must(w.AdoptTurnSettings(view.Values)&&w.dirty&&w.HasFreshCapture,"apply to editor and preserve WASD proof");
   w.cfg.V[18]=100;Must(w.cfg.Encode()==before,"button maps, mouse base speed and WASD unchanged");
   w.ClearDirty();view.Close();
   Console.WriteLine("PASS full-screen turns: reference, gain, independent trajectories, limits, smoothing, reset, apply scope");
  }
 }
}
