// STICKS3 的配置编码和单连接串口协议。调用方在工作线程上按顺序调用。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Mu68Calibration
{
    sealed class Profile
    {
        public int[] V;
        // V[19..20] are left/right anti-deadzone, 0..300 tenths of a percent.
        public int Ramp=1;
        public byte[] Player, Observer;
        const int Slots = 135;
        static readonly int[] Lo = {100,20,2,2,2,2,0,60,50,0,60,50,1,0,0,0,0,10,10};
        static readonly int[] Hi = {32000,1500,255,255,255,255,30,100,250,30,100,250,6,65535,65535,65535,65535,500,500};
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public Profile()
        {
            V = new int[] {800,170,40,40,40,40,0,100,100,0,100,100,1,514,770,771,772,100,100,0,0};
            Player = (byte[])Pad.Defaults(false).Clone();
            Observer = (byte[])Pad.Defaults(true).Clone();
        }

        static void CheckMap(byte[] map, string name, bool observer)
        {
            if (map == null || map.Length != Slots)
                throw new InvalidDataException(name + "映射表必须包含 135 个动作。");
            for (int i=0; i<Slots; i++)
                if (!ButtonModes.Valid(map[i]) || (ButtonModes.IsTimed(map[i]) && !ButtonModes.SupportsTimedY(observer,i,map[i])))
                    throw new InvalidDataException(name + "映射表第 " + (i+1) + " 项的输出或触发方式无效。");
        }

        // 0..3 are reserved metadata, not physical controls.
        public bool SignedRc {get{return Player[0]==6;}}
        public double RcMs {get{return SignedRc?(Player[1]-20)*.5:0;}}
        // The inactive mode's slider is retained while comparing in this editor.
        byte lastSpan=4,lastRc=20;
        internal void SelectMode(int next){
            if(next==Player[0])return;
            if(next==6){lastSpan=Player[1];Player[1]=lastRc;}
            else if(SignedRc){lastRc=Player[1];Player[1]=lastSpan;}
            Player[0]=(byte)next;
        }
        public bool Inverse {get{return Observer[0]==38;}}
        public bool HasCurve {get{return Inverse||Observer[0]==39;}}
        public bool Invertible {get{return Observer[1]>0&&Observer[1]<Observer[2]&&Observer[2]<Observer[3]&&Observer[3]<40;}}
        public bool RequiresModes {
            get { return Array.Exists(Player,x=>ButtonModes.Extended(x)) ||
                         Array.Exists(Observer,x=>ButtonModes.Extended(x)); }
        }
        public bool RequiresTimedY { get { return ButtonModes.IsTimed(Player[ButtonModes.Three]); } }
        public bool RequiresDuration { get { return RequiresTimedY && Player[ButtonModes.Three]!=ButtonModes.LegacyTimedY; } }

        public void Validate()
        {
            if(Ramp<0||Ramp>2)throw new InvalidDataException("左杆过渡模式无效。");
            if (V == null || V.Length != Lo.Length+2)
                throw new InvalidDataException("配置缺少摇杆参数。");
            var ids = new HashSet<int>();
            if(V[19]<0||V[19]>300||V[20]<0||V[20]>300)throw new InvalidDataException("反死区范围为 0.0–30.0%。");
            for (int i=0; i<Lo.Length; i++)
            {
                if (V[i] < Lo[i] || V[i] > Hi[i])
                    throw new InvalidDataException("第 " + (i+1) + " 项参数必须在 " + Lo[i] + " 至 " + Hi[i] + " 之间。");
                if (i >= 13 && i <= 16 && V[i] != 65535 && !ids.Add(V[i]))
                    throw new InvalidDataException("W、A、S、D 的行程矩阵编号重复，请核对校准数据。");
            }
            IrokTravel.CheckFamily(V);
            CheckMap(Player, "玩家",false);
            CheckMap(Observer, "观战",true);
            if(SignedRc&&Player[1]>40)throw new InvalidDataException("RC 范围为 −10 至 +10 ms。");
            if(Inverse&&!Invertible)throw new InvalidDataException("反曲线的三个值必须严格递增，并且位于 0% 与 100% 之间。");
            if(Observer[0]==39&&(Observer[1]>Observer[2]||Observer[2]>Observer[3]||Observer[3]>40))throw new InvalidDataException("右杆曲线需要从小到大排列。");
        }

        public string Encode()
        {
            // Preserve the original 19 fields and both mappings. Legacy files
            // carry no timing preference and use this firmware's default.
            return EncodeBase()+(Ramp==1?"":" R"+Ramp.ToString(Inv));
        }
        public string EncodeBase()
        {
            Validate();
            return String.Join(" ", Array.ConvertAll(V.Take(Lo.Length).ToArray(), x => x.ToString(Inv))) + " " +
                BitConverter.ToString(Player).Replace("-", "") + " " +
                BitConverter.ToString(Observer).Replace("-", "") +
                ((V[19]|V[20])==0?"":" A"+V[19].ToString(Inv)+","+V[20].ToString(Inv));
        }

        static byte[] DecodeMap(string text, string name)
        {
            if (text.Length != 2*Slots)
                throw new InvalidDataException(name + "映射表必须为 270 位十六进制编码。");
            var values = new byte[Slots];
            for (int i=0; i<Slots; i++)
                if (!byte.TryParse(text.Substring(2*i,2), NumberStyles.AllowHexSpecifier, Inv, out values[i]))
                    throw new InvalidDataException(name + "映射表含有无效的十六进制编码。");
            return values;
        }

        public static Profile Parse(string encoded)
        {
            if (String.IsNullOrEmpty(encoded) || encoded.Length > 1024 ||
                encoded.IndexOfAny(new char[]{'\n','\r','\0'}) >= 0)
                throw new InvalidDataException("配置为空、过长或包含非法字符。");
            var f = encoded.Split(' ');
            if (f.Length < Lo.Length+2 || f.Length > Lo.Length+4)
                throw new InvalidDataException("配置应包含 19 项参数和两张映射表。");
            var result = new Profile();
            int pos=21;
            if(pos<f.Length&&f[pos].StartsWith("A",StringComparison.Ordinal)){
                var values=f[pos++].Substring(1).Split(',');
                if(values.Length!=2||!int.TryParse(values[0],NumberStyles.None,Inv,out result.V[19])||
                   !int.TryParse(values[1],NumberStyles.None,Inv,out result.V[20]))throw new InvalidDataException("反死区参数格式错误。");
            }
            if(pos<f.Length){
                if(pos!=f.Length-1||(f[pos]!="R0"&&f[pos]!="R1"&&f[pos]!="R2"))throw new InvalidDataException("无法识别左杆过渡模式。");
                result.Ramp=f[pos][1]-'0';
            }
            for (int i=0; i<Lo.Length; i++)
                if (!int.TryParse(f[i], NumberStyles.None, Inv, out result.V[i]))
                    throw new InvalidDataException("第 " + (i+1) + " 项参数不是有效的十进制整数。");
            result.Player = DecodeMap(f[19], "玩家");
            result.Observer = DecodeMap(f[20], "观战");
            result.Validate();
            return result;
        }
    }

    sealed class Device : IDisposable
    {
        const string Cfg = "STICKS3 CFG ";
        const string Saved = "STICKS3 SAVED";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        readonly byte[] input = new byte[1024];
        readonly SecureChannel secure=new SecureChannel();
        SerialPort port;
        public string PortName { get; private set; }

        internal static bool Allowed(string id, string name)
        {
            return id != null && name != null &&
                (Regex.IsMatch(id, @"\AUSB\\VID_16C0&PID_0487(?:&[A-Z0-9_]+)*\\[^\\\r\n]+\z",
                              RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)||HardwareInfo.CustomPort(id)) &&
                Regex.IsMatch(name, @"\ACOM[1-9][0-9]*\z");
        }

        internal static string[] AvailablePorts()
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var search = new ManagementObjectSearcher("SELECT DeviceID, PNPDeviceID FROM Win32_SerialPort"))
            using (var list = search.Get())
            {
                foreach (ManagementObject obj in list) using (obj)
                {
                    var name = obj["DeviceID"] as string;
                    if (Allowed(obj["PNPDeviceID"] as string, name)) names.Add(name);
                }
            }
            using (var search = new ManagementObjectSearcher(
                "SELECT Name, PNPDeviceID FROM Win32_PnPEntity WHERE ClassGuid='{4d36e978-e325-11ce-bfc1-08002be10318}' AND ConfigManagerErrorCode=0"))
            using (var list = search.Get())
            {
                foreach (ManagementObject obj in list) using (obj)
                {
                    var match = Regex.Match((obj["Name"] as string) ?? "", @"\((COM[1-9][0-9]*)\)\z");
                    if (match.Success && Allowed(obj["PNPDeviceID"] as string, match.Groups[1].Value))
                        names.Add(match.Groups[1].Value);
                }
            }
            var result=new string[names.Count];names.CopyTo(result);Array.Sort(result);return result;
        }
        static string FindPort(string preferred)
        {
            var names=AvailablePorts();
            if (!String.IsNullOrEmpty(preferred)) {
                if(Array.IndexOf(names,preferred)<0)throw new InvalidOperationException("所选串口已离线，请在设备管理切回自动选择。");
                return preferred;
            }
            if (names.Length > 1) throw new InvalidOperationException("检测到多块匹配的板，请在设备管理选择目标串口。");
            if(names.Length==1)return names[0];
            throw new InvalidOperationException("未找到已关联的转换器串口。请检查设备管理中的接口和板子连接。");
        }

        public Device(string preferred=null)
        {
            try
            {
                PortName = FindPort(preferred);
                port = new SerialPort(PortName, 115200, Parity.None, 8, StopBits.One);
                port.Encoding = Encoding.ASCII;
                port.NewLine = "\n";
                port.Handshake = Handshake.None;
                port.DtrEnable = true;
                port.ReadTimeout = 150;
                port.WriteTimeout = 1000;
                port.Open();
                Thread.Sleep(190);
                port.DiscardInBuffer();
            }
            catch (ManagementException ex) { Dispose(); throw new IOException("无法获取 Windows 串口设备列表。", ex); }
            catch (UnauthorizedAccessException ex) { Dispose(); throw new IOException("无法打开串口，请关闭其他串口程序后重试。", ex); }
            catch (IOException ex) { Dispose(); throw new IOException("连接 Teensy 失败，请检查数据线和串口。", ex); }
            catch { Dispose(); throw; }
        }

        public void Dispose()
        {
            var p = port;
            port = null;
            try{if(p!=null)p.Dispose();}finally{secure.Dispose();}
        }

        string Wire(string frame)
        {
            port.DiscardInBuffer();port.WriteLine(frame);
            var timer=Stopwatch.StartNew();var line=new StringBuilder(1600);
            while(timer.ElapsedMilliseconds<2400){
                int n;
                try{n=port.Read(input,0,input.Length);}catch(TimeoutException){continue;}
                for(int i=0;i<n;i++){
                    if(input[i]=='\n')return line.ToString();
                    if(input[i]<32||input[i]>126||line.Length>=1570)throw new IOException("加密串口数据格式无效。");
                    line.Append((char)input[i]);
                }
            }
            throw new TimeoutException();
        }
        string Request(string command,string expected)
        {
            if(port==null)throw new InvalidOperationException("串口已关闭，请重新连接。");
            string s;
            try{s=secure.Exchange(command,Wire);}
            catch(Exception ex){
                Dispose();
                throw new IOException(command=="!SAVE"?"保存确认中断，请重新连接并核对配置。":
                  "加密通信未完成，已断开。请检查固件是否为本账户配对的 3.7 版、密钥及设备连接。"+ex.GetBaseException().Message,ex);
            }
            if(s=="STICKS3 ERR"||s.StartsWith("STICKS3 ERR ",StringComparison.Ordinal))throw new InvalidDataException("固件拒绝了本次操作。"+s);
            if(expected=="READY "){
                if(s.StartsWith("STICKS3 READY ",StringComparison.Ordinal))s=s.Substring(8);
                if(s=="READY" || (s=="READY PLAYER"&&command!="O") || (s=="READY OBSERVER"&&command!="P"))return s;
            }else if(s.StartsWith(expected,StringComparison.Ordinal)&&(expected!=Saved||s==Saved))return s;
            Dispose();throw new IOException("加密回复与请求不匹配，已断开。");
        }

        public Profile Read()
        {
            var p=Profile.Parse(Request("!GET", Cfg).Substring(Cfg.Length));
            p.Ramp=ReadRamp();
            return p;
        }
        public bool RampSupported {get; private set;}
        public int ReadRamp()
        {
            string reply;
            try { reply=Request("!RAMP","STICKS3 RAMP "); }
            catch(InvalidDataException ex){
                if(!ex.Message.EndsWith("STICKS3 ERR INPUT",StringComparison.Ordinal))throw;
                RampSupported=false;return 0;
            }
            if(reply!="STICKS3 RAMP 0"&&reply!="STICKS3 RAMP 1"&&reply!="STICKS3 RAMP 2")
                throw new InvalidDataException("左杆过渡模式回读无效。");
            RampSupported=true;
            return reply[reply.Length-1]-'0';
        }
        public long[] RcTest(){return Numbers("!RCTEST","RCTEST",18);}
        public long[] RampTest(){return Numbers("!RAMPTEST","RAMPTEST",32);}
        internal const string RampWarning="当前固件只支持左杆直通。请更新到 3.6.7 或选择直通模式，未写入配置。";
        public bool IrokSupported { get; private set; }
        public bool ModesSupported { get; private set; }
        public bool TimedYSupported { get; private set; }
        public bool DurationSupported {get; private set;}
        public bool AdsCancelSupported {get; private set;}
        public bool TestAds(){return Request("!ADSTEST","STICKS3 ADSTEST ")=="STICKS3 ADSTEST 22";}
        public bool CrouchSupported {get; private set;}
        internal const string TimedWarning="当前固件不支持 3 定时长按 Y。请更新到 3.6.2 固件或将 3 改回「按住」。本次未写入。";
        internal const string DurationWarning="当前固件只能定时长按 Y 1.5 秒。使用其他时长请更新到 3.6.2 固件。本次未写入。";
        internal const string ModesWarning="当前固件只支持 B 和 LT 切换。其他按钮使用切换前，请先用外部工具更新到 3.6 固件。本次未写入。";
        public bool CheckSupport()
        {
            try { IrokSupported=Request("!CAPS","STICKS3 CAPS ")=="STICKS3 CAPS 1"; }
            catch(InvalidDataException) { IrokSupported=false; }
            try { ModesSupported=Request("!MODES","STICKS3 MODES ")=="STICKS3 MODES 1"; }
            catch(InvalidDataException) { ModesSupported=false; }
            try { TimedYSupported=ModesSupported && Request("!TIMED","STICKS3 TIMED ")=="STICKS3 TIMED 1"; }
            catch(InvalidDataException) { TimedYSupported=false; }
            try { DurationSupported=TimedYSupported && Request("!DURATION","STICKS3 DURATION ")=="STICKS3 DURATION 1"; }
            catch(InvalidDataException) { DurationSupported=false; }
            try { CrouchSupported=DurationSupported && Request("!CROUCH","STICKS3 CROUCH ")=="STICKS3 CROUCH 1"; }
            catch(InvalidDataException) { CrouchSupported=false; }
            try { AdsCancelSupported=Request("!ADSCANCEL","STICKS3 ADSCANCEL ")=="STICKS3 ADSCANCEL 1"; }
            catch(InvalidDataException) { AdsCancelSupported=false; }
            return IrokSupported;
        }

        public void Apply(Profile p, bool save)
        {
            ProfileWrite.Commit(p, save, encoded => {
                Read();
                if(p.SignedRc){
                    bool supported=false;
                    try{supported=Request("!SIGNEDRC","STICKS3 SIGNEDRC ")=="STICKS3 SIGNEDRC 1";}catch(InvalidDataException){}
                    if(!supported)throw new InvalidOperationException("正负 RC 需要 4.2.0 或更新固件。当前仅供预览，未写入。");
                }
                if(p.Inverse){
                    bool supported=false;
                    try{supported=Request("!INVERSE","STICKS3 INVERSE ")=="STICKS3 INVERSE 1";}catch(InvalidDataException){}
                    if(!supported)throw new InvalidOperationException("反曲线需要 4.2.0 或更新固件。当前仅供预览，未写入。");
                }
                if((p.Player[0]>=3||p.HasCurve)&&Request("!FILTERS","STICKS3 FILTERS ")!="STICKS3 FILTERS 1")throw new InvalidOperationException("请先更新到 3.9.0 固件。");
                if(p.Player[0]==2&&Request("!ADAPT","STICKS3 ADAPT ")!="STICKS3 ADAPT 1")throw new InvalidOperationException("自适应平滑需要 3.8.0 固件。");
                if(p.Player[0]==1&&Request("!STICKMODE","STICKS3 STICKMODE ")!="STICKS3 STICKMODE 1")throw new InvalidOperationException("模拟拨杆需要 3.7.1 固件。");
                if(p.RequiresTimedY||p.RequiresModes||IrokTravel.Uses(p.V))CheckSupport();
                if(p.RequiresTimedY&&!TimedYSupported)throw new InvalidOperationException(TimedWarning);
                if(p.RequiresDuration&&!DurationSupported)throw new InvalidOperationException(DurationWarning);
                if(p.RequiresModes&&!ModesSupported)throw new InvalidOperationException(ModesWarning);
                if(IrokTravel.Uses(p.V)&&!IrokSupported)
                    throw new InvalidOperationException("当前固件不支持 IROK，未写入配置。请使用外部工具更新到 3.6 固件。");
                var exact=Profile.Parse(encoded);
                if(!RampSupported&&exact.Ramp!=0)throw new InvalidOperationException(RampWarning);
                if((exact.V[19]|exact.V[20])!=0){
                    bool supported=false;
                    try{supported=Request("!ANTI","STICKS3 ANTI ")=="STICKS3 ANTI 1";}catch(InvalidDataException){}
                    if(!supported)throw new InvalidOperationException("反死区需要 4.1.0 或更新固件。本次未写入。");
                }
                string payload=exact.EncodeBase();
                string command=RampSupported?"!SETX "+exact.Ramp.ToString(Inv)+" ":"!SET ";
                if (!String.Equals(Request(command+payload, Cfg), Cfg+payload, StringComparison.Ordinal) ||
                    (RampSupported && (ReadRamp()!=exact.Ramp || !RampSupported)))
                    throw new InvalidDataException("配置回读不一致，已停止操作，未发送永久保存命令。");
            }, () => Request("!SAVE", Saved));
        }

        long[] Numbers(string command, string tag, int count)
        {
            string prefix = "STICKS3 " + tag + " ";
            string raw = Request(command, prefix).Substring(prefix.Length);
            var parts = raw.Split(' ');
            if (parts.Length != count || raw.IndexOf('\0') >= 0)
                throw new InvalidDataException(tag + " 回复格式有误，请核对固件版本。");
            var values = new long[count];
            for (int i=0; i<count; i++)
                if (!long.TryParse(parts[i], NumberStyles.AllowLeadingSign, Inv, out values[i]))
                    throw new InvalidDataException(tag + " 回复中包含无效的十进制整数。");
            return values;
        }

        public long[] InputIds(){return Numbers("!INPUTS","INPUTS",11);}
        public InputRule GetRule(){return new InputRule(Array.ConvertAll(Numbers("!RULE","RULE",20),x=>checked((int)x)));}
        public InputRule SetRule(InputRule rule,bool permanent){
            rule.Validate();
            string cmd=permanent?"!RULESAVE ":"!RULESET ";
            var echo=Numbers(cmd+rule.Wire(),"RULE",20);
            var check=GetRule();
            if(check.Wire()!=rule.Wire()||string.Join(" ",echo)!=rule.Wire())throw new InvalidDataException("输入协议回读不一致。");
            return check;
        }
        public long[] Perf(){return Numbers("!PERF","PERF",14);}
        public long[] Axes() { return Numbers("!AXES", "AXES", 16); }

        public long[] Test(bool observer, int k1, int k2, int mouse, int[] travel)
        {
            if (k1 < 0 || k1 > 127 || k2 < 0 || k2 > 127 || mouse < 0 || mouse > 31)
                throw new InvalidDataException("测试键码应为 0 至 127，鼠标按键掩码应为 0 至 31。");
            if (travel == null || travel.Length != 4)
                throw new InvalidDataException("测试需要按 W、A、S、D 顺序提供四项行程。");
            foreach (int value in travel)
                if (value < 0 || value > 255) throw new InvalidDataException("测试行程应为 0 至 255。");
            return Numbers(String.Format(Inv, "!TEST {0} {1} {2} {3} {4} {5} {6} {7}",
                observer ? 1 : 0, k1, k2, mouse, travel[0], travel[1], travel[2], travel[3]), "TEST", 6);
        }

        public long[] Move(int dx, int dy, int us)
        {
            if (us <= 0) throw new InvalidDataException("移动测试的采样时间必须为正数，单位为微秒。");
            return Numbers(String.Format(Inv, "!MOVE {0} {1} {2}", dx, dy, us), "MOVE", 2);
        }

        public void Mode(char cmd)
        {
            if (cmd != 'O' && cmd != 'P' && cmd != 'R')
                throw new InvalidDataException("模式命令仅允许 O、P、R。");
            Request(cmd.ToString(), "READY ");
        }
    }
}
