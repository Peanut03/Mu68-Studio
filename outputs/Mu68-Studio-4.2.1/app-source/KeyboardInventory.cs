using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Mu68Calibration
{
    // A keyboard can expose several HID collections across USB interfaces.
    // Group by the physical USB parent, never by VID/PID alone.
    sealed class KeyboardInventory
    {
        public string[] Labels { get;private set; }
        public string Path { get;private set; }
        public int Count { get;private set; }
        public string Model { get;private set; }

        sealed class Entry
        {
            public string Device,Name,Id;
            public bool Travel;
            public bool Mouse { get { return Id=="3554:F503"; } }
            public int Rank { get { return Travel?0:Mouse?2:1; } }
        }
        readonly Dictionary<string,Entry> devices=new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static KeyboardInventory Scan() {
            var list=new KeyboardInventory();
            MuDevice.Collect(list);
            list.Build();
            return list;
        }
        internal void Add(string device,string id,string name,string travelPath) {
            Entry entry;
            if(!devices.TryGetValue(device,out entry)) {
                entry=new Entry{Device=device,Name="",Id=id};
                devices.Add(device,entry);
            }
            if(travelPath!=null) {
                paths.Add(travelPath);
                entry.Travel=true;
            }
            if(entry.Name.Length==0 || travelPath!=null)
                entry.Name=Regex.Replace(name,@"[\p{C}\s]+"," ").Trim();
        }
        static string Short(string name,int max) {
            if(name.Length<=max)return name;
            int length=Char.IsHighSurrogate(name[max-1])?max-1:max;
            return name.Substring(0,length)+"…";
        }
        internal void Build() {
            Count=paths.Count;
            Path=null;
            if(Count==1)foreach(string path in paths)Path=path;
            var ordered=new List<Entry>(devices.Values);
            ordered.Sort((a,b)=>{
                int rank=a.Rank.CompareTo(b.Rank);
                return rank!=0?rank:StringComparer.OrdinalIgnoreCase.Compare(a.Device,b.Device);
            });
            var totals=new Dictionary<string,int>();
            foreach(var e in ordered)totals[e.Id]=totals.ContainsKey(e.Id)?1+totals[e.Id]:1;
            var seen=new Dictionary<string,int>();
            var lines=new List<string>();
            Model=Count>1?"多把磁轴键盘":"未识别键盘";
            foreach(var e in ordered) {
                int n=seen[e.Id]=seen.ContainsKey(e.Id)?1+seen[e.Id]:1;
                string name=e.Name.Length>0?e.Name:e.Mouse?"VGN 鼠标接收器":"USB 键盘";
                if((Count==1 && e.Travel) || (Count==0 && lines.Count==0 && !e.Mouse))
                    Model=Short(name,16);
                string detail=e.Travel?"支持磁轴行程":e.Mouse?"鼠标接收器含键盘接口":"仅识别键盘接口";
                lines.Add(Short(name,50)+(totals[e.Id]>1?" #"+n:"")+"  ·  "+e.Id+"  ·  "+detail);
            }
            Labels=lines.ToArray();
        }
    }

    sealed partial class MuDevice
    {
        [DllImport("cfgmgr32.dll")]static extern uint CM_Get_Parent(out uint parent,uint child,uint flags);
        [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern uint CM_Get_Device_IDW(uint node,StringBuilder id,uint chars,uint flags);

        // HID collection -> (optional composite interface) -> USB device.
        // Stop at the first USB device so a hub cannot group unrelated keyboards.
        static string UsbParent(uint node) {
            var id=new StringBuilder(256);
            for(int level=0;level<6;level++) {
                uint parent;
                if(CM_Get_Parent(out parent,node,0)!=0)return null;
                node=parent;
                id.Clear();
                if(CM_Get_Device_IDW(node,id,(uint)id.Capacity,0)!=0)return null;
                string instance=id.ToString();
                if(!instance.StartsWith(@"USB\",StringComparison.OrdinalIgnoreCase))continue;
                string[] parts=instance.Split('\\');
                if(parts.Length!=3 || !parts[1].StartsWith("VID_",StringComparison.OrdinalIgnoreCase))return null;
                if(parts[1].IndexOf("&MI_",StringComparison.OrdinalIgnoreCase)<0)return instance;
            }
            return null;
        }
        internal static void Collect(KeyboardInventory list) {
            Enumerate((path,node)=>{
                if(!path.StartsWith(@"\\?\hid#vid_",StringComparison.OrdinalIgnoreCase))return;
                using(var check=CreateFile(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero)) {
                    Attr a;Caps c;
                    if(!Describe(check,out a,out c))return;
                    if(a.vendor==0x16C0 && a.product==0x0487)return;
                    bool keyboard=c.page==1 && (c.usage==6 || c.usage==7);
                    if(!keyboard&&!MatchPath(path))return;
                    string device=UsbParent(node);
                    if(device==null)return;
                    string product=Product(check);
                    bool travel=Valid(path,a,c,product);
                    if(!keyboard&&!travel)return;
                    list.Add(device,a.vendor.ToString("X4")+":"+a.product.ToString("X4"),product,travel?path:null);
                }
            });
        }
    }
}
