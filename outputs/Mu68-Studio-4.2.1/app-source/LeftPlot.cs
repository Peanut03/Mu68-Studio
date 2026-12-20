using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Mu68Calibration {
 sealed partial class Studio {
  void LeftTransition(Panel card){
   var row=GridCols(card,97,0,-1);
   row.Margin=M(0,4,0,3);
   T(At(row,0),"行程过渡",13);
   var picker=Choose(At(row,1),new[]{"原始直通","低延迟插值","顺滑插值"},cfg.Ramp,n=>{
    if(cfg.Ramp==n)return;
    cfg.Ramp=n;Changed();
   });
   picker.ToolTip="仅影响玩家模式的磁轴方向键。下图用同一组行程演示慢按、快按和回弹。";
   var duration=T(At(row,2),"",12,Teal,true);duration.Margin=M(10);
   duration.ToolTip="单次行程变化的估算过渡时间，不包括键盘和电脑本身的延迟。";
   if(dev!=null&&!dev.RampSupported)
    T(card,"旧固件仅支持原始直通。板端插值需 3.6.7 或更新固件。",12,Gold).Margin=M(0,3);
   var plot=Add(card,new LeftPlot{Height=104,Margin=M(0,5,0,4)});
   onValues+=()=>{
    duration.Text=cfg.Ramp==0?"无插值":cfg.Ramp==1?"约 1.5–4 ms":"约 2.5–8 ms";
    plot.SetMode(cfg.Ramp);
   };
  }

  // Fixed reference at 1x, zero dead zone and a 40-count travel range.
  // Compare two press/return rates without mixing in the user's static curve.
  sealed class LeftPlot:FrameworkElement {
   const int End=60;
   const double X0=48,RightInset=21,Top=33,BottomInset=24;
   static readonly Typeface Face=new Typeface("Microsoft YaHei UI");
   static readonly Pen Guide=new Pen(Line,1),Trace=new Pen(Teal,1.8),
    Original=new Pen(Muted,1.3){DashStyle=DashStyles.Dash};
   readonly double[] output=new double[End+1];
   int mode=-1,hover=-1;
   static int Depth(int t){
    if(t<3)return 19;
    if(t<12)return 20;
    if(t<21)return 21;
    if(t<30)return 20;
    if(t<42)return 19;
    if(t<45)return 20;
    if(t<48)return 21;
    return t<51?20:19;
   }
   internal void SetMode(int value){
    if(mode==value)return;
    mode=value;
    var ramp=new KeyRamp();
    // Let the 19-count starting position settle before the first visible sample.
    for(int i=-32;i<=End;i++){
     float y=ramp.Step(Depth(i),40,1000,mode);
     if(i>=0)output[i]=y*100;
    }
    InvalidateVisual();
   }
   double StepWidth{get{return (ActualWidth-X0-RightInset)/End;}}
   protected override void OnMouseMove(MouseEventArgs e){
    base.OnMouseMove(e);
    if(StepWidth<=0)return;
    var p=e.GetPosition(this);
    int i=(int)Math.Round((p.X-X0)/StepWidth);
    if(i<0||i>End||p.Y<Top-8||p.Y>ActualHeight-BottomInset+8)i=-1;
    if(i!=hover){hover=i;InvalidateVisual();}
   }
   protected override void OnMouseLeave(MouseEventArgs e){
    base.OnMouseLeave(e);hover=-1;InvalidateVisual();
   }
   static void Print(DrawingContext d,string text,double x,double y,Brush ink,double align=0){
    var ft=new FormattedText(text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,Face,11.5,ink,1.0);
    d.DrawText(ft,new Point(x-ft.Width*align,y));
   }
   protected override void OnRender(DrawingContext d){
    double w=ActualWidth,h=ActualHeight,dx=StepWidth,bottom=h-BottomInset;
    if(mode<0||dx<=0||bottom<=Top)return;
    d.DrawRoundedRectangle(Pearl,null,new Rect(0,0,w,h),8,8);
    if(hover<0){
     Print(d,"线性示例  ·  满程 40",9,5,Muted);
     d.DrawLine(Original,new Point(w-141,13),new Point(w-122,13));
     Print(d,"原始",w-118,5,Muted);
     d.DrawLine(Trace,new Point(w-79,13),new Point(w-60,13));
     Print(d,"输出",w-56,5,Teal);
    }else{
     Print(d,String.Format("{0} ms    ·    输入 {1} 格    →    输出 {2:0.##}%",hover,Depth(hover),output[hover]),9,5,Teal);
    }
    Func<double,double> y=p=>bottom-(p-47.5)/5*(bottom-Top);
    for(int i=0;i<=2;i++){
     double v=47.5+2.5*i;
     d.DrawLine(Guide,new Point(X0,y(v)),new Point(w-RightInset,y(v)));
     Print(d,v.ToString("0.#")+"%",X0-6,y(v)-8,Muted,1);
    }
    for(int i=0;i<=End;i+=20){
     double x=X0+i*dx;
     d.DrawLine(Guide,new Point(x,Top),new Point(x,bottom));
     Print(d,i==End?"60 ms":i.ToString(),x,bottom+4,Muted,.5);
    }
    var raw=new StreamGeometry();var line=new StreamGeometry();
    using(var a=raw.Open())using(var b=line.Open()){
     a.BeginFigure(new Point(X0,y(Depth(0)*2.5)),false,false);
     b.BeginFigure(new Point(X0,y(output[0])),false,false);
     for(int i=1;i<=End;i++){
      double x=X0+i*dx;
      if(Depth(i)!=Depth(i-1)){
       a.LineTo(new Point(x,y(Depth(i-1)*2.5)),true,false);
       a.LineTo(new Point(x,y(Depth(i)*2.5)),true,false);
       if(mode==0)b.LineTo(new Point(x,y(output[i-1])),true,false);
      }
      b.LineTo(new Point(x,y(output[i])),true,false);
     }
     a.LineTo(new Point(w-RightInset,y(Depth(End)*2.5)),true,false);
    }
    d.DrawGeometry(null,Original,raw);d.DrawGeometry(null,Trace,line);
    for(int i=0;i<=End;i++){
     if(Math.Abs(output[i]-Depth(i)*2.5)>.001)
      d.DrawEllipse(Teal,null,new Point(X0+i*dx,y(output[i])),2.1,2.1);
    }
    if(hover>=0){
     double x=X0+hover*dx;
     d.DrawLine(Original,new Point(x,Top),new Point(x,bottom));
     d.DrawEllipse(Teal,new Pen(White,1.5),new Point(x,y(output[hover])),4,4);
    }
   }
  }
 }
}
