// Mu68 WASD travel calibration for Windows. .NET Framework 4.x, C# 5.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Mu68Calibration
{
    sealed class PointData
    {
        public readonly int Id, Peak, Levels, Zero;
        // Zero records the actual last sample, including a non-zero last frame
        // when an independently verified key-up completed the return stroke.
        public readonly bool KeyUpReturn;
        public PointData(int id, int peak, int levels, int zero) {
            Id=id; Peak=peak; Levels=levels; Zero=zero;
        }
        private PointData(TravelCapture c,long now):this(c.Sensor,c.Peak,c.Values.Count,c.Last) {
            KeyUpReturn=c.ReturnedByKeyUp(now);
        }
        internal static PointData Measure(TravelCapture c,long now) {
            if(!c.Qualified(now))return null;
            return new PointData(c,now);
        }
        public static PointData[] Baseline() {
            return new PointData[] {
                new PointData(514,40,35,0), new PointData(770,40,35,0),
                new PointData(771,40,33,1), new PointData(772,40,31,1) };
        }
        public static bool Complete(PointData[] p) {
            if (p==null || p.Length!=4) return false;
            var ids=new HashSet<int>();
            foreach (var a in p)
                if (a==null || a.Id<0 || a.Id>=65535 || !ids.Add(a.Id) ||
                    a.Peak<8 || a.Peak>255 || a.Levels<4 || a.Levels>a.Peak+1 ||
                    a.Zero<0 || (a.Zero>1 && (!a.KeyUpReturn || a.Zero>a.Peak/2))) return false;
            return true;
        }
    }

    // A valid capture needs a matching target key and one measured sensor.
    // Digital and analog notifications are independent and may arrive in either order.
    sealed class TravelCapture
    {
        public const string Names="WASD";
        public readonly int Key;
        public int Sensor=-1, Peak, Last;
        public bool Verified, Rejected;
        public readonly long BeginAt;
        public long FirstAt=-1, ReleasedAt=-1, UpAt=-1;
        long downAt=-1,lastChange=-1,firstUpPoll=-1;
        bool heldAtLastPoll;
        public readonly HashSet<int> Values=new HashSet<int>();
        public TravelCapture(int key,long now) { Key=key; BeginAt=now; }
        public void Confirm(char key,long now) {
            if(now<BeginAt || Names.IndexOf(key)<0)return;
            if(key!=Names[Key]) { Rejected=true; return; }
            if(!Verified)downAt=now;
            Verified=true;
            UpAt=firstUpPoll=-1;
        }
        public void Lift(char key,long now) {
            if(key==Names[Key] && Verified && now>=downAt && UpAt<0) {
                UpAt=now; heldAtLastPoll=false;
            }
        }
        // Foreground-only fallback for IMEs and a lost WPF KeyUp. Never sample
        // non-target keys. A brief negative poll is insufficient for release.
        public void ObserveTarget(bool down,long now) {
            heldAtLastPoll=down;
            if(down) {
                firstUpPoll=-1;
                if(!Verified || UpAt>=0)Confirm(Names[Key],now);
            } else if(Verified && UpAt<0) {
                if(firstUpPoll<0)firstUpPoll=now;
                else if(now-firstUpPoll>=30)Lift(Names[Key],now);
            }
        }
        public void Feed(int id,int v,long now,PointData[] stored) {
            if(now<BeginAt || Rejected)return;
            if(id<0 || id>=65535 || v<0 || v>255){Rejected=true;return;}
            if(v>=2 && Sensor<0) {
                Sensor=id; FirstAt=now;
                for(int i=0;i<4;i++)
                    if(i!=Key && stored[i]!=null && stored[i].Id==id)Rejected=true;
            }
            if(Sensor!=id){if(v>=2)Rejected=true;return;}
            if(Last!=v)lastChange=now;
            Last=v; Peak=Math.Max(v,Peak); Values.Add(v);
            if(v>1)ReleasedAt=-1;
            else if(ReleasedAt<0)ReleasedAt=now;
        }
        // A high, unmoving key may be deliberately held. Never infer its
        // release from silence. A late true zero supersedes the fallback.
        internal bool ReturnedByKeyUp(long now) {
            return Verified && UpAt>=FirstAt && FirstAt>=0 && Last>1 && Last<=Peak/2 &&
                   now-Math.Max(UpAt,lastChange)>=180;
        }
        public bool Released(long now) {
            return Sensor>=0 && !heldAtLastPoll && ((Last<=1 && ReleasedAt>=0 && now-ReleasedAt>=95) ||
                                 ReturnedByKeyUp(now));
        }
        bool SameStroke() {
            // Allow a small offset between independent HID/keyboard queues.
            return downAt<=lastChange+80 && (UpAt<0 || UpAt+80>=FirstAt);
        }
        internal bool Qualified(long now) {
            if(Rejected || !Verified || !Released(now) || !SameStroke() || Peak<8 || Values.Count<4)return false;
            long end=Last<=1?ReleasedAt:lastChange;
            return end-FirstAt>=135;
        }
        public PointData Finish(long now){return PointData.Measure(this,now);}
        // An unsuccessful stroke must yield a visible, actionable retry instead of
        // silently restarting every tick or hanging until the form's global timeout.
        internal string RetryReason(long now) {
            if(Rejected)return "检测到其他键或重复的传感器";
            if(Sensor<0)return Verified && now-downAt>=1800 ? "收到了按键，但没有行程报告" : null;
            if(!Verified)return now-FirstAt>=1800 ? "收到了行程，但没有确认指定按键" : null;
            if(Released(now)) {
                if(!SameStroke())return "按键信号和行程时间不匹配";
                if(Peak<8)return "按键行程不足";
                if(Values.Count<4)return "不同的行程读数不足 4 个";
                if(!Qualified(now))return "按下与回程过快";
                return null;
            }
            if(UpAt>=0 && now-Math.Max(lastChange,UpAt)>=1200)
                return "已松开按键，但回程不足，末帧 "+Last;
            if(now-FirstAt>=10000)return "等待松开超时";
            return null;
        }
    }

    sealed partial class MuDevice : IDisposable
    {
        internal const int InputCapacity=512;
        [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)]
        static extern bool HidD_SetNumInputBuffers(SafeFileHandle device,uint count);
        const uint Async=0x40000000;
        const int Pending=997, Incomplete=996;
        [StructLayout(LayoutKind.Sequential)] struct Iface {
            public uint size; public Guid cl; public uint flags; public IntPtr reserved;
        }
        [StructLayout(LayoutKind.Sequential)] struct Attr {
            public int size; public ushort vendor,product,version;
        }
        [StructLayout(LayoutKind.Sequential,Size=64)] struct Caps {
            public ushort usage,page,input,output,feature;
        }
        [StructLayout(LayoutKind.Sequential)] struct Ov {
            public IntPtr status,amt; public uint offset,offsetHigh; public IntPtr evt;
        }
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetAttributes(SafeFileHandle f,ref Attr a);
        [DllImport("hid.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetProductString(SafeFileHandle f,StringBuilder sb,int len);
        [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetPreparsedData(SafeFileHandle f,out IntPtr ptr);
        [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_FreePreparsedData(IntPtr ptr);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr ptr,out Caps c);
        [DllImport("setupapi.dll",CharSet=CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g,string en,IntPtr w,uint flags);
        [DllImport("setupapi.dll",SetLastError=true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set,IntPtr dev,ref Guid g,uint i,ref Iface inf);
        [StructLayout(LayoutKind.Sequential)] struct DeviceInfo {
            public uint size; public Guid cl; public uint instance; public IntPtr reserved;
        }
        [DllImport("setupapi.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set,ref Iface inf,IntPtr data,uint size,out uint req,ref DeviceInfo di);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr sa,uint mode,uint flags,IntPtr template);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool ReadFile(SafeFileHandle f,IntPtr buf,uint len,out uint got,IntPtr ov);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool WriteFile(SafeFileHandle f,IntPtr buf,uint len,out uint got,IntPtr ov);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetOverlappedResult(SafeFileHandle f,IntPtr ov,out uint got,bool wait);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool CancelIoEx(SafeFileHandle f,IntPtr ov);
        public static bool MatchPath(string path) {
            return path!=null && Regex.IsMatch(path,@"^\\\\\?\\hid#vid_(?:0416&pid_7372|2f81&pid_3007)&mi_02(?:&col[0-9a-f]+)?#",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        }
        static bool Describe(SafeFileHandle f,out Attr a,out Caps c) {
            a=new Attr{size=Marshal.SizeOf(typeof(Attr))};c=new Caps();
            if(f.IsInvalid || !HidD_GetAttributes(f,ref a))return false;
            IntPtr prep;
            if(!HidD_GetPreparsedData(f,out prep))return false;
            try {return HidP_GetCaps(prep,out c)==0x110000;}
            finally {HidD_FreePreparsedData(prep);}
        }
        static string Product(SafeFileHandle f) {
            var sb=new StringBuilder(128);
            return HidD_GetProductString(f,sb,256)?sb.ToString():"";
        }
        static bool Valid(string path,Attr a,Caps c,string product) {
            if(!MatchPath(path))return false;
            if(IrokTravel.PathMatches(path))
                return a.vendor==0x2f81 && a.product==0x3007 && product==IrokTravel.Model &&
                       c.page==0xff01 && c.usage==1 && c.input==65 && c.output==65 && c.feature==9;
            return a.vendor==0x0416 && a.product==0x7372 && product=="Mu68" &&
                   c.page==0xff1b && c.usage==0x91 && c.input==64 && c.output==64;
        }
        static bool Valid(string path,SafeFileHandle f) {
            Attr a;Caps c;
            return Describe(f,out a,out c) && Valid(path,a,c,Product(f));
        }
        // Device enumeration opens handles with zero desired access for metadata only.
        static void Enumerate(Action<string,uint> visit) {
            Guid g; HidD_GetHidGuid(out g);
            var set=SetupDiGetClassDevs(ref g,null,IntPtr.Zero,18);
            if(set==new IntPtr(-1))throw new IOException("无法枚举 USB 设备。");
            try {
                for(uint i=0;;i++) {
                    Iface item=new Iface{size=(uint)Marshal.SizeOf(typeof(Iface))};
                    if(!SetupDiEnumDeviceInterfaces(set,IntPtr.Zero,ref g,i,ref item)) {
                        if(Marshal.GetLastWin32Error()!=259)throw new IOException("读取 USB 设备列表失败。");
                        break;
                    }
                    var info=new DeviceInfo{size=(uint)Marshal.SizeOf(typeof(DeviceInfo))};
                    uint n;
                    SetupDiGetDeviceInterfaceDetail(set,ref item,IntPtr.Zero,0,out n,ref info);
                    if(n<8 || n>65536)continue;
                    IntPtr mem=Marshal.AllocHGlobal((int)n);
                    try {
                        Marshal.WriteInt32(mem,IntPtr.Size==8?8:6);
                        if(!SetupDiGetDeviceInterfaceDetail(set,ref item,mem,n,out n,ref info))continue;
                        string path=Marshal.PtrToStringUni(IntPtr.Add(mem,4));
                        if(!String.IsNullOrEmpty(path))visit(path,info.instance);
                    } finally { Marshal.FreeHGlobal(mem); }
                }
            } finally { SetupDiDestroyDeviceInfoList(set); }
        }
        static string Find() {
            var inventory=KeyboardInventory.Scan();
            if(inventory.Count>1)throw new IOException("检测到多个行程接口，请只连接需要校准的一把磁轴键盘。");
            if(inventory.Path==null)throw new IOException("未检测到支持的行程接口。请用 USB 直连电脑并关闭其他键盘工具后重试。");
            return inventory.Path;
        }
        public static void AssertPresent(string expectedPath) {
            if(String.IsNullOrEmpty(expectedPath) || !String.Equals(Find(),expectedPath,StringComparison.OrdinalIgnoreCase))
                throw new IOException("键盘已更换或重新连接，请重新完成四键校准。");
        }
        public string Path { get;private set; }
        public bool Irok { get;private set; }
        public byte[] Packet {get;private set;}
        public static byte[] Command(bool start) {
            byte[] b=new byte[64];
            byte[] p={1,0x21,0,0,0,0x18,2,0x3e,0x26,0x3e,0x1e,0x1e,0x1e,0x3e,0x1e,0x1e,0x3e,0x1e,0x3e,0x2e,0x10,0x2e,0x30,0x3e};
            Array.Copy(p,b,start?p.Length:6);
            if(!start)b[6]=3;
            return b;
        }
        public static bool Decode(byte[] f,out int id,out int value) {
            id=value=0;
            if(f==null || f.Length!=64 || f[0]!=1 || f[1]!=33 || f[5]!=3)return false;
            id=f[7]*256+f[8]; value=f[9]; return true;
        }
        SafeFileHandle h;
        IntPtr ov,buf;
        ManualResetEvent ready;
        bool reading=false,started=false;
        public static MuDevice Open(Func<bool> foreground) {
            string path=Find();
            bool irok=IrokTravel.PathMatches(path);
            var d=new MuDevice{Path=path,Irok=irok,Packet=new byte[irok?65:64]};
            try {
                d.h=CreateFile(path,0xc0000000,3,IntPtr.Zero,3,Async,IntPtr.Zero);
                if(!Valid(path,d.h))throw new IOException("行程接口不可用。请先退出其他键盘工具。");
                // Let a burst of changed keys survive a busy WPF render. Drivers
                // that reject the larger capacity keep their default queue.
                HidD_SetNumInputBuffers(d.h,InputCapacity);
                d.ready=new ManualResetEvent(false);
                d.ov=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Ov)));
                d.buf=Marshal.AllocHGlobal(d.Packet.Length);
                if(!foreground())throw new IOException("窗口失去焦点，请切回后重新开始。");
                d.started=true;
                d.Write(true); return d;
            } catch {d.Dispose();throw;}
        }
        void Prepare() {
            ready.Reset();
            Marshal.StructureToPtr(new Ov{evt=ready.SafeWaitHandle.DangerousGetHandle()},ov,false);
        }
        void Cancel() {
            uint got;
            CancelIoEx(h,ov);
            GetOverlappedResult(h,ov,out got,true);
        }
        void Write(bool start) {
            Prepare();
            byte[] report=Irok?IrokTravel.Command(start):Command(start);
            Marshal.Copy(report,0,buf,report.Length);
            uint n;
            if(!WriteFile(h,buf,(uint)report.Length,out n,ov)) {
                if(Marshal.GetLastWin32Error()!=Pending)throw new IOException("无法发送行程指令。");
                if(!ready.WaitOne(500)) {Cancel();throw new IOException("发送行程指令超时。");}
                if(!GetOverlappedResult(h,ov,out n,false))throw new IOException("键盘已断开。");
            }
            if(n!=report.Length)throw new IOException("行程指令未被完整接收。");
        }
        public bool TryRead() {
            uint n=0;
            if(!reading) {
                Prepare();
                if(!ReadFile(h,buf,(uint)Packet.Length,out n,ov)) {
                    if(Marshal.GetLastWin32Error()!=Pending)throw new IOException("键盘已断开。");
                    reading=true;
                }
            }
            if(reading) {
                if(!GetOverlappedResult(h,ov,out n,false)) {
                    if(Marshal.GetLastWin32Error()==Incomplete)return false;
                    reading=false; throw new IOException("键盘已断开。");
                }
                reading=false;
            }
            if(n!=Packet.Length)throw new IOException("行程报告长度异常，已停止。");
            Marshal.Copy(buf,Packet,0,Packet.Length); return true;
        }
        public bool StopFailed {get; private set;}
        public void Dispose() {
            if(h==null)return;
            try {
                if(reading){Cancel();reading=false;}
                if(started){started=false;Write(false);}
            } catch {StopFailed=true;}
            finally {
                h.Dispose(); h=null;
                if(ready!=null)ready.Dispose();
                if(ov!=IntPtr.Zero)Marshal.FreeHGlobal(ov);
                if(buf!=IntPtr.Zero)Marshal.FreeHGlobal(buf);
            }
        }
    }

}
