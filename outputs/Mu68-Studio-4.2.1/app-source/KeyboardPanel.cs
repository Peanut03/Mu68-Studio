using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;

namespace Mu68Calibration {
 sealed partial class Studio {
  CalibrationProof proof;
  KeyboardInventory keyboards;
  TextBlock keyboardBadge,keyboardLine,saveState;
  Button scanButton;
  string scanError;
  bool scanning,rescan;
  HwndSource inventoryWindow;
  IntPtr notifyHandle;
  readonly DispatcherTimer usbChanges=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};

  [StructLayout(LayoutKind.Sequential)]
  struct Filter { public int size,type,reserved;public Guid deviceClass; public short name; }
  [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
  static extern IntPtr RegisterDeviceNotification(IntPtr window,ref Filter filter,uint flags);
  [DllImport("user32.dll")]
  static extern bool UnregisterDeviceNotification(IntPtr registration);

  void WatchKeyboard(){
   var hwnd=new WindowInteropHelper(this).Handle;
   inventoryWindow=HwndSource.FromHwnd(hwnd);inventoryWindow.AddHook(InventoryMessage);
   var filter=new Filter{size=Marshal.SizeOf(typeof(Filter)),type=5,deviceClass=new Guid("4d1e55b2-f16f-11cf-88cb-001111000030")};
   notifyHandle=RegisterDeviceNotification(hwnd,ref filter,0);
   usbChanges.Tick+=(o,e)=>{usbChanges.Stop();ScanKeyboards();};
   ScanKeyboards();
  }
  void StopWatchingKeyboard(){
   usbChanges.Stop();
   if(notifyHandle!=IntPtr.Zero){UnregisterDeviceNotification(notifyHandle);notifyHandle=IntPtr.Zero;}
   if(inventoryWindow!=null&&!inventoryWindow.IsDisposed)inventoryWindow.RemoveHook(InventoryMessage);
   inventoryWindow=null;
   InvalidateCalibration();
  }
  IntPtr InventoryMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
   if(msg!=0x219||disposed)return IntPtr.Zero;
   int change=wp.ToInt32();
   if(change!=7&&change!=0x8000&&change!=0x8004)return IntPtr.Zero;
   bool relevant=notifyHandle==IntPtr.Zero&&change==7;
   if(change!=7&&lp!=IntPtr.Zero&&Marshal.ReadInt32(lp,4)==5){
    int bytes=Marshal.ReadInt32(lp);
    if(bytes>=30&&bytes<=65536){
     string path=Marshal.PtrToStringUni(IntPtr.Add(lp,28),(bytes-28)/2).TrimEnd('\0');
     relevant=MuDevice.MatchPath(path);
    }
   }
   if(relevant){
    // Invalidate even if the device is plugged into the very same port again.
    bool wasReady=proof!=null;
    InvalidateCalibration();
    bool capturing=mu!=null;
    if(capturing||wasReady)Dispatcher.BeginInvoke(new Action(()=>{
     if(disposed)return;
     if(capturing&&mu!=null)StopLocal();
     PaintKeyboard();
     Note("磁轴键盘连接发生变化，已保留现有校准参数。",true);
    }));
   }
   usbChanges.Stop();usbChanges.Start();
   return IntPtr.Zero;
  }

  async void ScanKeyboards(){
   if(disposed)return;
   if(scanning){rescan=true;return;}
   scanning=true;
   PaintKeyboard();
   try{
    var current=await Task.Run(()=>KeyboardInventory.Scan());
    if(disposed)return;
    keyboards=current;scanError=null;
    if(proof!=null&&!String.Equals(proof.Path,current.Path,StringComparison.OrdinalIgnoreCase)){
     InvalidateCalibration();
     Note("检测到键盘变动。如已更换键盘，建议重新校准。",true);
    }
   }catch(Exception ex){
    if(disposed)return;
    keyboards=null;scanError=ex.Message;InvalidateCalibration();
   }finally{
    scanning=false;
    if(!disposed){
     PaintKeyboard();
     if(rescan){rescan=false;usbChanges.Stop();usbChanges.Start();}
    }
   }
  }
  bool HasFreshCapture {get{return proof!=null&&proof.Ready(cfg);}}
  bool ChangeModel {get{return keyboards!=null&&keyboards.Count==1&&
   IrokTravel.PathMatches(keyboards.Path)!=IrokTravel.Uses(cfg.V);}}
  void InvalidateCalibration(){if(proof!=null)proof.Revoke();proof=null;}
  void PaintKeyboard(){
   if(disposed||keyboardBadge==null)return;
   bool known=keyboards!=null&&keyboards.Count==1;
   string[] labels=keyboards==null?new string[0]:keyboards.Labels;
   string full=scanError??(keyboards==null?"正在识别 USB 键盘…":labels.Length==0?"未检测到 USB 键盘":String.Join("\n",labels));
   keyboardBadge.Text=scanError!=null?"键盘识别失败":keyboards==null?"正在识别键盘…":"键盘  ·  "+keyboards.Model;
   keyboardBadge.Foreground=known?Teal:Muted;keyboardBadge.ToolTip=full;
   bool ready=HasFreshCapture;
   if(save!=null)save.ToolTip="确认后保存当前配置，无需重新校准。";
   if(page!=2||keyboardLine==null)return;
   bool checkFirmware=known&&IrokTravel.PathMatches(keyboards.Path)&&dev!=null&&!busy;
   keyboardLine.Text=full+(checkFirmware?(dev.IrokSupported?"\n板端已支持 IROK":"\n板端固件需要更新，当前只能在电脑上预览和校准"):"");
   keyboardLine.Foreground=known&&(!checkFirmware||dev.IrokSupported)?Ink:Gold;
   scanButton.IsEnabled=!scanning;
   scanButton.Content=scanning?"识别中…":"重新识别";
   saveState.Text=sample!=null?(allKeys?"正在实测四键行程":"正在重测单键"):
    ready?"四键已校准，可直接保存当前配置":
    ChangeModel?"键盘型号与配置不同，建议重新校准。仍可直接保存。":
    "可直接保存当前配置。如需校准，请将一把支持的磁轴键盘直连电脑。";
   saveState.Foreground=ready?Teal:Muted;
   if(baseline!=null&&all!=null)PaintCal();
  }
  void KeyboardCard(){
   var card=Card(body,10);var g=GridCols(card,0,-1);
   var left=At(g,0);
   keyboardLine=T(left,"",13,Ink,true);keyboardLine.LineHeight=21;keyboardLine.Margin=M(0,0,10);
   saveState=T(left,"",13,Muted);saveState.Margin=M(0,5,8);
   scanButton=B(At(g,1),"重新识别",ScanKeyboards,Pale,Teal);
   scanButton.Margin=M();
   PaintKeyboard();
  }
 }
}
