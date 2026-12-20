using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
namespace Mu68Calibration{
 sealed partial class Studio{
  MuDevice mu;TravelCapture sample;
  PointData[] proposed;
  readonly int[] raw=new int[4];
  int manualPeaks,peakErrors;
  int calMask;bool calOnly,allKeys;
  long expire;
  TextBlock calMsg,calNote;
  readonly TextBlock[] calNums=new TextBlock[4],calPeaks=new TextBlock[4],calIds=new TextBlock[4];
  readonly ProgressBar[] meters=new ProgressBar[4];
  readonly Button[] retries=new Button[4];
  Button all,watch,stop,baseline,retryStep;
  bool calibrationFocus;
  Expander customMatrix;
  const string names="WASD";
  void MergeCalibration(Profile board){
   for(int i=0;i<4;i++)if((manualPeaks&(1<<i))!=0)board.V[i+2]=cfg.V[i+2];
   for(int i=0;i<4;i++)if((calMask&(1<<i))!=0){
    board.V[i+2]=cfg.V[i+2];board.V[i+13]=cfg.V[i+13];
   }
   board.Validate();cfg=board;
  }
  void Calibration(){
   PageTitle(body,"磁轴行程校准","直接修改各键满程即可调整左杆幅度。自动测量或实时预览时，请将键盘直连电脑。");
   KeyboardCard();
   var top=Card(body);
   var row=Stack(top,true);
   all=B(row,"重新测全部",()=>StartMu(-1),Teal,White);
   watch=B(row,"实时预览",()=>StartMu(-2));stop=B(row,"停止读取",()=>StopLocal());
   retryStep=B(row,"重测当前键",()=>{
    if(sample==null||mu==null)return;
    NextKey(sample.Key,time.ElapsedMilliseconds);FocusCalibration();
   });
   baseline=B(row,"恢复 Mu68 实测值",()=>{if(!Ask("恢复 Mu68 四键的实测位置和最大值 40？"))return;InvalidateCalibration();var d=new Profile();for(int i=0;i<4;i++){cfg.V[i+2]=d.V[i+2];cfg.V[i+13]=d.V[i+13];}calMask=15;
    calOnly=calOnly||!dirty;dirty=true;ShowPage(2);Note("已恢复实测值，尚未写入。");});
   calMsg=T(top,"手动输入满程，或点击重测自动获取。",16,Teal,true);calMsg.Margin=M(0,14,0,0);
   calNote=T(top,"满程越小，达到满推所需的按压越浅。实测最大值为 40 时，设置超过 40 可能无法满推。",13,Muted);calNote.Margin=M(0,8);
   var g=GridCols(body,0,12,0,12,0,12,0);
   for(int j=0;j<4;j++){
    int i=j;var col=At(g,i*2);var card=Card(col);var title=GridCols(card,0,-1);
    T(At(title,0),names[i].ToString(),25,Ink,true);
    calNums[i]=T(At(title,1),"—",17,Teal,true);
    meters[i]=Add(card,new ProgressBar{Height=8,Background=Pearl,BorderThickness=M(),Foreground=Teal,Margin=M(0,14,0,14)});
    calPeaks[i]=T(card,"",14,Ink,true);
    AddPeakEditor(card,i);
    calIds[i]=T(card,"",12,Muted);calIds[i].Margin=M(0,6,0,14);
    retries[i]=B(card,"重测 "+names[i],()=>StartMu(i),Pale,Teal);retries[i].Margin=M();
   }
   var info=Card(body);
   AddPeakBatch(info);
   Hint(info,"校准可选。单键重测只更新该键，其他按键沿用当前参数。");
   Hint(info,"按提示慢慢压到底，再完全松开。读数 1 也会输出，请在预览中确认按键彻底松开时是否回到 0。校准程序不会改写键盘。");
   customMatrix=Add(info,new Expander{Header="高级设置   ·   手动调整传感器矩阵编号",Margin=M(0,12)});
   var editor=new StackPanel();customMatrix.Content=editor;
   var entry=Stack(editor,true);entry.Margin=M(0,10,0,3);
   var numbers=new TextBox[4];
   for(int i=0;i<4;i++){
    T(entry,names[i].ToString(),13,Teal,true).Margin=M(0,0,6);
    numbers[i]=Add(entry,new TextBox{Text=cfg.V[13+i].ToString(),Width=75,Padding=M(5),Margin=M(0,0,13),BorderBrush=Line});
   }
   B(entry,"更新这四项",()=>{
    var v=Profile.Parse(cfg.Encode());
    for(int i=0;i<4;i++){int id;if(!int.TryParse(numbers[i].Text,out id)||id<0||id>65535)throw new Exception("请输入 0 到 65535 的编号。");v.V[13+i]=id;}
    v.Validate();InvalidateCalibration();cfg=v;ShowPage(2);Changed();
   },Pale,Teal);
   Hint(editor,"Mu68 为行号 × 256 + 列号，IROK 为 32768 + 键号。65535 表示未分配。换键盘后请重新测全部。");
   PaintCal();
  }
  void PaintCal(){
   if(page!=2||calMsg==null)return;
   bool running=mu!=null;
   if(peakBatch!=null)peakBatch.IsEnabled=!running;
   bool valid=peakErrors==0;
   customMatrix.IsEnabled=all.IsEnabled=watch.IsEnabled=baseline.IsEnabled=!running&&valid;stop.IsEnabled=running;
   retryStep.IsEnabled=running&&sample!=null;
   for(int i=0;i<4;i++){
    var t=proposed==null?null:proposed[i];int peak=t==null?ActiveSettings[i+2]:t.Peak;int id=t==null?ActiveSettings[i+13]:t.Id;
    calNums[i].Text=running?raw[i].ToString():"—";
    meters[i].Maximum=peak;meters[i].Value=running?Math.Min(raw[i],peak):0;
    if(peakRows[i]!=null)peakRows[i].IsEnabled=!running;
    calPeaks[i].Text=t!=null?"已测峰值  "+peak:running?String.Format("行程比例  {0:0.#}%",100.0*Math.Min(raw[i],peak)/peak):"满程  ·  2–255";
    calIds[i].Text=id==65535?"未分配":IrokTravel.Sensor(id)?"IROK 键号  "+(id-IrokTravel.None):String.Format("{0} 行  {1} 列    ·    {2}",id/256,id%256,id);
    if(!running&&ChangeModel){calIds[i].Text="键盘型号与配置不同";}
    retries[i].IsEnabled=!running&&valid&&!ChangeModel;
   }
  }
  void StartMu(int index){
   if(mu!=null||busy)return;
   if(index!=-2)InvalidateCalibration();
   try{
    OpenTravel(index);
    allKeys=index==-1;proposed=new PointData[4];Array.Clear(raw,0,4);
    if(index==-2){sample=null;calMsg.Text="正在读取真实行程，试按 W、A、S、D";calNote.Text="预览不会更新校准值。按 Esc 或点击停止读取结束。";}
    else NextKey(allKeys?0:index,time.ElapsedMilliseconds);
    if(index==-2&&mu.Irok)calNote.Text="IROK 每帧只报告一个键。这里仅显示实测值，组合键方向辅助见“输入测试”。";
    PaintCal();Controls();
    if(sample!=null)FocusCalibration();
   }catch(Exception ex){StopLocal();Note(ex.Message,true);}
  }
  void FocusCalibration(){
   calibrationFocus=true;
   InputMethod.SetIsInputMethodEnabled(scroller,false);
   Keyboard.Focus(scroller);
  }
  void NextKey(int i,long now,string retry=null){
   sample=new TravelCapture(i,now);Array.Clear(raw,0,4);
   calMsg.Text=(allKeys?(i+1)+" / 4    ":"单键重测    ")+"慢慢按到底并松开  "+names[i];
   calNote.Foreground=retry==null?Muted:Gold;
   calNote.Text=retry==null?"每次只按指定的一键，约一秒内完成按下和松开。看到下一键提示再继续。":
       retry+"。请松开全部按键，再慢按 "+names[i]+" 到底并松开。";
   if(retry==null && i>0 && proposed[i-1]!=null && proposed[i-1].KeyUpReturn)
    calNote.Text="已确认 "+names[i-1]+" 松开，行程末帧为 "+proposed[i-1].Zero+"。请继续测 "+names[i]+"。";
   PaintCal();
  }
  void StopLocal(){
   var d=mu;mu=null;sample=null;proposed=null;liveSettings=null;
   if(calibrationFocus){scroller.ClearValue(InputMethod.IsInputMethodEnabledProperty);calibrationFocus=false;}
   if(d!=null)d.Dispose();
   Array.Clear(raw,0,4);
   if(page==2&&calMsg!=null&&d!=null){
    calMsg.Text="已停止采集";calNote.Foreground=Muted;calNote.Text="此前的编辑和校准值已保留。";PaintCal();
   }
   if(testing){testing=false;SetRaw(false);ClearTest();RefreshTest();Note("预览已停止，再次点击键鼠预览或磁轴预览可继续测试。");}
   if(d!=null&&d.StopFailed)Note("键盘行程读取未能正常结束，请重新连接键盘。",true);
   Controls();
  }
  void ApplyTravel(int id,int value,long now){
   if(id==65535)return;
   for(int i=0;i<4;i++)if(ActiveSettings[i+13]==id){
    if(testing&&protectRelease)releases.Sample(i,raw[i],value,now);
    raw[i]=value;
   }
  }
  CalibrationProof FinishProof(int touched,string path,Action<string> present){
   if(!allKeys||touched!=15)return null;
   present(path);
   return CalibrationProof.Complete(path,proposed);
  }
  void ReadTravel(){
   long now=time.ElapsedMilliseconds;
   if(now>expire||!IsActive){StopLocal();Note("行程读取已暂停。");return;}
   int jRead=0;
   for(;jRead<MuDevice.InputCapacity&&mu.TryRead();jRead++){
    int id,value;
    if(mu.Irok){
     if(IrokTravel.Decode(mu.Packet,out id,out value))IrokFrame(id,value,now);
    }else if(MuDevice.Decode(mu.Packet,out id,out value))HandleTravel(id,value,now);
   }
   if(mu.Irok&&lastIrokFrame<0&&now>expire-132000)throw new InvalidOperationException("未收到 IROK 行程报告。请关闭网页驱动并重新连接键盘。");
   if(mu.Irok&&lastIrokFrame>=0&&now-lastIrokFrame>500)throw new InvalidOperationException("IROK 行程读取中断，请重新开始。");
   if(testing&&!mu.Irok&&jRead<MuDevice.InputCapacity)RecoverTravel(now);
   if(page!=2)return;
   PaintCal();
   if(sample==null||jRead>=MuDevice.InputCapacity)return;
   // Only the key currently being calibrated is checked while this window is active.
   sample.ObserveTarget(GetAsyncKeyState(names[sample.Key])<0,now);
   AdvanceCalibration(now,mu.Path,MuDevice.AssertPresent);
  }
  void HandleTravel(int id,int value,long now){
   ApplyTravel(id,value,now);
   if(sample==null)return;
   sample.Feed(id,value,now,proposed);
   if(id==sample.Sensor)raw[sample.Key]=value;
  }
  void AdvanceCalibration(long now,string path,Action<string> present){
   int key=sample.Key;
   string retry=sample.RetryReason(now);
   if(retry!=null){NextKey(key,now,retry);return;}
   if(sample.Sensor<0&&!sample.Verified){
    if(now-sample.BeginAt>=6000&&calNote.Foreground!=Gold)
     calNote.Text="等待 "+names[key]+"。若按下后仍无响应，请确认键盘已直连电脑并关闭其他键盘调试工具。";
    return;
   }
   calNote.Foreground=Muted;
   calNote.Text=String.Format("峰值  {0}      不同读数  {1}      {2}",sample.Peak,sample.Values.Count,
    !sample.Verified?"等待 "+names[key]+" 按键信号":sample.Sensor<0?"等待行程数据":sample.UpAt>=0?"已收到松开，正在检查回程":"已收到 "+names[key]+"，请完全松开");
   var point=sample.Finish(now);
   if(point==null)return;
   proposed[key]=point;
   if(allKeys&&key<3){NextKey(key+1,now);return;}
   var copy=Profile.Parse(cfg.Encode());int touched=0;
   for(int i=0;i<4;i++)if(proposed[i]!=null){copy.V[i+2]=proposed[i].Peak;copy.V[i+13]=proposed[i].Id;touched|=1<<i;}
   copy.Validate();
   CalibrationProof completed=FinishProof(touched,path,present);
   cfg=copy;calMask|=touched;calOnly=calOnly||!dirty;dirty=true;
   proof=completed;
   StopLocal();ShowPage(2);calMsg.Text=(allKeys?"四键":names[key].ToString())+"校准完成";
   calNote.Text="校准值已更新，可临时应用或直接保存到板子。";
   Note("校准已完成，尚未写入。");
  }
 }
}

