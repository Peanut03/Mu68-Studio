using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Windows.Media;
using System.Windows.Input;
namespace Mu68Calibration{
 sealed partial class Studio{
  static string ModeName(Profile p){
   var names=new[]{"速度映射","模拟拨杆","自适应平滑","EMA","One Euro","无滤波","RC"};
   return names[p.Player[0]<7?p.Player[0]:0];
  }
  static readonly Brush Purple=C("7654B5");
  static void Segment(Canvas c,double x,double y,double u,double v,Brush b){
   Add(c,new Line{X1=x,Y1=y,X2=u,Y2=v,Stroke=b,IsHitTestVisible=false});
  }
  void CurvePanel(){
   var card=Card(body,10);var row=Stack(card,true);
   T(row,"右杆响应曲线",16,Ink,true);
   var values=T(row,"",13,Teal,true);values.Width=245;
   B(row,"线性",()=>{Array.Clear(cfg.Observer,0,4);Changed();},Pale,Teal);
   B(row,"精细控制",()=>{new byte[]{39,8,19,31}.CopyTo(cfg.Observer,0);Changed();});
   B(row,"传统补偿 · 估算",()=>{new byte[]{38,6,15,26}.CopyTo(cfg.Observer,0);Changed();},Tint,Blue);
   var invert=B(row,"反曲线",()=>{
    if(!cfg.HasCurve){new byte[]{38,10,20,30}.CopyTo(cfg.Observer,0);}
    else if(cfg.Inverse)cfg.Observer[0]=39;
    else if(cfg.Invertible)cfg.Observer[0]=38;
    else {Note("相同高度的区段不能唯一求逆。请将三点调成 0% 与 100% 之间的严格递增值。",true);return;}
    Changed();
   },Pale,Teal);
   var inputs=Stack(card,true);inputs.Margin=M(0,8,0,0);
   var key=T(inputs,"",13,Muted);key.Width=152;
   var fields=new ComboBox[3];bool sync=false;
   var choices=System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(System.Linq.Enumerable.Range(0,41),n=>(n*2.5).ToString("0.#")+"%"));
   for(int i=1;i<=3;i++){
    int k=i;
    T(inputs,(i*25)+"% → ",13,Muted).Margin=M(9,0,0,0);
    fields[k-1]=Choose(inputs,choices,k*10,n=>{
     if(sync)return;
     var q=cfg.Observer;
     if(!cfg.HasCurve)new byte[]{39,10,20,30}.CopyTo(q,0);
     int sep=cfg.Inverse?1:0;
     int low=(k==1?0:q[k-1])+sep,high=(k==3?40:q[k+1])-sep;
     if(n<low||n>high){
      sync=true;fields[k-1].SelectedIndex=q[k];sync=false;
      Note("此点可选 "+(low*2.5)+"% 至 "+(high*2.5)+"%。请先调相邻点。",true);return;
     }
     q[k]=(byte)n;Changed();
    },86);
   }
   var c=Add(card,new Canvas{Height=156,Background=Pearl,Margin=M(0,10)});
   var note=T(card,"",13,Muted);note.LineHeight=20;
   Func<int,double> src=i=>i==0?0:i==4?1:cfg.HasCurve?cfg.Observer[i]*.025:i*.25;
   Func<int,double> y=i=>144-132*src(i);
   Action draw=()=>{
    sync=true;
    for(int i=1;i<=3;i++)fields[i-1].SelectedIndex=(int)Math.Round(src(i)*40);
    sync=false;
    key.Text=cfg.Inverse?"游戏转速占比 · 估算":"正向曲线 · 输出幅度";
    invert.Content=cfg.Inverse?"改回正向":"反曲线";
    note.Text=cfg.Inverse?"蓝线是右杆反曲线，虚线是估计的游戏响应。拖动白点或选择三档转速占比，蓝线会自动求逆。预设仅供起调，不含游戏额外转向加速。":"拖动白点调整原曲线，每格 2.5%。「反曲线」对这三个点求逆。「传统补偿」载入一组估算值。点「线性」清除本段调整，保留反死区。";
    values.Text="   "+(cfg.Inverse?"反曲线":cfg.HasCurve?"自定义":"线性")+"    "+String.Format("{0:0.#}%  /  {1:0.#}%  /  {2:0.#}%",100*MouseModel.Custom(cfg,.25),100*MouseModel.Custom(cfg,.5),100*MouseModel.Custom(cfg,.75));
    double w=c.ActualWidth-32;if(w<=0)return;c.Children.Clear();
    var line=new Polyline{Stroke=cfg.Inverse?Muted:Teal,StrokeThickness=cfg.Inverse?1.5:2.5};
    var inv=new Polyline{Stroke=Blue,StrokeThickness=2.8};
    if(cfg.Inverse)line.StrokeDashArray=new DoubleCollection{4,3};
    for(int i=0;i<=4;i++){
     Segment(c,16,12+33*i,w+16,12+33*i,Line);
     Segment(c,16+w*i/4,12,16+w*i/4,144,Line);
     line.Points.Add(new Point(16+w*i/4,y(i)));
     inv.Points.Add(new Point(16+w*src(i),144-33*i));
    }
    Segment(c,16,144,w+16,12,Muted);c.Children.Add(line);if(cfg.Inverse)c.Children.Add(inv);
    for(int i=1;i<4;i++){
     var node=Add(c,new Ellipse{Width=16,Height=16,Fill=White,Stroke=cfg.Inverse?Muted:Teal,StrokeThickness=4,Cursor=Cursors.SizeNS});
     Canvas.SetLeft(node,8+w*i/4);Canvas.SetTop(node,y(i)-8);
    }
   };
   int drag=0;
   c.MouseLeftButtonDown+=(o,e)=>{
    var pos=e.GetPosition(c);double w=c.ActualWidth-32;
    for(int i=1;i<=3;i++)if(Math.Abs(pos.X-16-w*i/4)<17&&Math.Abs(pos.Y-y(i))<18){
     drag=i;c.CaptureMouse();e.Handled=true;break;
    }
   };
   c.MouseMove+=(o,e)=>{
    if(!c.IsMouseCaptured||drag==0)return;
    var q=cfg.Observer;if(!cfg.HasCurve)new byte[]{39,10,20,30}.CopyTo(q,0);
    int val=(int)Math.Round((144-e.GetPosition(c).Y)*40/132);
    int sep=cfg.Inverse?1:0;
    q[drag]=(byte)Math.Max((drag==1?0:q[drag-1])+sep,Math.Min((drag==3?40:q[drag+1])-sep,val));Changed();
   };
   c.MouseLeftButtonUp+=(o,e)=>{drag=0;c.ReleaseMouseCapture();};
   c.SizeChanged+=(o,e)=>draw();onValues+=draw;

  }
  readonly int[] replayX=new int[1024],replayY=new int[1024];
  int replayEnd,replayPos;
  void ComparePanel(){
   var card=Card(body,10);var row=Stack(card,true);
   T(row,"同一轨迹对比   ",16,Ink,true);
   bool recorded=replayEnd>0;
   var desc=T(row,"",13,Muted);desc.Width=240;
   var canvas=Add(card,new Canvas{Height=152,Background=Pearl,ClipToBounds=true,Margin=M(0,8)});
   var legend=Stack(card,true);
   var colors=new[]{Gold,Blue,Purple,Teal,Ink};int[] modes=cfg.SignedRc?new[]{5,3,4,2,6}:new[]{5,3,4,2};
   var labels=new TextBlock[modes.Length];
   for(int j=0;j<modes.Length;j++)labels[j]=T(legend,"",13,colors[j],true);
   Action plot=()=>{
    double width=canvas.ActualWidth;if(width<1)return;
    canvas.Children.Clear();Segment(canvas,0,76,width,76,Line);
    int n=recorded?Math.Min(512,replayEnd):120;
    desc.Text=recorded?"键鼠预览回放   ·   "+n+" ms":"慢移 / 反向 / 快移   ·   120 ms";
    var p=Profile.Parse(cfg.Encode());
    for(int j=0;j<modes.Length;j++){
     p.SelectMode(modes[j]);var model=new MouseModel();double residue=0;
     var path=new Polyline{Stroke=colors[j],StrokeThickness=cfg.Player[0]==modes[j]?2.7:1.45};
     for(int t=0;t<n;t++){
      double speed=t<10?0:t<50?1.6:t<70?-4:t<94?18:0;
      residue+=speed*cfg.V[0]/2540;int dx=(int)Math.Round(residue);residue-=dx;
      int k=(replayEnd-n+t)%1024;
      int z=model.Step(p,recorded?replayX[k]:dx,recorded?replayY[k]:0,1000)[0];
      path.Points.Add(new Point(t*width/Math.Max(1,n-1),76-(z-512)*.14));
     }
     canvas.Children.Add(path);
     model=new MouseModel();int lag=-1;
     int target=Math.Max(4,(int)Math.Round(p.V[0]*p.V[1]/50800.0));
     for(int t=0;t<30;t++)model.Step(p,2,0,1000);
     int start=model.Step(p,2,0,1000)[0];
     var direct=Profile.Parse(p.Encode());direct.Player[0]=5;
     int end=new MouseModel().Step(direct,target,0,1000)[0];
     if(end>start)for(int t=0;t<40;t++)if(model.Step(p,target,0,1000)[0]*2>=start+end){lag=t;break;}
     labels[j].Text=ModeName(p)+"   "+(lag<0?"—":lag+" ms")+"       ";
    }
   };
   B(row,"示例",()=>{recorded=false;plot();},Pale,Teal);
   B(row,"最近一次移动",()=>{if(replayEnd>0){recorded=true;plot();}else Note("先用直连电脑的鼠标在输入测试中开启键鼠预览。");});
   canvas.SizeChanged+=(o,e)=>plot();onValues+=plot;
   Hint(card,"图中显示横向输出。图例为 1 ms 采样下，持续慢移加速到约半速时达到变化量 50% 的模拟延迟。无有效速度差时显示 —。");
  }
 }
}
