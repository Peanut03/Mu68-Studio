using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Threading.Tasks;

namespace Mu68Calibration {
 sealed partial class Studio {
  static double Norm(int h){return (h-512)/(h<512?512.0:511.0);}
  ControllerView controller;
  TestReadings readings;
  Button desk,measure,boardTools,analogTest;
  ComboBox previewChoice;
  bool testing,monitorBoard,polling,previewObs;
  readonly ButtonLatches latches=new ButtonLatches();
  bool lt {get{return (latches.Active&ButtonModes.Bit(33))!=0;}}
  readonly bool[] held=new bool[135];
  readonly long[] pulseEnds=new long[135];
  long nextPoll,prevTest;
  int dx,dy;
  string modeInfo="";
  void OpenTests(){
   ShowPage(3);
   if(IsActive)StartPreview(false);
  }
  void Tests(){
   var bar=GridCols(body,0,-1);
   T(At(bar,0),"输入测试",25,Ink,true);
   var row=At(bar,1,true);
   previewChoice=Choose(row,new[]{"玩家映射","观战映射"},previewObs?1:0,n=>{
    previewObs=n==1;ClearTest();RefreshTest();
    if(testing)Keyboard.Focus(scroller);
   },112);
   previewChoice.Margin=M(0,0,10);
   B(row,"全屏校准",OpenTurns,Pale,Teal).ToolTip="用原始鼠标位移比较两种视角的转角和转速";
   desk=B(row,"键鼠预览",()=>StartPreview(false));
   analogTest=B(row,"磁轴预览",()=>StartPreview(true));
   measure=B(row,"板端监测",Monitor);
   boardTools=B(row,"板上工具 ▾",OpenBoardTools);boardTools.Margin=M();
   var menu=new ContextMenu{FontFamily=FontFamily,FontSize=14,Foreground=Ink};
   foreach(var entry in new[]{"板上自检","切换到玩家","切换到观战","复位输出"}){
    string command=entry;
    var item=new MenuItem{Header=command,Padding=M(12,6,12,6)};
    item.Click+=(o,e)=>Guard(()=>{
     StopLocal();
     if(command=="板上自检")SelfCheck();
     else Switch(command=="切换到玩家"?'P':command=="切换到观战"?'O':'R');
    });
    menu.Items.Add(item);
   }
   boardTools.ContextMenu=menu;
   var split=GridCols(body,0,14,0);split.Margin=M(0,14);
   var column=split.ColumnDefinitions[2];
   column.Width=new GridLength(.68,GridUnitType.Star);column.MinWidth=332;column.MaxWidth=480;
   var left=new Grid();
   Box(split,left,White,Line,12,8);
   left.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
   left.RowDefinitions.Add(new RowDefinition());
   var heading=GridCols(left,0,-1);heading.Margin=M(9,6,9,0);
   T(At(heading,0),"手柄响应",16,Ink,true);
   var options=At(heading,1,true);
   var state=T(options,"",13,Muted,true);
   releaseOption=Add(options,new CheckBox{Content="松开保护",IsChecked=protectRelease,Foreground=Ink,FontSize=13,
    VerticalAlignment=VerticalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,
    Margin=M(14,0,0),ToolTip="仅在数字按键松开后检查残留行程。若需观察磁轴原始回程，可关闭。"});
   releaseOption.Click+=(o,e)=>{protectRelease=releaseOption.IsChecked==true;releases.CancelDepths();Keyboard.Focus(scroller);};
   clearPreview=B(options,"清零",ResetPreview,Pale,Teal);
   clearPreview.Padding=M(10,3,10,3);clearPreview.MinHeight=26;clearPreview.Margin=M(12);
   clearPreview.ToolTip="全部松开后点击，清空本地预览，不修改校准值和板上配置。";
   readings=new TestReadings(split,state);
   readings.SizeFor(scroller.ActualHeight);
   controller=Add(left,new ControllerView{Focusable=false,Cursor=Cursors.Cross});
   Grid.SetRow(controller,1);
   System.Windows.Automation.AutomationProperties.SetName(controller,"手柄输出");
   foreach(var area in new FrameworkElement[]{controller,readings.disks[0],readings.disks[1]}){
    area.PreviewMouseWheel+=(o,e)=>{if(testing)e.Handled=true;};
    area.PreviewMouseDown+=(o,e)=>{if(testing){Keyboard.Focus(scroller);e.Handled=true;}};
    area.PreviewMouseUp+=(o,e)=>{if(testing)e.Handled=true;};
   }
   BuildTrace();ClearTest();RefreshTest();
   Note("选择键鼠预览后按键。鼠标按钮可在手柄图或摇杆圆盘内测试。");
  }
  void Display(int x,int y,int z,int rz,int bits,int hat,bool l,bool r){
   controller.Show(x,y,z,rz,bits,hat,l,r);
   readings.Show(controller,raw);
  }
  void OpenBoardTools(){
   boardTools.ContextMenu.PlacementTarget=boardTools;
   boardTools.ContextMenu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;
   boardTools.ContextMenu.IsOpen=true;
  }
  static void SelectTest(Button b,string label,bool active){
   b.Content=active?(label=="板端监测"?"停止监测":label=="键鼠预览"?"停止键鼠预览":"停止磁轴预览"):label;
   b.Width=label=="板端监测"?86:118;
   b.Background=active?Teal:White;b.BorderBrush=active?Teal:Line;
   b.Foreground=active?White:Ink;
   b.ToolTip=active?"停止"+label:"开始"+label;
  }
  void RefreshTest(){
   if(page!=3||desk==null)return;
   bool sub=testing&&mu!=null;
   SelectTest(desk,"键鼠预览",testing&&!sub);
   SelectTest(analogTest,"磁轴预览",sub);
   SelectTest(measure,"板端监测",monitorBoard);
   measure.IsEnabled=dev!=null;
   previewChoice.IsEnabled=!monitorBoard;
   boardTools.IsEnabled=dev!=null&&!monitorBoard;
   clearPreview.Visibility=testing?Visibility.Visible:Visibility.Collapsed;
   releaseOption.Visibility=sub?Visibility.Visible:Visibility.Collapsed;
   readings.Mode(testing,sub,monitorBoard);
   if(testing)Note((sub?"磁轴预览":"键鼠预览")+"中   ·   按键查看手柄响应，请在手柄图或圆盘内点击鼠标。切出窗口自动停止。");
   Controls();
  }
  void Switch(char cmd){
   Run(()=>{dev.Mode(cmd);return dev.Axes();},a=>{BoardDisplay(a);Note((cmd=='R'?"已复位输出。  ":"")+modeInfo);});
  }
  void SelfCheck(){
   ClearTest();
   Note("正在核对板上行程、按键和鼠标速度…");
   Run(()=>Diagnostics.Run(dev),s=>Note(s));
  }
  void StopMonitor(){
   if(!monitorBoard)return;
   monitorBoard=false;ClearTest();RefreshTest();Note("板端监测已停止。");
  }
  void Monitor(){
   if(monitorBoard){StopMonitor();return;}
   StopLocal();ClearTest();modeInfo="";monitorBoard=true;nextPoll=0;
   RefreshTest();Note("正在读取板上手柄输出…");
  }
  void BoardDisplay(long[] a){
   for(int i=0;i<4;i++)raw[i]=(int)a[6+i];
   readings.Board(a,monitorBoard);
   Display((int)a[0],(int)a[1],(int)a[2],(int)a[3],unchecked((int)a[10]),(int)a[11],a[12]!=0,a[13]!=0);
   string updated=(a[15]>0?"观战":"玩家")+"   ·   扩展坞 "+((a[14]&4)!=0?"已连接":"未连接")+"   ·   键盘 "+((a[14]&1)!=0?"已连接":"未连接")+"   ·   鼠标 "+((a[14]&2)!=0?"已连接":"未连接")+"   ·   行程 "+(a[4]>0?"已连接":"未连接");
   if(updated!=modeInfo&&monitorBoard)Note(updated);modeInfo=updated;
  }
  async void Poll(){
   if(polling||busy||dev==null)return;
   polling=true;Device d=dev;
   try{long[] a=await Task.Run(()=>d.Axes());if(!disposed&&page==3&&monitorBoard&&dev==d)BoardDisplay(a);}
   catch(Exception ex){if(!disposed&&dev==d){StopMonitor();DropDevice();Note(ex.Message,true);RefreshTest();Controls();}}
   finally{polling=false;}
  }
  void ClearTest(){
   ClearPreviewRamps();
   if(tracePanel!=null)tracePanel.Visibility=Visibility.Collapsed;traceTime=-1;traceN=0;
   releases.Clear();latches.Clear();mouseModel=new MouseModel();inputKeys.Clear();dx=dy=0;Array.Clear(raw,0,4);Array.Clear(held,0,held.Length);
   Array.Clear(pulseEnds,0,pulseEnds.Length);
   if(controller!=null){readings.Clear();readings.Mode(testing,testing&&mu!=null,monitorBoard);Display(512,512,512,512,0,-1,false,false);}
  }
  void StartPreview(bool analog){
   if(testing){bool same=analog==(mu!=null);StopLocal();if(same)return;}
   StopMonitor();
   try{
    ClearTest();if(analog)OpenTravel(-2);
    testing=true;prevTest=time.ElapsedTicks;SetRaw(true);RefreshTest();Keyboard.Focus(scroller);
    if(analog&&mu.Irok)Note("IROK 每帧只报告一个键。标为“辅助”的方向按当前最大行程估算。换键盘后请重新测全部。");
   }catch(Exception ex){StopLocal();Note(ex.Message,true);}
  }
  void Press(int source,bool pressedNow){
   if(source<4||source>=held.Length||held[source]==pressedNow)return;
   held[source]=pressedNow;
   // Forced key-up recovery and pulse expiry must clear the device slots too.
   if(!pressedNow&&source<133)foreach(var keys in inputKeys.Values)keys.Down[source]=false;
   if(testing&&mu!=null&&protectRelease){
    int i=Array.IndexOf(MovementKeys,source);
    if(i>=0){
     if(pressedNow)releases.Pressed(i);
     else releases.Released(i,time.ElapsedMilliseconds);
    }
   }
   byte[] map=previewObs?cfg.Observer:cfg.Player;
   latches.Update(map,held,false,time.ElapsedMilliseconds,previewObs);
   if(pressedNow&&testing)readings.Input(source,map[source]);
   // Apply button changes without waiting for the mouse/UI sampling clock.
   if(testing)ShowButtons();
  }
  void OnKey(KeyEventArgs e,bool down){
   var key=e.Key==Key.System?e.SystemKey:e.Key;
   if(mu!=null&&page==2){
    if(key==Key.ImeProcessed)key=e.ImeProcessedKey;
    if(key==Key.Escape&&down){StopLocal();e.Handled=true;return;}
    if(sample!=null&&key>=Key.A&&key<=Key.Z){
     char k=(char)KeyInterop.VirtualKeyFromKey(key);
     if(!down)sample.Lift(k,time.ElapsedMilliseconds);
     else if(!e.IsRepeat)sample.Confirm(k,time.ElapsedMilliseconds);
    }
    if(key==Key.Space||key==Key.Enter||key>=Key.A&&key<=Key.Z)e.Handled=true;
   }else if(testing){
    // The raw keyboard report already handles this key, including both Enter keys.
    if(key==Key.F4&&Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))return;
    e.Handled=true;
   }
  }
  static readonly int[] MovementKeys={26,4,22,7};
  readonly KeyRamp[] previewRamps={new KeyRamp(),new KeyRamp(),new KeyRamp(),new KeyRamp()};
  readonly float[] previewDepth=new float[4];
  void ClearPreviewRamps(){
   for(int i=0;i<4;i++){previewRamps[i].Clear();previewDepth[i]=0;}
  }
  float[] PreviewMovement(int elapsedUs){
   if(mu==null||previewObs||cfg.Ramp==0)return null;
   var settings=ActiveSettings;
   for(int i=0;i<4;i++){
    if(latches.Reset||raw[i]<=0||settings[i+13]==65535||settings[i+2]<=0){
     previewRamps[i].Clear();previewDepth[i]=0;
    }else if(elapsedUs>0){
     // The HID queue is drained in batches. Advance once per timed frame,
     // never once per queued report or per unrelated keyboard/button event.
     previewDepth[i]=previewRamps[i].Step(raw[i],settings[i+2],elapsedUs,cfg.Ramp);
    }
   }
   return previewDepth;
  }
  void ShowButtons(int[] mouse=null,int elapsedUs=0){
   var map=previewObs?cfg.Observer:cfg.Player;
   if(mu==null)for(int i=0;i<4;i++)raw[i]=held[MovementKeys[i]]?cfg.V[2+i]:0;
   if(mu!=null&&mu.Irok)ProjectIrok(time.ElapsedMilliseconds);
   var a=Pad.Evaluate(ActiveSettings,map,held,raw,latches.Output(time.ElapsedMilliseconds),previewObs,PreviewMovement(elapsedUs));
   int z=mouse==null?controller.Z:mouse[0], r=mouse==null?controller.Rz:mouse[1];
   if(latches.Reset||previewObs)z=r=512;
   Display(a[4],a[5],z,r,a[0],a[1],a[2]!=0,a[3]!=0);
  }
  void TestFrame(){
   long t=time.ElapsedTicks;
   int us=(int)Math.Max(1L,Math.Min(int.MaxValue,(t-prevTest)*1000000L/Stopwatch.Frequency));
   prevTest=t;
   TestFrame(us);
  }
  MouseModel mouseModel=new MouseModel();
  void TestFrame(int us){
   long now=time.ElapsedMilliseconds;
   for(int i=4;i<pulseEnds.Length;i++)if(pulseEnds[i]!=0&&now>=pulseEnds[i]){Press(i,false);pulseEnds[i]=0;}
   if(previewObs||latches.Reset)mouseModel=new MouseModel();
   var output=mouseModel.Step(cfg,dx,dy,us);
   if(testing&&!previewObs&&cfg.Player[0]>=2&&tracePanel!=null)TraceMouse(now);
   ShowButtons(output,us);dx=dy=0;
  }
  void Tick(){
   try{
    if(page==6&&perfRunning&&time.ElapsedMilliseconds>=nextPoll){nextPoll=time.ElapsedMilliseconds+40;PollPerformance();}
    if(testing)ReconcileKeys(time.ElapsedMilliseconds);
    if(mu!=null)ReadTravel();
    if(testing){if(!IsActive){StopLocal();return;}TestFrame();}
    if(monitorBoard&&time.ElapsedMilliseconds>=nextPoll){nextPoll=time.ElapsedMilliseconds+24;Poll();}
   }catch(Exception ex){StopLocal();Note(ex.Message,true);}
  }
  [StructLayout(LayoutKind.Sequential)]struct RawDevice{public ushort page,usage;public uint flags;public IntPtr window;}
  [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterRawInputDevices(RawDevice[] p,uint n,uint size);
  [DllImport("user32.dll")]static extern uint GetRawInputData(IntPtr h,uint cmd,IntPtr dst,ref uint size,uint header);
  HwndSource rawWindow;IntPtr rawBuf=IntPtr.Zero;
  static bool RawRegistration(IntPtr window){
   uint flags=window==IntPtr.Zero?1u:0x2000u; // RIDEV_REMOVE or RIDEV_DEVNOTIFY
   return RegisterRawInputDevices(new[]{new RawDevice{page=1,usage=2,flags=flags,window=window},
     new RawDevice{page=1,usage=6,flags=flags,window=window}},2,(uint)Marshal.SizeOf(typeof(RawDevice)));
  }
  void SetRaw(bool start){
   if(start){
    rawWindow=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);rawBuf=Marshal.AllocHGlobal(96);
    rawWindow.AddHook(Receive);
    if(!RawRegistration(rawWindow.Handle))throw new Exception("无法读取当前窗口内的键鼠输入。");
   }else if(rawWindow!=null){
    RawRegistration(IntPtr.Zero);
    if(!rawWindow.IsDisposed)rawWindow.RemoveHook(Receive);rawWindow=null;Marshal.FreeHGlobal(rawBuf);rawBuf=IntPtr.Zero;
   }
  }
  // Keep a held key until the last physical device releases it. The Windows
  // virtual-key state alone cannot identify which keyboard supplied an up.
  sealed class InputKeys {
   internal readonly bool[] Down=new bool[133];
   internal bool PausePrefix;
  }
  readonly Dictionary<IntPtr,InputKeys> inputKeys=new Dictionary<IntPtr,InputKeys>();
  InputKeys KeysFor(IntPtr device){
   InputKeys keys;
   if(!inputKeys.TryGetValue(device,out keys))inputKeys[device]=keys=new InputKeys();
   return keys;
  }
  void ReportKey(InputKeys keys,int source,bool down,int vk=0){
   if(keys.Down[source]==down)return;
   keys.Down[source]=down;
   if(!down)foreach(var other in inputKeys.Values)if(other.Down[source]){
    if(source<128)releases.Track(source,0,false);
    return;
   }
   if(held[source]==down)return;
   if(source<128)releases.Track(source,vk,down);
   Press(source,down);
   if(KeyboardSource.IsPulse(source))pulseEnds[source]=down?time.ElapsedMilliseconds+80:0;
  }
  void RemoveInput(IntPtr device){
   InputKeys keys;
   if(!inputKeys.TryGetValue(device,out keys))return;
   inputKeys.Remove(device);
   for(int i=4;i<keys.Down.Length;i++)if(keys.Down[i])ReportKey(keys,i,false);
   latches.Update(previewObs?cfg.Observer:cfg.Player,held,true,observer:previewObs);
   ClearPreviewRamps();
   if(testing)ShowButtons();
  }
  void KeyboardReport(int scan,int flags,int vk,IntPtr device=default(IntPtr)){
   var keys=KeysFor(device);
   int source=KeyboardSource.Decode(scan,flags,vk,ref keys.PausePrefix);
   if(source<4||source>=128)return;
   ReportKey(keys,source,(flags&1)==0,vk);
  }
  void MouseReport(int flags,int wheel,bool inArea,IntPtr device=default(IntPtr)){
   if(flags==0)return;
   var keys=KeysFor(device);
   // Process downs before ups within the same report for a seamless handoff.
   if(inArea)for(int j=0;j<5;j++)if((flags&(1<<(2*j)))!=0)ReportKey(keys,128+j,true);
   for(int j=0;j<5;j++)if((flags&(2<<(2*j)))!=0)ReportKey(keys,128+j,false);
   if(!previewObs&&cfg.Player[0]==1&&(flags&1024)!=0&&wheel>0){mouseModel.Center=true;return;}
   if(inArea&&(flags&1024)!=0&&wheel!=0){
    int source=wheel>0?133:134;
    Press(source,false);Press(source,true);
    if(ButtonModes.IsToggle((previewObs?cfg.Observer:cfg.Player)[source]))Press(source,false);
    else pulseEnds[source]=time.ElapsedMilliseconds+80;
   }
  }
  IntPtr Receive(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
   if(msg==0xFE&&wp==(IntPtr)2&&testing)RemoveInput(lp); // WM_INPUT_DEVICE_CHANGE, GIDC_REMOVAL
   if(msg!=255||!IsActive||!testing||wp!=IntPtr.Zero)return IntPtr.Zero;
   uint size=96,header=(uint)(8+2*IntPtr.Size);
   uint n=GetRawInputData(lp,0x10000003,rawBuf,ref size,header);
   if(n<header+16||n>96)return IntPtr.Zero;
   int i=(int)header,kind=Marshal.ReadInt32(rawBuf);
   IntPtr device=Marshal.ReadIntPtr(rawBuf,8);
   if(kind==1){
    KeyboardReport((ushort)Marshal.ReadInt16(rawBuf,i),(ushort)Marshal.ReadInt16(rawBuf,i+2),(ushort)Marshal.ReadInt16(rawBuf,i+6),device);
   }else if(kind==0&&n>=header+24){
    if((Marshal.ReadInt16(rawBuf,i)&1)==0){int x=Marshal.ReadInt32(rawBuf,i+12),y=Marshal.ReadInt32(rawBuf,i+16);dx+=x;dy+=y;
     if(!previewObs&&cfg.Player[0]>=2&&tracePanel!=null)CollectTrace(time.ElapsedMilliseconds,x,y);}
    MouseReport((ushort)Marshal.ReadInt16(rawBuf,i+4),Marshal.ReadInt16(rawBuf,i+6),controller.IsMouseOver||readings.disks[0].IsMouseOver||readings.disks[1].IsMouseOver,device);
   }
   return IntPtr.Zero;
  }
 }
}

