using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.Generic;
using System.Globalization;

namespace Mu68Calibration {
 sealed partial class Studio {
  // The discs use the same signed HID scaling as the two stick caps.
  sealed class Disc:FrameworkElement {
   internal int X=512,Y=512;
   internal Brush Color;
   static readonly Pen rim=new Pen(Line,1.5),axis=new Pen(C("BDCAD5"),1),
    half=new Pen(C("B6C9D2"),1){DashStyle=DashStyles.Dash};
   internal void Set(int x,int y){
    if(x==X&&y==Y)return;
    X=x;Y=y;InvalidateVisual();
   }
   protected override void OnRender(DrawingContext d){
    var mid=new Point(ActualWidth/2,ActualHeight/2);
    double r=Math.Min(mid.X,mid.Y)-9;if(r<=1)return;
    d.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
    d.DrawEllipse(Pearl,rim,mid,r,r);
    d.DrawLine(axis,new Point(mid.X-r,mid.Y),new Point(mid.X+r,mid.Y));
    d.DrawLine(axis,new Point(mid.X,mid.Y-r),new Point(mid.X,mid.Y+r));
    d.DrawEllipse(null,half,mid,r/2,r/2);
    var tip=new Point(mid.X+Norm(X)*r,mid.Y+Norm(Y)*r);
    d.DrawLine(new Pen(Color,3),mid,tip);
    d.DrawEllipse(Color,new Pen(White,2),tip,Math.Min(7,r*.17),Math.Min(7,r*.17));
   }
  }

  sealed class TestReadings {
   internal readonly Disc[] disks=new Disc[2];
   internal readonly TextBlock[] mags=new TextBlock[2],coords=new TextBlock[2],
     depth=new TextBlock[4],triggers=new TextBlock[2];
   internal readonly TextBlock buttons,hat,recent;
   readonly TextBlock sensor,caption,source;
   readonly Border[] keys=new Border[4];
   readonly Border top,bottom;
   readonly Grid keyRow,trigRow;
   readonly StackPanel details;
   readonly Border separator;
   readonly TextBlock[] keyLabel=new TextBlock[4];
   readonly int[] lastTravel={-1,-1,-1,-1};
   int? lastBits,lastHat;
   static readonly string[] common={"A","B","X","Y","LB","RB","View","Menu","LS","RS"};
   static TextBlock Center(Panel p,string label,double size,Brush brush,bool bold=false){
    var b=T(p,label,size,brush,bold);b.TextAlignment=TextAlignment.Center;return b;
   }
   static TextBlock Field(Panel p,string label,out TextBlock title){
    var row=GridCols(p,72,0);row.Margin=M(0,6);
    title=T(At(row,0),label,13,Muted);
    return T(At(row,1),"—",14,Ink,true);
   }
   internal TestReadings(Grid split,TextBlock state){
    source=state;
    var panel=At(split,2);
    var grid=new Grid();
    top=Box(panel,grid,White,Line,12,14);
    for(int i=0;i<2;i++){
     grid.ColumnDefinitions.Add(new ColumnDefinition());
     var col=At(grid,i);
     var color=i==0?Teal:Gold;
     var heading=GridCols(col,0,-1);heading.Margin=M(10,0,10);
     T(At(heading,0),i==0?"左摇杆":"右摇杆",14,Ink,true);
     mags[i]=T(At(heading,1),"0.0%",20,color,true);
     disks[i]=Add(col,new Disc{Color=color,Cursor=System.Windows.Input.Cursors.Cross});
     coords[i]=Center(col,"",13,Muted);
    }
    var line=Add(grid,new Border{Background=Line,Width=1,HorizontalAlignment=HorizontalAlignment.Center});
    Grid.SetColumnSpan(line,2);
    details=new StackPanel();
    bottom=Box(panel,details,White,Line,12,16);
    var bar=GridCols(details,0,-1);
    T(At(bar,0),"按键行程",15,Ink,true);
    sensor=T(At(bar,1),"",12,Muted);
    keyRow=GridCols(details,0,6,0,6,0,6,0);
    for(int i=0;i<4;i++){
     var inner=new Grid();
     keys[i]=Box(At(keyRow,i*2),inner,Pearl,null,7,0);
     inner.ColumnDefinitions.Add(new ColumnDefinition());
     inner.ColumnDefinitions.Add(new ColumnDefinition());
     keyLabel[i]=Center(At(inner,0),"WASD"[i].ToString(),14,Muted,true);
     depth[i]=Center(At(inner,1),"0",15,Ink,true);
    }
    trigRow=GridCols(details,0,0,0);
    for(int i=0;i<2;i++){
     var tr=At(trigRow,i,true);
     T(tr,i==0?"LT":"RT",14,Muted,true).Margin=M(0,0,9);
     triggers[i]=T(tr,"—",14,Ink,true);
    }
    var dpad=At(trigRow,2,true);
    T(dpad,"方向帽",13,Muted).Margin=M(0,0,8);hat=T(dpad,"—",14,Ink,true);
    separator=Add(details,new Border{Height=1,Background=Line});
    TextBlock buttonTitle;
    buttons=Field(details,"当前按钮",out buttonTitle);
    recent=Field(details,"最近输入",out caption);
   }
   internal void SizeFor(double viewport){
    bool small=viewport<545;
    double pad=small?10:16;
    top.Padding=new Thickness(small?8:14,small?7:16,small?8:14,small?7:16);
    bottom.Padding=new Thickness(pad);
    bottom.Margin=M(0,small?8:14);
    keyRow.Margin=M(0,small?5:12);
    trigRow.Margin=M(0,small?7:16);
    separator.Margin=M(0,small?6:15,0,small?0:6);
    foreach(var box in keys)box.Height=small?28:40;
    for(int i=0;i<2;i++){
     mags[i].FontSize=small?17:19;
     disks[i].Height=Math.Max(88,Math.Min(small?177:212,viewport-(small?317:422)));
     disks[i].Margin=M(0,small?0:9,0,small?0:7);
    }
   }
   internal void Irok(int mask){
    string extra="";
    for(int i=0;i<4;i++)if((mask&(1<<i))!=0)extra+=names[i];
    sensor.Text=mask==0?"单键实测":extra+" 辅助";
    sensor.Foreground=mask==0?Muted:Gold;
   }
   internal void Mode(bool active,bool magnetic,bool board){
    sensor.Foreground=Muted;
    source.Text=board?"板端监测":!active?"预览已停止":magnetic?"磁轴预览":"键鼠预览";
    source.Foreground=active||board?Teal:Muted;
    sensor.Text=board?"板上读数":!active?"等待读数":magnetic?"真实行程":"数字模拟";
    caption.Text=board?"板上模式":"最近输入";
   }
   internal void Input(int id,int action){
    recent.Text=Pad.Sources[id]+"  →  "+ButtonModes.Label(action);
    recent.ToolTip=recent.Text;
    recent.Foreground=action==0?Muted:Ink;
   }
   internal void Board(long[] a,bool live){
    Mode(false,false,true);
    if(!live)source.Text="板端快照";
    recent.Text=a[15]!=0?"观战":"玩家";recent.Foreground=Ink;
    sensor.Text=a[4]==0?"行程未连接":("行程已连接  ·  "+a[5]+" 帧");
   }
   internal void Clear(){
    recent.Text="—";recent.Foreground=Muted;

   }
   void Stick(int index,int x,int y){
    var disc=disks[index];
    if(x==disc.X&&y==disc.Y&&coords[index].Text.Length>0)return;
    disc.Set(x,y);
    double a=Norm(x),b=Norm(y);
    mags[index].Text=(100*Math.Min(1,Math.Sqrt(a*a+b*b))).ToString("0.0",CultureInfo.InvariantCulture)+"%";
    coords[index].Text=(index==0?"X  ":"Z  ")+x+(index==0?"      Y  ":"      Rz  ")+y;
   }
   static void Trigger(TextBlock t,bool down){
    string text=down?"按下":"—";if(t.Text==text)return;
    t.Text=text;t.Foreground=down?Teal:Muted;
   }
   internal void Show(ControllerView pad,int[] travel){
    Stick(0,pad.X,pad.Y);Stick(1,pad.Z,pad.Rz);
    for(int i=0;i<4;i++){
     int value=travel[i];if(lastTravel[i]==value)continue;
     lastTravel[i]=value;
     keys[i].Background=value>0?Pale:Pearl;
     keyLabel[i].Foreground=value>0?Teal:Muted;
     depth[i].Text=value.ToString();depth[i].Foreground=value>0?Teal:Ink;
    }
    Trigger(triggers[0],pad.LT);Trigger(triggers[1],pad.RT);
    if(lastHat!=pad.Hat){
     lastHat=pad.Hat;
     hat.Text=pad.Hat<0?"—":pad.Hat+"°";hat.Foreground=pad.Hat<0?Muted:Teal;
    }
    if(lastBits==pad.Bits)return;
    lastBits=pad.Bits;
    var hits=new List<string>();
    for(int j=1;j<=32;j++)if(pad.Down(j))hits.Add(j<=10?common[j-1]:"#"+j);
    buttons.Text=hits.Count==0?"无":String.Join(hits.Count>6?"  ":"  +  ",hits);
    buttons.FontSize=hits.Count>12?12:14;
    buttons.Foreground=hits.Count==0?Muted:Teal;
   }
  }
 }
}
