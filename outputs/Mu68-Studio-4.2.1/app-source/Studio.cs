using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
[assembly:System.Reflection.AssemblyTitle("Mu68 Studio")]
[assembly:System.Reflection.AssemblyVersion("4.2.1.0")]
namespace Mu68Calibration {
 sealed partial class Studio:Window {
  static SolidColorBrush C(string s){var b=(SolidColorBrush)new BrushConverter().ConvertFromString("#"+s);b.Freeze();return b;}
  static readonly Brush Ink=C("142C3C"),Muted=C("526779"),Line=C("DDE5EB"),Teal=C("007D72"),Pale=C("E0F3F0"),Gold=C("B8521C"),Orange=C("FFF0E6"),Pearl=C("F2F6F9"),White=Brushes.White,Blue=C("2155BD"),Tint=C("E9F0FF");
  static Thickness M(double l=0,double t=0,double r=0,double b=0){return new Thickness(l,t,r,b);}
  static T Add<T>(Panel p,T v) where T:UIElement{p.Children.Add(v);return v;}
  static StackPanel Stack(Panel p,bool row=false){return Add(p,new StackPanel{Orientation=row?Orientation.Horizontal:Orientation.Vertical});}
  static TextBlock T(Panel p,string txt,double size=14,Brush color=null,bool bold=false){
   return Add(p,new TextBlock{Text=txt,FontSize=size,Foreground=color??Ink,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap});
  }
  static Grid GridCols(Panel p,params double[] widths){
   var g=Add(p,new Grid());foreach(double n in widths)g.ColumnDefinitions.Add(new ColumnDefinition{Width=n==-1?GridLength.Auto:n==0?new GridLength(1,GridUnitType.Star):new GridLength(n)});return g;
  }
  static StackPanel At(Grid g,int i,bool row=false){var s=Stack(g,row);Grid.SetColumn(s,i);s.VerticalAlignment=VerticalAlignment.Center;return s;}
  static Border Box(Panel p,UIElement child,Brush fill,Brush edge,double radius=12,double pad=16){
   return Add(p,new Border{CornerRadius=new CornerRadius(radius),Background=fill,BorderBrush=edge,BorderThickness=new Thickness(edge==null?0:1),Padding=new Thickness(pad),Child=child});
  }
  static StackPanel Card(Panel p,double top=12){
   var c=new StackPanel();Box(p,c,White,Line).Margin=M(0,top);return c;
  }
  static Button B(Panel p,string text,Action cb,Brush bg=null,Brush fg=null){
   var b=Add(p,new Button{Background=bg??White,Foreground=fg??Ink,Content=text,Padding=M(14,8,14,8),BorderBrush=bg==null?Line:bg,Margin=M(0,0,7),MinHeight=36,Cursor=Cursors.Hand});
   b.Click+=(o,e)=>Guard(cb);return b;
  }
  static void Guard(Action act){try{act();}catch(Exception ex){MessageBox.Show(ex.Message,"Mu68 Studio",MessageBoxButton.OK,MessageBoxImage.Warning);}}
  static void Hint(Panel p,string s){var a=T(p,s,13,Muted);a.Margin=M(0,7,0,1);a.LineHeight=21;}
  static void PageTitle(Panel p,string h,string note){T(p,h,25,Ink,true);Hint(p,note);}
  static void Section(Panel p,string h){T(p,h,16,Ink,true).Margin=M(0,0,0,6);}
  static ComboBox Choose(Panel p,string[] choices,int sel,Action<int> change,double width=0){
   var c=Add(p,new ComboBox{ItemsSource=choices,SelectedIndex=sel,Padding=M(9,5,7,5),MinHeight=32,MaxDropDownHeight=355,VerticalContentAlignment=VerticalAlignment.Center,Foreground=Ink});
   if(width>0)c.Width=width;
   c.SelectionChanged+=(o,e)=>{if(c.SelectedIndex>=0)change(c.SelectedIndex);};return c;
  }
  static bool Ask(string text){return MessageBox.Show(text,"Mu68 Studio",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)==MessageBoxResult.OK;}
  const string Styles=@"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style TargetType='Button'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
  <Border x:Name='frame' CornerRadius='7' BorderThickness='1' BorderBrush='{TemplateBinding BorderBrush}' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/></Border>
  <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='frame' Property='BorderBrush' Value='#228B82'/><Setter TargetName='frame' Property='Opacity' Value='0.84'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='frame' Property='Opacity' Value='0.68'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='frame' Property='Opacity' Value='0.48'/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='Slider'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Slider'>
  <Grid MinHeight='23'>
    <Border Height='5' CornerRadius='2.5' VerticalAlignment='Center' Background='#DCE5EC' Margin='4,0'/>
    <Track x:Name='PART_Track'>
     <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Grid Background='Transparent'><Border Margin='4,0,-2,0' CornerRadius='2.5' Background='{Binding Foreground,RelativeSource={RelativeSource AncestorType=Slider}}' Height='5' VerticalAlignment='Center'/></Grid></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>
     <Track.Thumb><Thumb Width='15' Height='15' Cursor='Hand'><Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse StrokeThickness='3' Fill='White' Stroke='{Binding Foreground,RelativeSource={RelativeSource AncestorType=Slider}}'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
     <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>
    </Track>
   </Grid></ControlTemplate></Setter.Value></Setter></Style></ResourceDictionary>";
  Profile cfg=ManualLinear.Startup();
  Device dev;
  StackPanel body;
  ScrollViewer scroller;
  Button[] nav=new Button[8];
  Button connection,read,apply,save,import,export,restore;
  TextBlock status,device,summary,crouchNotice;
  bool busy,dirty,disposed;
  int page;
  readonly string[] tabs={"双摇杆","按键映射","磁轴校准","输入测试","设备管理","固件切换","性能监测","输入协议"};
  readonly Stopwatch time=Stopwatch.StartNew();
  readonly DispatcherTimer clock=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(10)};
  public Studio(){
   TitleBar();
   Resources=(ResourceDictionary)XamlReader.Parse(Styles);
   var shell=new Grid{Background=Pearl};Content=shell;
   shell.RowDefinitions.Add(new RowDefinition{Height=new GridLength(72)});
   shell.RowDefinitions.Add(new RowDefinition());
   shell.RowDefinitions.Add(new RowDefinition{Height=new GridLength(76)});
   var head=GridCols(shell,0,-1);head.Background=White;
   var h=At(head,0,true);h.Margin=M(24);
   var logo=new StackPanel();Box(h,logo,Teal,null,10,0).Padding=M(10,5,10,5);T(logo,"M",20,White,true);
   T(h,"Mu68 Studio",21,Ink,true).Margin=M(12,0,16);T(h,"TEENSY  4.1",12,Muted,true);
   keyboardBadge=T(h,"正在识别键盘…",13,Muted,true);keyboardBadge.Margin=M(15);
   keyboardBadge.MaxWidth=184;keyboardBadge.TextWrapping=TextWrapping.NoWrap;keyboardBadge.TextTrimming=TextTrimming.CharacterEllipsis;
   SourceInitialized+=(o,e)=>WatchKeyboard();
   h=At(head,1,true);h.Margin=M(0,0,17);
   device=T(h,"离线编辑",13,Muted);device.Margin=M(0,0,15);connection=B(h,"连接板子",Connect,Ink,White);read=B(h,"读取板上配置",ReadBack);
   var mid=GridCols(shell,164,0);Grid.SetRow(mid,1);
   var rail=Add(mid,new DockPanel{Background=White,LastChildFill=true});
   var lower=new StackPanel{Margin=M(13,12,6,16)};rail.Children.Add(lower);DockPanel.SetDock(lower,Dock.Bottom);
   export=B(lower,"导出配置",Export);import=B(lower,"导入配置",Import);restore=B(lower,"恢复默认",ResetAll);
   foreach(var x in new[]{export,import,restore})x.Margin=M(0,4,7,0);
   var menu=Stack(rail);menu.Margin=M(13,12,6);
   for(int i=0;i<nav.Length;i++){
    int j=i;nav[i]=B(menu,"0"+(j+1)+"   "+tabs[i],()=>{if(j==3)OpenTests();else ShowPage(j);});nav[i].HorizontalContentAlignment=HorizontalAlignment.Left;
    nav[i].MinHeight=36;nav[i].Margin=M(0,0,7,5);nav[i].FontSize=15;
   }
   summary=T(menu,"",13,Muted);summary.Margin=M(12,15,0);summary.LineHeight=23;
   crouchNotice=T(menu,"",12,Gold);crouchNotice.Margin=M(12,12,0);crouchNotice.LineHeight=19;
   crouchNotice.ToolTip="当前板子仍按旧规则输出。更新到 3.6.6 固件后，玩家模式下左 Ctrl 和空格才能解除 C 的蹲伏锁定。";
   body=new StackPanel{Margin=M(22,17,22,20)};
   scroller=Add(mid,new ScrollViewer{Focusable=true,Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});Grid.SetColumn(scroller,1);
   scroller.SizeChanged+=(o,e)=>{if(page==3&&readings!=null)readings.SizeFor(e.NewSize.Height);};
   var foot=GridCols(shell,0,-1);Grid.SetRow(foot,2);foot.Background=White;
   status=T(At(foot,0),"连接后读取板上配置。离线调整只影响本窗口。",13,Muted);status.Margin=M(24,0,16);
   h=At(foot,1,true);h.Margin=M(0,0,17);hardwareActions=Stack(h,true);
   apply=B(h,"临时应用",()=>Write(false),Tint,Blue);save=B(h,"保存到板子",()=>Write(true),Teal,White);
   ShowPage(0);clock.Tick+=(o,e)=>Guard(Tick);clock.Start();
   Deactivated+=(o,e)=>{StopLocal();StopMonitor();};
   Closing+=(o,e)=>{if(busy||polling){e.Cancel=true;Note("正在处理板上请求，请稍候。");return;}if((dirty||hwPending)&&!Ask((dirty?"键鼠配置仍有未应用的调整。\n":"")+(hwPending?"USB 编辑尚未生成固件。\n":"")+"确定退出？"))e.Cancel=true;};
   Closed+=(o,e)=>{disposed=true;clock.Stop();StopWatchingKeyboard();StopLocal();DropDevice();};
   PreviewKeyDown+=(o,e)=>OnKey(e,true);PreviewKeyUp+=(o,e)=>OnKey(e,false);
  }
  void TitleBar(){
   base.Title="Mu68 Studio 4.2.1   /   磁轴键鼠与手柄";Width=Math.Min(1160,SystemParameters.WorkArea.Width-16);Height=Math.Min(914,SystemParameters.WorkArea.Height-12);MinWidth=992;MinHeight=600;
   Background=Pearl;Foreground=Ink;FontSize=14;FontFamily=new FontFamily("Microsoft YaHei UI");UseLayoutRounding=true;WindowStartupLocation=WindowStartupLocation.CenterScreen;
  }
  void ShowPage(int index,HardwareInfo snapshot=null){
   perfRunning=false;StopLocal();monitorBoard=false;durationInvalid=false;peakErrors=0;page=index;body.Children.Clear();hardwareActions.Children.Clear();scroller.ScrollToTop();onValues=null;
   for(int i=0;i<nav.Length;i++){bool sel=i==page;nav[i].Background=nav[i].BorderBrush=sel?Pale:White;nav[i].Foreground=sel?Teal:Muted;nav[i].FontWeight=sel?FontWeights.Bold:FontWeights.Normal;}
   if(page==0)Sticks();else if(page==1)Mapping();else if(page==2)Calibration();else if(page==3)Tests();else if(page==5)FlashPage();else if(page==6)PerformancePage();else if(page==7)InputPage();else HardwarePage(snapshot);
   Controls();
  }
  void Controls(){
   if(disposed)return;bool connected=dev!=null,locked=perfRunning||busy||mu!=null||testing;
   connection.Content=connected?"断开连接":"连接板子";
   device.Text=(connected?dev.PortName+"  ·  已加密连接":"离线编辑")+(dirty?"  ·  已修改":"");device.Foreground=connected?Teal:Muted;
   crouchNotice.Text=connected&&!dev.CrouchSupported?"蹲伏联动仅限预览\n板端需 3.6.6 固件":"";
   crouchNotice.Visibility=crouchNotice.Text.Length>0?Visibility.Visible:Visibility.Collapsed;
   summary.Text=cfg.V[0]+" DPI\n左杆  "+(cfg.V[17]/100.0).ToString("0.00")+" ×\n右杆  "+(cfg.V[18]/100.0).ToString("0.00")+" ×";
   read.IsEnabled=apply.IsEnabled=save.IsEnabled=connected&&!locked&&!monitorBoard;
   connection.IsEnabled=(!locked||testing&&!busy)&&!monitorBoard;
   import.IsEnabled=export.IsEnabled=restore.IsEnabled=!locked&&!monitorBoard;
   foreach(var x in new[]{apply,save,read,import,export,restore})x.Visibility=page==4||page==7?Visibility.Collapsed:Visibility.Visible;
   if(peakErrors!=0)connection.IsEnabled=false;
   if(durationInvalid||peakErrors!=0)apply.IsEnabled=save.IsEnabled=export.IsEnabled=false;
   foreach(var b in nav)b.IsEnabled=!busy;
   body.IsEnabled=!busy;
   hardwareActions.IsEnabled=!busy;
   if(!busy&&proof!=null&&!HasFreshCapture)InvalidateCalibration();
   PaintKeyboard();
  }
  void Note(string s,bool err=false){status.Text=s;status.Foreground=err?Gold:Muted;}
  void Changed(){calOnly=false;dirty=true;Controls();if(onValues!=null)onValues();Note("已修改本地配置。临时应用可试用，保存到板子后断电保留。");}
  void DropDevice(){if(dev!=null){try{dev.Dispose();}catch{}dev=null;}}
  async void Run<TValue>(Func<TValue> job,Action<TValue> ok){
   if(busy||polling){Note("正在等待最后一帧读数，请稍后再试。");return;}busy=true;Controls();
   try{var v=await Task.Run(job);if(!disposed)ok(v);}
   catch(CalibrationRequired ex){InvalidateCalibration();Note(ex.Message,true);}
   catch(Exception ex){DropDevice();monitorBoard=false;Note(ex.Message,true);if(page==3)RefreshTest();}
   finally{busy=false;Controls();}
  }
  void Connect(){
   if(testing)StopLocal();
   if(dev!=null){DropDevice();Controls();Note("已断开，保留当前编辑值。");if(page==3)ShowPage(3);return;}
   Note("正在识别 Teensy 4.1…");
   string target=hwPort;
   Run(()=>{dev=new Device(target);var loaded=dev.Read();dev.CheckSupport();return loaded;},p=>{
    if(!dirty){cfg=p;Note(dev.CrouchSupported?"已读取板上当前配置。":"已读取板上配置。当前固件不支持蹲伏联动，可在「输入测试 → 键鼠预览」试用。");}
    else if(calOnly){MergeCalibration(p);Note("已读取板上配置，并保留刚刚校准的按键。");}
    else Note("已连接。保留本地编辑值，读取板上配置会替换这些调整。");
    ShowPage(page);
   });
  }
  void ReadBack(){
   if(dirty&&!Ask("用板上参数替换本地未应用的调整？"))return;
   Run(()=>dev.Read(),p=>{cfg=p;ClearDirty();ShowPage(page);Note("已读取板上当前配置。");});
  }
  void ClearDirty(bool keepProof=false){if(!keepProof)InvalidateCalibration();dirty=calOnly=false;calMask=manualPeaks=0;}
  void Write(bool permanent){
   if(busy||polling||monitorBoard||testing||mu!=null||dev==null)return;
   if(peakErrors!=0){Note("请将满程改为 2–255 的整数。",true);return;}
   if(durationInvalid){Note("请先输入 0.1 至 15 秒的有效时长，最多一位小数。",true);return;}
   cfg.Validate();
   if(cfg.Ramp!=0&&!dev.RampSupported){Note(Device.RampWarning,true);return;}
   if(cfg.RequiresTimedY&&!dev.TimedYSupported){Note(Device.TimedWarning,true);return;}
   if(cfg.RequiresDuration&&!dev.DurationSupported){Note(Device.DurationWarning,true);return;}
   if(cfg.RequiresModes&&!dev.ModesSupported){Note(Device.ModesWarning,true);return;}
   if(IrokTravel.Uses(cfg.V)&&!dev.IrokSupported){
    Note("当前固件不支持 IROK。请先断开连接，用外部工具更新到 3.6 固件。未写入任何配置。",true);return;
   }
   if(permanent&&!Ask("确认将当前曲线、按键和校准参数一起保存到 Teensy 4.1？\n将替换板上的 Studio 配置，重启后仍保留。"))return;
   Note("正在写入并逐项核对…");
   Run(()=>{if(calOnly)MergeCalibration(dev.Read());dev.Apply(cfg,permanent);return dev.Read();},p=>{
    if(p.Encode()!=cfg.Encode())throw new Exception("板上回读与当前设置不一致，请重新读取。");
    cfg=p;ClearDirty(true);ShowPage(page);Note(permanent?"已永久保存，断电后保留。":"临时应用成功，重启后恢复上次保存的设置。");
   });
  }
  void Export(){
   var d=new SaveFileDialog{FileName="Mu68-"+cfg.V[0],DefaultExt=".mu68",Filter="Mu68 Studio 配置|*.mu68"};
   if(d.ShowDialog(this)==true){File.WriteAllText(d.FileName,"MU68-STUDIO-3\n"+cfg.Encode());Note("配置已导出。");}
  }
  void Import(){
   var d=new OpenFileDialog{Filter="Mu68 Studio 配置|*.mu68"};if(d.ShowDialog(this)!=true)return;
   LoadProfile(d.FileName);
  }
  void LoadProfile(string file){
   if(new FileInfo(file).Length>4096)throw new Exception("不是有效的 Studio 配置文件。");
   var lines=File.ReadAllLines(file);if(lines.Length!=2||lines[0]!="MU68-STUDIO-3")throw new Exception("配置格式不匹配。");
   var p=Profile.Parse(lines[1]);if(dirty&&!Ask("用导入的配置替换当前编辑值？"))return;
   cfg=p;ClearDirty();ShowPage(page);Changed();
  }
  void ResetAll(){
   if(!Ask("恢复本机默认配置（含键位和校准）？此操作仅替换编辑区，不写入板子。"))return;
   cfg=ManualLinear.Startup();ClearDirty();ShowPage(page);Changed();
  }
  [STAThread] public static int Main(string[] args){
   try{
    var app=new Application();
    if((args.Length==1||args.Length==2)&&args[0]=="--calibrate"){
     var window=new Studio();
     if(args.Length==2)window.LoadProfile(args[1]);
     window.ShowPage(2);app.Run(window);return 0;
    }
    if(args.Length==1&&args[0]=="--inputs"){var w=new Studio();w.ShowPage(7);w.Loaded+=(o,e)=>w.Connect();app.Run(w);return 0;}
    if(args.Length==1&&args[0]=="--connect"){var w=new Studio();w.Loaded+=(o,e)=>w.Connect();app.Run(w);return 0;}
    if(args.Length==2&&args[0]=="--trial"){var w=new Studio();w.LoadProfile(args[1]);w.ShowPage(0);app.Run(w);return 0;}
    if(args.Length==1&&args[0]=="--hardware"){var w=new Studio();w.ShowPage(4);app.Run(w);return 0;}
    if(args.Length>0)return Verify(args);
    app.Run(new Studio());return 0;
   }catch(Exception ex){if(args.Length>0)Console.Error.WriteLine(ex);else MessageBox.Show(ex.Message,"Mu68 Studio");return 1;}
  }
 }
}
