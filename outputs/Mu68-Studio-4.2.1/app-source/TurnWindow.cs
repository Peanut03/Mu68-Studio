using System;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Mu68Calibration {
 sealed partial class Studio {
  TurnReference turnCache;
  int turnDpi;
  void OpenTurns(){
   if(busy||polling){Note("请等待板端读取完成后再试。");return;}
   StopLocal();StopMonitor();
   var reference=turnCache!=null&&turnDpi==cfg.V[0]?turnCache.Copy():TurnReference.Read(cfg.V[0]);
   var window=new TurnWindow(this,cfg.V,reference);
   if(window.ShowDialog()!=true){Note("已退出全屏校准，当前配置保持不变。");return;}
   turnCache=window.Reference.Copy();turnDpi=cfg.V[0];
   if(AdoptTurnSettings(window.Values)){
    ShowPage(0);
    Note("已更新右杆编辑值，尚未写入板子。可临时应用或直接保存到板子。");
   }else Note("已保留本次对照参数，右杆配置未变。");
  }
  bool AdoptTurnSettings(int[] v){
   bool different=false;
   foreach(int k in new[]{1,9,10,11,12,18})if(cfg.V[k]!=v[k]){cfg.V[k]=v[k];different=true;}
   if(different)Changed();
   return different;
  }

  sealed class TurnWindow:Window {
   const int WM_INPUT=0xff;
   [StructLayout(LayoutKind.Sequential)]struct Area {public int left,top,right,bottom;}
   [StructLayout(LayoutKind.Sequential)]struct Info {public int size;public Area all,work;public int flags;}
   [DllImport("user32.dll")]static extern IntPtr MonitorFromWindow(IntPtr window,uint flag);
   [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool GetMonitorInfo(IntPtr h,ref Info i);
   [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
   readonly Grid shell=new Grid{Background=TurnPlot.Night};
   readonly int[] original;
   readonly Stopwatch events=Stopwatch.StartNew();
   readonly TurnPlot plot=new TurnPlot();
   internal readonly TurnTrial Trial=new TurnTrial();
   readonly TextBlock[] metrics=new TextBlock[4];
   readonly TextBox[] fields=new TextBox[7];
   internal readonly Slider[] adjust=new Slider[7];
   TextBlock state,advice,detail,mode,limit,angleLabel,demand;
   readonly TurnReference initial;
   Border sidebar;
   Button start,adopt,fit,tryPeak;
   ColumnDefinition settingsWidth;
   CheckBox measured;
   Studio parent;
   HwndSource hook;
   IntPtr buffer;
   bool running,registered,sync,valid;
   long nextHud,lastPaint;
   internal int[] Values;
   internal TurnReference Reference;
   internal TurnModel Model {get{return plot.Model;}}
   internal TurnWindow(Studio owner,int[] v,TurnReference r) {
    parent=owner;
    original=(int[])v.Clone();Values=(int[])v.Clone();Reference=r.Copy();initial=r.Copy();
    Title="Mu68 Studio   /   全屏视角校准";
    FontFamily=owner.FontFamily;FontSize=14;Resources=(ResourceDictionary)System.Windows.Markup.XamlReader.Parse(Styles);
    WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;
    Background=TurnPlot.Night;Foreground=White;UseLayoutRounding=true;
    if(owner.IsLoaded){Owner=owner;WindowStartupLocation=WindowStartupLocation.CenterOwner;}
    Width=1100;Height=690;Content=shell;
    Build();
    SourceInitialized+=(o,e)=>{
     var h=new WindowInteropHelper(this).Handle;
     var mi=new Info{size=Marshal.SizeOf(typeof(Info))};
     if(GetMonitorInfo(MonitorFromWindow(new WindowInteropHelper(parent).Handle,2),ref mi)
         &&SetWindowPos(h,IntPtr.Zero,mi.all.left,mi.all.top,mi.all.right-mi.all.left,mi.all.bottom-mi.all.top,0x14))return;
     WindowState=WindowState.Maximized;
    };
    SizeChanged+=(o,e)=>ResizeControls();
    PreviewKeyDown+=OnHotkey;
    Deactivated+=(o,e)=>{if(running)Pause("切换窗口后已暂停。按空格重新开始。");};
    Closing+=(o,e)=>EndCapture();
    Closed+=(o,e)=>EndCapture();
   }
   void Build(){
    shell.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
    shell.RowDefinitions.Add(new RowDefinition());
    shell.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
    var head=GridCols(shell,-1,0,-1);head.Margin=M(26,15,19,14);
    T(At(head,0),"视角校准",22,White,true).Margin=M(0,0,18);
    state=T(At(head,1),"",14,TurnPlot.Sky,true);
    var buttons=At(head,2,true);
    start=B(buttons,"开始测试   Space",Toggle,TurnPlot.Mint,Ink);
    B(buttons,"退出   Esc",()=>Close(),TurnPlot.Surface,White);
    var middle=GridCols(shell,0,-1);Grid.SetRow(middle,1);middle.Margin=M(22,0,22,0);
    settingsWidth=middle.ColumnDefinitions[1];
    var main=Add(middle,new Grid());
    main.RowDefinitions.Add(new RowDefinition());
    main.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
    Add(main,plot);
    var bottom=GridCols(main,0,0,0,0);Grid.SetRow(bottom,1);
    bottom.Margin=M(0,12,0,0);
    for(int i=0;i<4;i++){
     var p=new StackPanel();
     var box=Box(bottom,p,TurnPlot.Surface,TurnPlot.GridInk,10,11);
     Grid.SetColumn(box,i);box.Margin=M(i==0?0:4,0,i==3?0:4,0);
     var metricTitle=T(p,new[]{"落点偏差","最大偏差","限速帧占比","右杆幅度"}[i],12.5,TurnPlot.Sky);
     if(i==3)angleLabel=metricTitle;
     metrics[i]=T(p,"—",19,White,true);metrics[i].Margin=M(0,3);
    }
    var layout=new Grid();
    sidebar=Box(middle,layout,White,Line,14,0);
    Grid.SetColumn(sidebar,1);sidebar.Margin=M(16,0,0,0);
    layout.RowDefinitions.Add(new RowDefinition());layout.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
    var form=new StackPanel{Margin=M(18,16,18,4)};
    Add(layout,new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
      HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=form});
    T(form,"右杆调节",16,Ink,true);
    Field(form,4,"右杆灵敏度",Values[18]/100.0,"×");
    SliderFor(form,4,.1,5,.01,Teal);
    Field(form,5,"基准满速",Values[1]/10.0,"cm/s");
    SliderFor(form,5,2,150,.1,Teal);
    mode=T(form,"",12.5,Muted);mode.Margin=M(0,4,0,0);
    demand=T(form,"",13,Gold,true);demand.LineHeight=20;demand.Margin=M(0,5,0,0);
    var actions=Stack(form,true);actions.Margin=M(0,10,0,4);
    fit=B(actions,"试用匹配倍率",Fit,Pale,Teal);
    B(actions,"恢复原值",Restore,Pearl,Ink);
    advice=T(form,"",13,Teal,true);advice.Margin=M(0,4,0,4);
    detail=T(form,"",12.5,Muted);detail.LineHeight=19;
    Divider(form);
    var previewBar=GridCols(form,0,-1);
    T(At(previewBar,0),"游戏转速模拟",16,Ink,true);
    tryPeak=B(At(previewBar,1),"按本轮峰值试算",PreviewPeak,Orange,Gold);
    tryPeak.Margin=M();tryPeak.MinHeight=29;tryPeak.Padding=M(10,4,10,4);
    tryPeak.ToolTip="试算一组能容纳本轮峰速的线性参数。会更改本页的模拟角速度和右杆编辑值，游戏实际转速保持不变。";
    Field(form,6,"满推角速度",Reference.Yaw,"°/s");
    SliderFor(form,6,30,2000,1,Gold);
    T(form,"橙色滑杆只改变模拟转速，不会修改游戏。也可输入稳定转动的圈数和用时来换算。",12.5,Muted).Margin=M(0,4,0,3);
    Field(form,1,"水平转动",Reference.Turns,"圈");
    Field(form,2,"总用时",Reference.Seconds,"秒");
    Field(form,3,"垂直 / 水平",Reference.PitchPercent,"%");
    fields[3].ToolTip="垂直转速 ÷ 水平转速。未知时先假设相同。仅用于预览。";
    measured=Add(form,new CheckBox{Content="圈数和用时来自实测",Foreground=Ink,FontSize=13,
      IsChecked=Reference.Measured,Margin=M(0,9,0,1),VerticalContentAlignment=VerticalAlignment.Center});
    measured.Click+=(o,e)=>RefreshValues();
    limit=T(form,"",13,Gold,true);limit.Margin=M(0,8,0,0);
    Divider(form);
    T(form,"原生鼠标",16,Ink,true);
    T(form,Reference.Source,12.5,Muted).Margin=M(0,5,0,4);
    Field(form,0,"转一圈的距离",Reference.Cm360,"cm");
    var footer=Add(layout,new StackPanel{Margin=M(18,10,18,15)});Grid.SetRow(footer,1);
    adopt=B(footer,"采用到双摇杆",Accept,Teal,White);adopt.Margin=M();
    T(footer,"只更新编辑值，不自动写入板子",12,Muted).Margin=M(0,6);
    var footerRow=GridCols(shell,0,-1);Grid.SetRow(footerRow,2);footerRow.Margin=M(26,13,26,15);
    T(At(footerRow,0),"Space  开始或暂停     R  重测     + / −  灵敏度     Esc  退出",13,TurnPlot.Sky);
    T(At(footerRow,1),"本地模拟   ·   1 ms 分帧   ·   速度取最近 50 ms",12,TurnPlot.Sky);
    RefreshValues();ResizeControls();
   }
   void ResizeControls(){
    sidebar.Visibility=running?Visibility.Collapsed:Visibility.Visible;
    settingsWidth.Width=new GridLength(running?0:Math.Max(346,Math.Min(424,ActualWidth*.32)));
   }
   static void Divider(Panel p){Add(p,new Border{Height=1,Background=Line,Margin=M(0,13,0,12)});}
   void Field(Panel parentPanel,int index,string label,double value,string unit){
    var g=GridCols(parentPanel,0,102,44);g.Margin=M(0,6,0,0);
    T(At(g,0),label,13,Ink);
    var input=fields[index]=Add(At(g,1),new TextBox{Padding=M(6,4,6,4),Foreground=Ink,BorderBrush=Line,
      TextAlignment=TextAlignment.Right,Text=value.ToString(index==4?"0.00":"0.########",CultureInfo.InvariantCulture)});
    T(At(g,2),unit,12,Muted).Margin=M(7);
    input.TextChanged+=(o,e)=>{
     if(sync)return;
     sync=true;
     if(index==6){
      double rate;
      if(Read(input,.006,720000,out rate)){
       double turns=Math.Max(0.01,Math.Min(100,Math.Ceiling(rate/360)));
       if(rate<.6)turns=.01;
       fields[1].Text=Num(turns);fields[2].Text=Num(360*turns/rate);
      }
      measured.IsChecked=false;
     }else if(index==1||index==2){
      double turns,seconds;
      if(Read(fields[1],.01,100,out turns)&&Read(fields[2],.05,600,out seconds))
       fields[6].Text=Num(360*turns/seconds);
     }
     sync=false;RefreshValues();
    };
   }
   static string Num(double n){return n.ToString("0.########",CultureInfo.InvariantCulture);}
   void SliderFor(Panel form,int index,double lo,double hi,double step,Brush color){
    var s=adjust[index]=Add(form,new Slider{Minimum=lo,Maximum=hi,SmallChange=step,LargeChange=step*10,
      TickFrequency=step,IsSnapToTickEnabled=true,Foreground=color,Margin=M(0,3,0,0)});
    s.ValueChanged+=(o,e)=>{
     if(sync)return;
     fields[index].Text=s.Value.ToString(index==4?"0.00":index==5?"0.0":"0",CultureInfo.InvariantCulture);
    };
   }
   static bool Read(TextBox t,double min,double max,out double v){
    bool ok=double.TryParse(t.Text.Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out v)&&v>=min&&v<=max;
    t.Background=ok?White:Orange;
    t.ToolTip=ok?null:"范围 "+min+" 至 "+max;
    return ok;
   }
   static bool Linear(int[] v){return (v.Length<=20||v[20]==0)&&v[9]==0&&v[10]==100&&v[11]==100;}
   internal void RefreshValues(){
    double cm,turns,secs,pitch,gain,baseSpeed,yaw;
    valid=Read(fields[0],.5,1000,out cm)&Read(fields[1],.01,100,out turns)&Read(fields[2],.05,600,out secs)
        &Read(fields[3],1,500,out pitch)&Read(fields[4],.1,5,out gain)&Read(fields[5],2,150,out baseSpeed)
        &Read(fields[6],.006,720000,out yaw);
    start.IsEnabled=adopt.IsEnabled=fit.IsEnabled=valid;
    if(!valid){
     state.Text="请检查橙色输入项";advice.Text="请填写有效的测量值";detail.Text="灵敏度支持 0.10 至 5.00 倍。";
     limit.Text=mode.Text=demand.Text="";tryPeak.IsEnabled=false;return;
    }
    Reference.Cm360=cm;Reference.Turns=turns;Reference.Seconds=secs;
    Reference.PitchPercent=pitch;Reference.Measured=measured.IsChecked==true;
    Values[18]=(int)Math.Round(gain*100,MidpointRounding.AwayFromZero);
    Values[1]=(int)Math.Round(baseSpeed*10,MidpointRounding.AwayFromZero);
    sync=true;adjust[4].Value=Values[18]/100.0;adjust[5].Value=Values[1]/10.0;adjust[6].Value=yaw;sync=false;
    double rate=Reference.Yaw,target=Reference.IdealGain(Values),cap=Values[1]*Values[10]/(10.0*Values[18]);
    limit.Text=String.Format("{0}   {1:0.##} °/s   ·   {2:0.##} cm/s 等效上限",Reference.Measured?"实测":"示例",rate,Reference.Limit);
    mode.Text=String.Format("{0}曲线  ·  {1} 帧  ·  当前 {2:0.##} cm/s 满推",parent.cfg.Inverse?"反向":!parent.cfg.HasCurve&&Linear(Values)?"线性":"自定义",(parent.cfg.SignedRc||parent.cfg.Player[0]==3)?1:Values[12],cap);
    fit.IsEnabled=target>=.1&&target<=5;
    advice.Text=String.Format("水平匹配倍率  {0:0.00} ×",target)+(fit.IsEnabled?"":"   ·   超出可调范围");
    detail.Text=(!fit.IsEnabled?"请先调整基准满速。":
     "试用时重置基础曲线与采样，保留右杆曲线和反死区。")+
     (pitch!=100?"水平与垂直速度不同，单一倍率只能优先匹配水平。":
     "增大倍率会提前满推，增大基准满速会减慢中低速。");
    Fresh(!running);
   }
   internal void Fit(){
    if(!valid||!fit.IsEnabled)return;
    Values[9]=0;Values[10]=Values[11]=100;Values[12]=1;
    sync=true;fields[4].Text=(Math.Round(Reference.IdealGain(Values)*100,MidpointRounding.AwayFromZero)/100).ToString("0.00",CultureInfo.InvariantCulture);
    sync=false;RefreshValues();
   }
   internal void PreviewPeak(){
    if(!valid||running||!Trial.Available||Model.PeakCm<=0)return;
    // Set a hypothetical speed ceiling, leaving a small margin for
    // quantization. Never claim that the game can actually reach this rate.
    double speed=Math.Max(Model.PeakCm,Model.RequiredYaw*Reference.Cm360/360);
    int base10=(int)Math.Max(20,Math.Min(1500,Math.Ceiling(speed*10)));
    int gain=(int)Math.Min(100,Math.Floor(10*base10/speed));
    if(gain<10){demand.Text="这轮峰值超出可调范围，请检查鼠标上报是否合并，再重测。";return;}
    double rate=360*base10*10/(gain*Reference.Cm360);
    if(rate>720000){demand.Text="这轮峰值超出模拟范围，请重新测量。";return;}
    sync=true;
    fields[5].Text=Num(base10/10.0);fields[4].Text=(gain*.01).ToString("0.00",CultureInfo.InvariantCulture);
    Values[9]=0;Values[10]=Values[11]=100;Values[12]=1;
    double turns=Math.Max(1,Math.Min(100,Math.Ceiling(rate/360)));
    fields[1].Text=Num(turns);fields[2].Text=Num(360*turns/rate);fields[6].Text=Num(rate);
    measured.IsChecked=false;sync=false;
    RefreshValues();
    plot.Notice="峰值试算仅供对照，游戏实际转速未变。";
    state.Text="峰值试算   ·   假设满推 "+rate.ToString("0.0")+" °/s   ·   游戏未修改";
    Draw(true);
   }
   internal void Restore(){
    Values=(int[])original.Clone();
    sync=true;
    fields[4].Text=(Values[18]/100.0).ToString("0.00",CultureInfo.InvariantCulture);
    fields[5].Text=Num(Values[1]/10.0);
    fields[0].Text=Num(initial.Cm360);fields[1].Text=Num(initial.Turns);fields[2].Text=Num(initial.Seconds);
    fields[3].Text=Num(initial.PitchPercent);fields[6].Text=Num(initial.Yaw);
    measured.IsChecked=initial.Measured;sync=false;
    RefreshValues();
   }
   void Accept(){
    if(!valid||running)return;
    if(!Reference.Measured&&!Ask("右杆转速尚未标记为实测。仍要采用当前右杆参数到编辑区吗？"))return;
    DialogResult=true;
   }
   internal void Fresh(bool replay=false){
    if(!replay)Trial.Clear();
    plot.Model=new TurnModel(Values,Reference,parent.cfg);plot.Notice=null;
    if(replay)Trial.Replay(plot.Model);
    UpdateState();Draw(true);
   }
   void UpdateState(){
    plot.HasTrial=Trial.Available||Trial.Full;
    angleLabel.Text=!running&&plot.HasTrial?"右杆峰值":"右杆幅度";
    tryPeak.IsEnabled=valid&&!running&&Trial.Available&&Model.PeakCm>0;
    if(!running){
     demand.Text=Model.PeakCm==0?"暂停后会显示本轮的速度需求。":
       String.Format("1 ms 峰值 {0:0.0} cm/s，约需 {1:0} °/s。",Model.PeakCm,Math.Ceiling(Model.RequiredYaw))+
       (Model.RequiredYaw>Reference.Yaw+.001?"超过模拟上限，仅调灵敏度无法追平。":
        Model.Clipped>0?"当前倍率提前满推，可试用匹配倍率。":"在模拟转速范围内。");
     demand.Foreground=Model.RequiredYaw>Reference.Yaw+.001?Gold:Teal;
    }
    state.Text=(running?"移动鼠标   ·   R 重测":Trial.Available?"同一轨迹复算":"水平转角对照")+"   ·   "+(Reference.Measured?"实测满推":"示例满推，待实测")
       +String.Format("   ·   {0:0.0} °/s   ·   {1:0.00} ×",Reference.Yaw,Values[18]*.01);
    state.Foreground=Reference.Measured?TurnPlot.Mint:TurnPlot.Amber;
   }
   internal void Draw(bool force){
    long now=events.ElapsedMilliseconds;
    if(force||now>=nextHud){
     metrics[0].Text=Model.Error.ToString("0.00")+"°";
     metrics[1].Text=Model.PeakError.ToString("0.00")+"°";
     metrics[2].Text=(Model.Moving==0?0:100.0*Model.Clipped/Model.Moving).ToString("0.0")+"%";
     metrics[2].Foreground=Model.Clipped>0?TurnPlot.Amber:White;
     metrics[3].Text=(Math.Min(1,running?Model.Deflection:Model.PeakDeflection)*100).ToString("0.0")+"%";
     nextHud=now+40;
    }
    plot.InvalidateVisual();
   }
   void OnHotkey(object o,KeyEventArgs e){
    if(e.Key==Key.Escape){e.Handled=true;Close();return;}
    bool plus=e.Key==Key.Add||e.Key==Key.OemPlus,minus=e.Key==Key.Subtract||e.Key==Key.OemMinus;
    if((plus||minus)&&valid&&(running||!(e.OriginalSource is TextBox))){
     e.Handled=true;
     double next=Math.Max(10,Math.Min(500,Values[18]+(plus?5:-5)))/100.0;
     if(running){
      // End the old stroke before changing gain, then replay exactly that
      // stroke. Never compare two gain settings within a single path.
      Pause(null);
     }
     fields[4].Text=next.ToString("0.00",CultureInfo.InvariantCulture);
     return;
    }
    if(e.IsRepeat&&(e.Key==Key.Space||e.Key==Key.R)){e.Handled=true;return;}
    if(e.Key==Key.Space){e.Handled=true;Toggle();}
    else if(e.Key==Key.R&&running){e.Handled=true;Fresh();}
    else if(e.Key==Key.Enter&&e.OriginalSource is TextBox){e.Handled=true;Keyboard.Focus(start);}
   }
   void Toggle(){
    if(running){Pause(null);return;}
    if(!valid||!IsActive)return;
    try{
     var handle=new WindowInteropHelper(this).Handle;
     hook=HwndSource.FromHwnd(handle);buffer=Marshal.AllocHGlobal(96);
     hook.AddHook(MouseInput);
     registered=RegisterRawInputDevices(new[]{new RawDevice{page=1,usage=2,window=handle}},1,(uint)Marshal.SizeOf(typeof(RawDevice)));
     if(!registered)throw new InvalidOperationException("无法读取鼠标原始位移，请重试。");
     running=true;plot.Running=true;start.Content="暂停   Space";Cursor=Cursors.None;ForceCursor=true;
     Keyboard.Focus(start);ResizeControls();Fresh();
     CompositionTarget.Rendering+=RenderFrame;
    }catch(Exception ex){Pause(ex.Message);}
   }
   IntPtr MouseInput(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
    if(msg!=WM_INPUT||wp!=IntPtr.Zero||!running||!IsActive)return IntPtr.Zero;
    uint n=96,h=(uint)(8+2*IntPtr.Size);
    uint bytes=GetRawInputData(lp,0x10000003,buffer,ref n,h);
    if(bytes<h+24||bytes>96||Marshal.ReadInt32(buffer)!=0)return IntPtr.Zero;
    int offset=(int)h;
    if((Marshal.ReadInt16(buffer,offset)&1)==0)
     Trial.Input(Model,events.ElapsedMilliseconds,Marshal.ReadInt32(buffer,offset+12),Marshal.ReadInt32(buffer,offset+16));
    return IntPtr.Zero;
   }
   void RenderFrame(object sender,EventArgs args){
    if(!running)return;
    if(!IsActive){Pause("已暂停。按空格重新开始。");return;}
    long now=events.ElapsedMilliseconds;
    if(now==lastPaint)return;
    lastPaint=now;Model.Advance(now);Draw(false);
   }
   void Pause(string notice){
    if(running)Trial.Stop(Model,events.ElapsedMilliseconds);
    if(Trial.Full)notice="本轮轨迹较长，仅显示结果，重新短测可复算。";
    EndCapture();ResizeControls();plot.Notice=notice;
    UpdateState();start.Content="重新测试   Space";Draw(true);
   }
   void EndCapture(){
    running=false;plot.Running=false;CompositionTarget.Rendering-=RenderFrame;
    if(registered){
     RegisterRawInputDevices(new[]{new RawDevice{page=1,usage=2,flags=1}},1,(uint)Marshal.SizeOf(typeof(RawDevice)));
     registered=false;
    }
    if(hook!=null&&!hook.IsDisposed)hook.RemoveHook(MouseInput);
    hook=null;
    if(buffer!=IntPtr.Zero){Marshal.FreeHGlobal(buffer);buffer=IntPtr.Zero;}
    ForceCursor=false;Cursor=null;
   }
  }
 }
}
