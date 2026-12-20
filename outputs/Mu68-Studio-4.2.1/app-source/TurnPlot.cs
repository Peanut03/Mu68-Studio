using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Mu68Calibration {
 sealed partial class Studio {
  // A rectangular 360° × 180° compass. Both paths use the same scale and
  // wrap independently. The error readout uses continuous, unwrapped yaw.
  sealed class TurnPlot:FrameworkElement {
   internal TurnModel Model;
   internal bool Running,HasTrial;
   internal string Notice;
   internal static readonly Brush Mint=C("43E1C2"),Amber=C("FFAE57"),Sky=C("A8BDCE"),
    Night=C("081626"),Surface=C("102338"),GridInk=C("223951"),Axis=C("3A5970");
   static readonly Typeface Face=new Typeface("Microsoft YaHei UI");
   static readonly Pen Hair=new Pen(GridInk,1),Cross=new Pen(Axis,1),
    NativePath=new Pen(Mint,2),StickPath=new Pen(Amber,2.5){DashStyle=new DashStyle(new[]{3.0,2.0},0)};
   static void Label(DrawingContext d,string text,double x,double y,double size,Brush brush,double align=0) {
    var t=new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,Face,size,brush,1.0);
    d.DrawText(t,new Point(x-align*t.Width,y));
   }
   static void LineTo(DrawingContext d,Pen p,double x,double y,double u,double v){
    d.DrawLine(p,new Point(x,y),new Point(u,v));
   }
   static string Deg(double v){return v.ToString("+0.0;-0.0;0.0")+"°";}
   static Point Project(Rect r,double x,double y){
    return new Point(r.X+r.Width*(TurnModel.Wrap(x)+180)/360,r.Y+r.Height*(y+90)/180);
   }
   static void Trace(DrawingContext d,Rect r,TurnModel m,bool native){
    var path=new StreamGeometry();
    using(var c=path.Open()){
     Point prev=new Point();
     for(int i=0;i<=m.Length;i++){
      var t=m.History[(m.Index+TurnModel.TrailSize-m.Length+i)%TurnModel.TrailSize];
      Point pt=i==m.Length?Project(r,native?m.X:m.U,native?m.Y:m.V):
        Project(r,native?t.X:t.U,native?t.Y:t.V);
      if(i==0||Math.Abs(prev.X-pt.X)>r.Width/2)c.BeginFigure(pt,false,false);
      else c.LineTo(pt,true,false);
      prev=pt;
     }
    }
    path.Freeze();d.DrawGeometry(null,native?NativePath:StickPath,path);
   }
   static void Indicator(DrawingContext d,Point p,bool native){
    if(native){
     d.DrawEllipse(Mint,new Pen(Night,2),p,5.5,5.5);
     var pen=new Pen(Mint,2);
     for(int i=-1;i<=1;i+=2){
      LineTo(d,pen,p.X+16*i,p.Y,p.X+22*i,p.Y);
      LineTo(d,pen,p.X,p.Y+16*i,p.X,p.Y+22*i);
     }
    }else d.DrawEllipse(null,new Pen(Amber,3),p,11,11);
   }
   static void Readout(DrawingContext d,Rect area,bool native,double x,double y,double speed,bool peak){
    Brush color=native?Mint:Amber;
    bool small=area.Width<310;
    double l=area.X+8;
    d.DrawEllipse(native?color:null,new Pen(color,2),new Point(l+5,area.Y+13),4.5,4.5);
    Label(d,native?"原生鼠标":"右杆模拟",l+20,area.Y,15,color);
    Label(d,(peak?"峰值 ":"")+speed.ToString("0.0")+" °/s",area.Right-9,area.Y-3,small?15:19,color,1);
    Label(d,"水平 "+Deg(x)+"     垂直 "+Deg(-y),l,area.Y+31,small?12:14,Sky);
   }
   protected override void OnRender(DrawingContext d){
    double w=ActualWidth,h=ActualHeight;
    if(Model==null||w<340||h<260)return;
    var m=Model;
    d.DrawRoundedRectangle(Surface,null,new Rect(0,0,w,h),14,14);
    double half=w/2;
    bool peak=!Running&&HasTrial;
    Readout(d,new Rect(16,14,half-28,54),true,m.X,m.Y,peak?m.PeakSpeed:m.MouseRate,peak);
    Readout(d,new Rect(half+12,14,half-28,54),false,m.U,m.V,peak?m.PeakStick:m.StickRate,peak);
    LineTo(d,Hair,half,15,half,62);
    Rect r=new Rect(52,88,w-88,Math.Max(100,h-173));
    d.DrawRectangle(Night,null,r);
    for(int i=-6;i<=6;i++){
     double x=r.Left+r.Width*(i+6)/12;
     LineTo(d,i==0?Cross:Hair,x,r.Top,x,r.Bottom);
     if(i%2==0)Label(d,(i>0?"+":"")+(i*30)+"°",x,r.Bottom+8,12,Sky,.5);
    }
    for(int i=-3;i<=3;i++){
     double y=r.Top+r.Height*(i+3)/6;
     LineTo(d,i==0?Cross:Hair,r.Left,y,r.Right,y);
     if(r.Height>210||Math.Abs(i)==3||i==0)Label(d,(i<0?"+":"")+(-i*30)+"°",r.Left-9,y-9,11.5,Sky,1);
    }
    Point center=Project(r,0,0);
    foreach(double angle in new[]{30.0,60.0}){
     d.DrawEllipse(null,new Pen(GridInk,1){DashStyle=DashStyles.Dash},center,
       r.Width*angle/360,r.Height*angle/180);
    }
    d.PushClip(new RectangleGeometry(r));Trace(d,r,m,true);Trace(d,r,m,false);
    Point a=Project(r,m.X,m.Y),b=Project(r,m.U,m.V);
    if(Math.Abs(a.X-b.X)<r.Width/2&&Math.Abs(a.X-b.X)+Math.Abs(a.Y-b.Y)>26)
     d.DrawLine(new Pen(Sky,1){DashStyle=DashStyles.Dot},a,b);
    d.Pop();
    Indicator(d,b,false);Indicator(d,a,true);
    if(!Running&&m.MousePath==0&&r.Height>190){
     Label(d,"按空格开始，水平移动鼠标",center.X,center.Y+34,16,White,.5);
     Label(d,"两个标记从同一点出发",center.X,center.Y+62,13,Sky,.5);
    }
    string caption=Notice??(m.Clipped>0?"已出现满推限速，快速移动时右杆可能跟不上":
      Running?"慢移、快移，再向反方向移动。停手后可查看落点。":HasTrial?"调整参数可用同一段鼠标轨迹重新计算。":"横轴每 360° 循环，读数保留完整圈数。");
    Label(d,caption,w/2,h-37,w<600?12:13,(Notice!=null||m.Clipped>0)?Amber:Sky,.5);
   }
  }
 }
}
