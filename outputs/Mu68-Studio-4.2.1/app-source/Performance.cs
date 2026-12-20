using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Diagnostics;
using System.IO;
using System.Globalization;
namespace Mu68Calibration{
 sealed partial class Studio{
  [DllImport("xinput1_4.dll",EntryPoint="#108")]
  static extern uint ExtendedCaps(uint a,uint slot,uint flags,[Out]byte[] data);
  [DllImport("xinput1_4.dll")]
  static extern uint XInputGetState(uint slot,[Out]byte[] state);
  internal static int[] ReadWindows(){
   try{
    var data=new byte[256];var state=new byte[16];int[] result=null;
    for(uint i=0;i<4;i++){
     if(ExtendedCaps(1,i,0,data)!=0||BitConverter.ToUInt16(data,20)!=0x16c0||BitConverter.ToUInt16(data,22)!=0x487)continue;
     if(result!=null||XInputGetState(i,state)!=0)return null;
     result=new[]{BitConverter.ToInt32(state,0),BitConverter.ToInt16(state,12)};
    }
    return result;
   }catch(EntryPointNotFoundException){return null;}catch(DllNotFoundException){return null;}
  }
  bool perfRunning;
  Button perfButton;
  TextBlock rates,timing,usb,winInfo;
  Canvas live;
  long[] basis;
  int? basisPacket;
  readonly Queue<string> csv=new Queue<string>();
  readonly Queue<double[]> points=new Queue<double[]>();
  void PerformancePage(){
   Note("监测只读，不修改板上配置。");
   PageTitle(body,"性能监测","连接 3.9.0 加密固件后开始。只读取状态，离开本页自动停止。");
   var bar=Stack(body,true);
   perfButton=B(bar,"开始监测",()=>{
    if(!perfRunning&&polling){Note("请等上一帧采样完成。");return;}
    if(!perfRunning&&dev==null){Note("请先连接板子。",true);return;}
    perfRunning=!perfRunning;perfButton.Content=perfRunning?"停止监测":"开始监测";
    if(perfRunning){live.Children.Clear();timing.Text=usb.Text=winInfo.Text="";basis=null;basisPacket=null;points.Clear();csv.Clear();nextPoll=0;rates.Text="正在采样…";}
    Controls();
   },Teal,White);
   B(bar,"导出 CSV",()=>{
    if(csv.Count==0){Note("请先开始监测。");return;}
    var saveFile=new Microsoft.Win32.SaveFileDialog{FileName="Mu68-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".csv",Filter="CSV|*.csv"};
    if(saveFile.ShowDialog()==true){
     var lines=new List<string>{"device_ms,mouse_reports,usb_completed,timeouts,restarts,flush_errors,blocked_ms,frames,saturated,total_us,peak_us,input_x,output_x,mode,windows_packet,windows_x,rtt_ms"};
     lines.AddRange(csv);File.WriteAllLines(saveFile.FileName,lines);Note("已导出监测数据。");
    }
   },Pale,Teal);
   var stats=Card(body);
   rates=T(stats,"鼠标报告  —      USB 发送完成  —      满推占比  —",17,Teal,true);
   timing=T(stats,"处理均值  —      峰值  —      串口往返  —",15,Ink);timing.Margin=M(0,10);
   usb=T(stats,"USB 超时  —      恢复  —      恢复失败  —",15,Ink);
   winInfo=T(stats,"Windows 手柄数据包  —",14,Muted);winInfo.Margin=M(0,8);
   var card=Card(body);var legend=Stack(card,true);
   T(legend,"右杆横轴     ",16,Ink,true);T(legend,"滤波前     ",14,Gold,true);T(legend,"板端输出     ",14,Teal,true);T(legend,"Windows",14,Purple,true);
   live=Add(card,new Canvas{Height=185,Background=Pearl,ClipToBounds=true,Margin=M(0,10)});
   Hint(card,"最近 120 个采样点。橙线按原始速度换算，紫线仅显示唯一匹配 16C0:0487 的设备。采样间隔约 40 ms，可能遗漏短脉冲。");
   Hint(card,"处理时间从板端本帧映射开始到提交 USB 报告结束。串口往返包含加密和线程调度。两者均不能代表鼠标到画面的总延迟。CSV 保留最近 15,000 行。");
  }
  static long Delta(long a,long b){return (a-b)&0xffffffffL;}
  void ShowPerf(long[] v,int[] win,double ms){
   long dt=basis==null?0:Delta(v[0],basis[0]);
   if(dt>=500&&dt<10000){
    double frames=Math.Max(1,Delta(v[7],basis[7]));
    rates.Text=String.Format("鼠标报告  {0:0} Hz       USB 发送完成  {1:0} Hz       满推占比  {2:0.0}%",Delta(v[1],basis[1])*1000.0/dt,Delta(v[2],basis[2])*1000.0/dt,100*Delta(v[8],basis[8])/frames);
    timing.Text=String.Format("处理均值  {0:0.0} μs      最近采样峰值  {1} μs      串口往返  {2:0.00} ms",Delta(v[9],basis[9])/frames,v[10],ms);
   }
   usb.Text=String.Format("USB 超时  {0}      端点重建  {1}      重建超时  {2}      当前阻塞  {3} ms",v[3],v[4],v[5],v[6]);
   winInfo.Text=win==null?"未匹配到唯一的转换器，Windows 曲线暂停":"Windows 数据包  "+(uint)win[0]+"    横轴  "+win[1]+(dt>=500&&basisPacket==win[0]&&Delta(v[2],basis[2])>0?"    ·    本轮包号未变化":"");
   if(basis==null||dt>=500){basis=v;basisPacket=win==null?(int?)null:win[0];}
   csv.Enqueue(string.Join(",",v)+","+(win==null?",":((uint)win[0])+","+win[1])+","+ms.ToString("F3",CultureInfo.InvariantCulture));
   if(csv.Count>15000)csv.Dequeue();
   points.Enqueue(new[]{(v[11]-512)/512.0,(v[12]-512)/512.0,win==null?double.NaN:win[1]/32768.0});
   if(points.Count>120)points.Dequeue();
   live.Children.Clear();Segment(live,0,92,live.ActualWidth,92,Line);
   var colors=new[]{Gold,Teal,Purple};
   for(int j=0;j<3;j++){
    Polyline line=null;int pos=120-points.Count;
    foreach(var pt in points){
     double x=pos++*live.ActualWidth/119;
     if(double.IsNaN(pt[j])){line=null;continue;}
     if(line==null)line=Add(live,new Polyline{Stroke=colors[j],StrokeThickness=2.6-.55*j,Opacity=.88});
     line.Points.Add(new Point(x,92-pt[j]*88));
    }
   }
  }
  async void PollPerformance(){
   if(polling||busy||dev==null)return;
   polling=true;var d=dev;var old=live;
   try{
    var timer=Stopwatch.StartNew();long[] v=await Task.Run(()=>d.Perf());timer.Stop();
    if(!disposed&&perfRunning&&page==6&&live==old&&dev==d)ShowPerf(v,ReadWindows(),timer.Elapsed.TotalMilliseconds);
   }catch(Exception ex){
    if(!disposed&&dev==d&&page==6&&live==old){
     perfRunning=false;perfButton.Content="开始监测";rates.Text="无法获取数据，请确认固件为 3.9.0。";
     if(!(ex is InvalidDataException))DropDevice();Note(ex.Message,true);Controls();
    }
   }finally{polling=false;}
  }
 }
}
