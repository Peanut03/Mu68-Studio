using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Text;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Mu68Calibration {
 sealed class InputRule {
  internal readonly int[] V;
  internal const string Schema="Mu68-HID-1";
  static readonly string[] names="vid pid interface page usage length report width bigEndian min max w a s d timeoutMs keyOffset valueOffset riseMs fallMs".Split(' ');
  internal InputRule(int[] values){V=(int[])values.Clone();Validate();}
  internal string Wire(){return string.Join(" ",V.Select(x=>x.ToString(CultureInfo.InvariantCulture)));}
  internal string Text(){
   var text=new StringBuilder(Schema+"\r\n");
   for(int i=0;i<20;i++)text.AppendLine(names[i]+"="+(i==0||i==1||i==3||i==4?"0x"+V[i].ToString("X4"):V[i].ToString(CultureInfo.InvariantCulture)));
   return text.ToString();
  }
  internal static InputRule Parse(string source){
   if(source.Length>8192)throw new InvalidDataException("协议文件过长。");
   var lines=source.Trim().Replace("\r","").Split('\n');
   if(lines[0]!=Schema)throw new InvalidDataException("首行应为 "+Schema);
   var v=Enumerable.Repeat(-1,20).ToArray();
   foreach(var raw in lines.Skip(1)){
    var line=raw.Trim();if(line==""||line.StartsWith("#"))continue;
    var pair=line.Split('=');int i=Array.IndexOf(names,pair[0].Trim());
    if(pair.Length!=2||i<0||v[i]>=0)throw new InvalidDataException("字段名无效或重复。请对照模板。");
    var s=pair[1].Trim();bool hex=s.StartsWith("0x",StringComparison.OrdinalIgnoreCase);
    ushort value;
    if(!ushort.TryParse(hex?s.Substring(2):s,hex?NumberStyles.AllowHexSpecifier:NumberStyles.None,CultureInfo.InvariantCulture,out value))throw new InvalidDataException(names[i]+" 数值无效。");
    v[i]=value;
   }
   for(int i=0;i<20;i++)if(v[i]<0)throw new InvalidDataException("缺少字段 "+names[i]);
   return new InputRule(v);
  }
  static void Need(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
  internal void Validate(){
   var v=V;
   Need(v.Length==20&&v.All(x=>x>=0&&x<=65535),"输入协议参数越界。");
   Need(v[18]<=500&&v[19]<=500,"数字渐进时间范围 0–500 ms。");
   if(v[0]==0){Need(v.Take(18).All(x=>x==0),"停用协议时前 18 项应全部为零。");return;}
   Need(v[0]<65535&&v[2]<=255&&v[3]>=65280&&v[4]>0,"检查 VID、接口和厂商自定义 Usage Page。");
   Need(v[5]>0&&v[5]<=64&&v[6]<=256&&v[7]>=1&&v[7]<=2&&v[8]<=1,"报告长度 1–64，编号 0–256，宽度 1 或 2，大端标识 0 或 1。");
   Need(v[10]>v[9]&&(v[7]==2||v[10]<=255)&&v[15]>=10&&v[15]<=1000,"检查原始量程和 10–1000 ms 超时值。");
   int first=v[6]==256?0:1;
   bool frame=v[16]==64;
   Need(frame?v[17]==0:v[16]>=first&&v[16]<v[5]&&v[17]>=first&&v[17]+v[7]<=v[5]&&(v[16]<v[17]||v[16]>=v[17]+v[7]),"键号和深度偏移重叠或越界。");
   for(int i=11;i<=14;i++){
    Need(frame?v[i]>=first&&v[i]+v[7]<=v[5]:v[i]<=255,"WASD 字段越界。");
    for(int j=11;j<i;j++)Need(Math.Abs(v[i]-v[j])>=(frame?v[7]:1),"WASD 字段重复或重叠。");
   }
  }
  internal string Sample(string hex){
   Need(V[0]!=0,"请先导入行程协议。");
   var words=hex.Split(new[]{' ','\t','-','\r','\n'},StringSplitOptions.RemoveEmptyEntries);
   Need(words.Length==V[5]&&words.All(w=>w.Length==2),"请输入完整报告，每字节两位十六进制，以空格分隔。");
   var data=words.Select(w=>byte.Parse(w,NumberStyles.HexNumber)).ToArray();
   Need(V[6]==256||data[0]==V[6],"报告编号不匹配。");
   var parts=new List<string>();
   for(int i=0;i<4;i++){
    if(V[16]!=64&&data[V[16]]!=V[11+i])continue;
    int at=V[16]==64?V[11+i]:V[17],n=data[at],r=V[10]-V[9];
    if(V[7]==2)n=V[8]==1?256*n+data[at+1]:n+256*data[at+1];
    Need(n>=V[9]&&n<=V[10],"样本深度超过量程。");
    parts.Add("WASD"[i]+"  "+((n-V[9])*40+r/2)/r);
   }
   Need(parts.Count>0,"键号不属于 WASD。");return string.Join("      ",parts);
  }
  internal static InputRule Example(){return new InputRule(new[]{4660,17185,2,65281,1,9,1,2,0,0,1000,1,3,5,7,60,64,0,0,0});}
  internal string Summary(){
   if(V[0]==0)return "未启用外部协议   ·   保留内置磁轴和普通 HID";
   return string.Format("{0:X4}:{1:X4}    接口 {2}    {3}    {4} 字节    量程 {5}–{6}    超时 {7} ms",V[0],V[1],V[2],V[16]==64?"四键整帧":"单键报告",V[5],V[9],V[10],V[15]);
  }
 }
 sealed partial class Studio {
  InputRule candidate;
  static string Equipment(long[] v){
   string[] names={"键盘 1","键盘 2","鼠标 1","鼠标 2"};
   var items=new List<string>();
   for(int i=0;i<4;i++)if(v[2*i]!=0){
    bool combined=i>=2&&((v[2*i]==v[0]&&v[2*i+1]==v[1])||(v[2*i]==v[2]&&v[2*i+1]==v[3]));
    items.Add(string.Format("{0}  {1:X4}:{2:X4}",combined?"同型号指针接口":names[i],v[2*i],v[2*i+1]));
   }
   return (items.Count==0?"板端尚无 USB 键鼠":string.Join("      ",items))+"      ·      "+(v[10]>0?"外部行程在线":v[8]>0?"内置行程在线":v[9]>0?"等待有效行程报告":"未收到行程");
  }
  static void ExportRule(InputRule r){
   var saveFile=new SaveFileDialog{FileName=r.V[0]==0?"digital.muhid":r.V[0].ToString("X4")+"-"+r.V[1].ToString("X4")+".muhid",Filter="Mu68 HID|*.muhid"};
   if(saveFile.ShowDialog()==true)File.WriteAllText(saveFile.FileName,r.Text(),new UTF8Encoding(false));
  }
  void InputPage(){
   PageTitle(body,"输入协议","普通 USB 键鼠自动识别。内置 Mu68 和 IROK 行程适配，其他键盘可加载一个只读行程协议。");
   var state=Card(body);var info=T(state,dev==null?"当前离线，仍可导入和试算。":"点击「读取板端」查看已连接的键鼠和当前协议。",14,Teal,true);
   var current=T(state,"",13,Muted);
   var panel=Card(body);var top=Stack(panel,true);
   var summaryLine=T(panel,"",14,Teal,true);summaryLine.Margin=M(0,10);
   var row=Stack(panel,true);T(row,"数字键盘过渡     按下  ",14,Ink,true);
   var rise=Add(row,new TextBox{Width=64,Padding=M(6,4),MaxLength=3});
   T(row,"  ms        松开  ");var fall=Add(row,new TextBox{Width=64,Padding=M(6,4),MaxLength=3});
   T(row,"  ms      0 为直通，最大 500 ms",13,Muted);
   var sample=Card(body);T(sample,"报告试算",15,Ink,true);
   Hint(sample,"输入十六进制字节。模板示例为 01 F4 01 00 00 00 00 E8 03，预期 W 20、D 40。");
   var box=Add(sample,new TextBox{Padding=M(8,7),Margin=M(0,8),MaxLength=256});
   var result=Stack(sample,true);
   var answer=new TextBlock{Margin=M(4,0,16,0),VerticalAlignment=VerticalAlignment.Center,Foreground=Teal,FontSize=14};
   Action<InputRule> fill=r=>{
    candidate=r;rise.Text=r.V[18].ToString();fall.Text=r.V[19].ToString();summaryLine.Text=r.Summary();answer.Text="";
   };
   Func<InputRule> selected=()=>{
    if(candidate==null)throw new InvalidDataException("请先读取板端、导入文件或选择仅用内置。");
    var v=(int[])candidate.V.Clone();
    if(!int.TryParse(rise.Text,out v[18])||!int.TryParse(fall.Text,out v[19]))throw new InvalidDataException("请填写数字键盘过渡时间。");
    return new InputRule(v);
   };
   if(candidate!=null)fill(candidate);else {rise.Text=fall.Text="0";summaryLine.Text="尚未选择输入方案。";}
   B(top,"读取板端",()=>{
    if(dev==null){Note("请先连接加密串口。",true);return;}
    Run(()=>Tuple.Create(dev.InputIds(),dev.GetRule()),pair=>{info.Text=Equipment(pair.Item1);current.Text="板上    "+pair.Item2.Summary();fill(pair.Item2);Note("读取完成，当前编辑区已同步。");});
   },Pale,Teal);
   B(top,"导入协议",()=>{
    var file=new OpenFileDialog{Filter="输入协议|*.muhid;*.txt|所有文件|*.*"};
    if(file.ShowDialog()!=true)return;
    if(new FileInfo(file.FileName).Length>8192)throw new InvalidDataException("文件超过 8 KB。");
    fill(InputRule.Parse(File.ReadAllText(file.FileName,new UTF8Encoding(false,true))));
    Note("已导入本地编辑区，尚未下发。");
   },Teal,White);
   B(top,"导出协议",()=>ExportRule(selected()));
   B(top,"加载示例",()=>{fill(InputRule.Example());box.Text="01 F4 01 00 00 00 00 E8 03";Note("示例使用虚构设备编号，仅供试算。");});
   B(top,"仅用内置",()=>fill(new InputRule(new int[20])));
   B(result,"解析样本",()=>answer.Text=selected().Sample(box.Text),Pale,Teal);result.Children.Add(answer);
   B(result,"查看协议说明",()=>{
    var dir=Path.GetDirectoryName(typeof(Studio).Assembly.Location);
    var file=Path.Combine(dir,"协议模板","导入说明.md");
    if(!File.Exists(file))file=Path.Combine(dir,"Mu68-Studio-4.2.1","协议模板","导入说明.md");
    if(!File.Exists(file))throw new FileNotFoundException("请保留版本目录中的协议模板文件夹。");
    System.Diagnostics.Process.Start("notepad.exe","\""+file+"\"");
   });
   var actions=Card(body);var buttons=Stack(actions,true);
   Action<bool> send=permanent=>{
    if(dev==null){Note("请先连接加密串口。",true);return;}
    InputRule r=selected();
    if(permanent&&!Ask("确认覆盖板上独立的输入协议和数字过渡设置？不改变键鼠映射。\n"+r.Summary()))return;
    Run(()=>dev.SetRule(r,permanent),applied=>{fill(applied);current.Text="板上    "+applied.Summary();info.Text="请重新插拔键盘，随后读取板端。";Note(permanent?"已永久保存并回读协议。":"已临时应用并回读协议，断电恢复原值。");});
   };
   B(buttons,"临时应用协议",()=>send(false),Pale,Teal);
   B(buttons,"永久保存协议",()=>send(true),Teal,White);
   Hint(actions,"更改行程协议后只需重新插拔键盘。这里只处理独立的输入协议和数字过渡设置。未收到有效数据时，普通键盘使用数字方向。");
   Hint(actions,"仅支持主动上报的厂商 HID 输入。需要私有启动命令、挑战应答或专用驱动的型号需单独适配。");
   Note("导入文件不会自动写入板子。键盘行程协议和键鼠配置分开保存。");
  }
 }
}
