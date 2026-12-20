using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
namespace Mu68Calibration {
 sealed partial class MouseModel {
  float fx,fy,dfx,dfy,prevX,prevY;
  int count,quiet,gap,wx,wy,lastX,lastY;
  readonly int[] xs=new int[8],ys=new int[8],ts=new int[8];
  static int[] Zero(){return new[]{512,512};}
  internal static int Param(Profile p,int i){
   int v=p.Player[i];return v>0&&v<=(i==3?4:8)?v:(i==1?4:i==2?3:2);
  }
  int[] Adaptive(Profile p,int x,int y,int dt){
   int span=Param(p,1)*1000,stop=Param(p,2)*1000,gate=Param(p,3)-1;
   if(dt<=0||dt>40000){count=quiet=gap=wx=wy=lastX=lastY=0;moving=false;return Zero();}
   quiet+=dt;gap+=dt;
   if(gap>12000){wx=wy=0;gap=dt;moving=false;}
   if(x!=0||y!=0){
    if(!moving){
     if(wx==0&&wy==0)gap=dt;
     wx+=x;wy+=y;
     if(Math.Abs(wx)<=gate&&Math.Abs(wy)<=gate)return Zero();
     if(Math.Abs(x)<=gate&&Math.Abs(y)<=gate){x=wx;y=wy;dt=gap;}
     wx=wy=0;moving=true;
    }
    if((long)x*lastX+(long)y*lastY<0)count=0;
    lastX=x;lastY=y;quiet=gap=0;
   }else if(quiet>=stop){count=lastX=lastY=0;quiet=stop;return Zero();}
   if(count==0&&x==0&&y==0)return Zero();
   if(p.SignedRc){
    int rc=p.Player[1]-20;
    if(rc==0)return Pad.Mouse(p.V,x,y,dt,p);
    float ratio=25400000f/((float)p.V[0]*p.V[1]*dt);
    float u=x*ratio,v=y*ratio;
    float n=(float)Math.Sqrt(u*u+v*v);if(n>1){u/=n;v/=n;n=1;}
    if(count==0){fx=fy=0;count=1;}
    float a=dt/(dt+Math.Abs(rc)*500f);
    if(rc<0){
     fx+=a*(n-fx);if(n==0)return Zero();
     float gain=Math.Max(.5f,1+.75f*(n-fx)/n);
     u*=gain;v*=gain;
     float len=(float)Math.Sqrt(u*u+v*v);if(len>1){u/=len;v/=len;}
    }else{
     if(fx*u+fy*v<0)fx=fy=0;
     fx+=a*(u-fx);fy+=a*(v-fy);
     float fadeRc=quiet>1000&&stop>1000?(float)(stop-quiet)/(stop-1000):1;
     u=fx*fadeRc;v=fy*fadeRc;
    }
    var axes=Zero();Pad.Shape(p.V,true,u,v,axes,0,p);return axes;
   }
   if(p.Player[0]==3||p.Player[0]==4){
    float rate=25400000f/((float)p.V[0]*p.V[1]*dt),vx=x*rate,vy=y*rate;
    float n=(float)Math.Sqrt(vx*vx+vy*vy);if(n>1){vx/=n;vy/=n;}
    if(count==0){fx=prevX=vx;fy=prevY=vy;dfx=dfy=0;count=1;}
    float tau=span*.5f;
    if(p.Player[0]==4){
     float a=dt/(dt+5305f);
     dfx+=a*((vx-prevX)*1e6f/dt-dfx);dfy+=a*((vy-prevY)*1e6f/dt-dfy);
     tau=159155f/(159155f/tau+2f*(float)Math.Sqrt(dfx*dfx+dfy*dfy));
    }
    prevX=vx;prevY=vy;float alpha=dt/(dt+tau);
    fx+=alpha*(vx-fx);fy+=alpha*(vy-fy);
    float f=quiet>1000&&stop>1000?(float)(stop-quiet)/(stop-1000):1;
    var z=Zero();Pad.Shape(p.V,true,fx*f,fy*f,z,0,p);return z;
   }
   count=Math.Min(count+1,8);
   for(int i=count-1;i>0;i--){xs[i]=xs[i-1];ys[i]=ys[i-1];ts[i]=ts[i-1];}
   xs[0]=x;ys[0]=y;ts[0]=dt;
   float sx=0,sy=0;int used=0;
   for(int i=0;i<count&&used<span;i++){
    int t=Math.Min(ts[i],span-used);sx+=(float)xs[i]*t/ts[i];sy+=(float)ys[i]*t/ts[i];used+=t;
   }
   float k=25400000f/(p.V[0]*p.V[1]),ix=x*k/dt,iy=y*k/dt;
   float mix=Math.Min(1,Math.Max(0,((float)Math.Sqrt(ix*ix+iy*iy)-.30f)/.55f));
   mix=mix*mix*(3-2*mix);if(mix>=1)count=1;
   float fade=quiet>1000&&stop>1000?(float)(stop-quiet)/(stop-1000):1;
   int[] result=new int[2];Pad.Shape(p.V,true,(sx*k/used*(1-mix)+ix*mix)*fade,(sy*k/used*(1-mix)+iy*mix)*fade,result,0,p);return result;
  }
 }
 sealed partial class Studio {
  void AdaptiveControls(Panel p){
   string[] labels={"","低速平滑","停手回中","起步过滤"};
   if(cfg.SignedRc){
    var line=GridCols(p,97,0,68);
    T(At(line,0),"RC 滤波",13);
    var rc=Add(At(line,1),new Slider{Minimum=-20,Maximum=20,Value=cfg.Player[1]-20,TickFrequency=1,IsSnapToTickEnabled=true,SmallChange=1,LargeChange=2,Foreground=Gold});
    var label=T(At(line,2),"",13,Gold,true);label.TextAlignment=TextAlignment.Right;
    Action paintRc=()=>{label.Text=cfg.RcMs.ToString("+0.0;-0.0;0.0")+" ms";rc.Foreground=label.Foreground=cfg.RcMs<0?Blue:cfg.RcMs>0?Gold:Muted;};
    rc.ValueChanged+=(o,e)=>{cfg.Player[1]=(byte)(20+Math.Round(rc.Value));paintRc();Changed();};paintRc();
    var bar=Stack(p,true);bar.Margin=M(0,4,0,2);
    B(bar,"−1 增强",()=>rc.Value=-2,Tint,Blue);
    B(bar,"归零",()=>rc.Value=0,Pearl,Muted);
    B(bar,"+2 平滑",()=>rc.Value=4,Orange,Gold);
    rc.ToolTip="−10 至 +10 ms，方向键每格 0.5 ms。零值仅关闭 RC，保留起步过滤。";
   }
   for(int j=cfg.SignedRc?2:1;j<=3;j++){
    int i=j;var row=GridCols(p,97,0,68);row.Margin=M(0,5,0,4);
    T(At(row,0),labels[i],13);
    var slider=Add(At(row,1),new Slider{Minimum=1,Maximum=i==3?4:8,Value=MouseModel.Param(cfg,i),TickFrequency=1,IsSnapToTickEnabled=true,SmallChange=1,LargeChange=1,Foreground=Gold});
    var value=T(At(row,2),"",13,Gold,true);value.TextAlignment=TextAlignment.Right;
    Action paint=()=>value.Text=i==3?(slider.Value-1)+" 计数":slider.Value+" ms";paint();
    slider.ValueChanged+=(o,e)=>{cfg.Player[i]=(byte)Math.Round(slider.Value);paint();Changed();};
   }
  }
  FrameworkElement tracePanel;
  Canvas traceArea;
  Polyline traceRaw,traceResult;
  int traceN;
  readonly int[] traceA=new int[160],traceB=new int[160];
  void BuildTrace(){
   tracePanel=null;
   if(cfg.Player[0]<2)return;
   var card=Card(body,8);
   tracePanel=card.Parent as Border??(FrameworkElement)card;
   var row=Stack(card,true);
   T(row,"电脑预览 · 横向响应",14,Ink,true);
   T(row,"     原始速度",13,Gold,true);T(row,"     平滑输出",13,Teal,true);
   T(row,"     最近 160 ms · 按电脑收到事件的时间估算",12,Ink);
   traceArea=Add(card,new Canvas{Height=84,Background=Pearl,ClipToBounds=true});
   traceRaw=Add(traceArea,new Polyline{Stroke=Gold,StrokeThickness=1.4});
   traceResult=Add(traceArea,new Polyline{Stroke=Teal,StrokeThickness=2});
  }
  long traceTime=-1;
  int traceDx,traceDy;
  MouseModel traceModel=new MouseModel();
  void CollectTrace(long now,int x,int y){
   if(traceTime<0||now-traceTime>160){
    traceTime=now;traceModel=new MouseModel();traceDx=traceDy=traceN=0;
   }
   while(traceTime<now){
    int slot=replayPos++%1024;replayX[slot]=traceDx;replayY[slot]=traceDy;
    if(traceDx!=0||traceDy!=0)replayEnd=replayPos;
    if(replayPos-replayEnd>=512&&replayEnd>0)replayPos=replayEnd+511;
    int i=traceN++%160;
    traceA[i]=Pad.Mouse(cfg.V,traceDx,traceDy,1000)[0];
    traceB[i]=traceModel.Step(cfg,traceDx,traceDy,1000)[0];
    traceDx=traceDy=0;traceTime++;
   }
   traceDx+=x;traceDy+=y;
  }
  void TraceMouse(long now){
   tracePanel.Visibility=Visibility.Visible;
   CollectTrace(now,0,0);
   var u=new PointCollection();var v=new PointCollection();
   for(int j=Math.Max(0,traceN-160);j<traceN;j++){
    double pos=(160+j-traceN)*traceArea.ActualWidth/159;
    u.Add(new Point(pos,42-(traceA[j%160]-512)*.078));
    v.Add(new Point(pos,42-(traceB[j%160]-512)*.078));
   }
   traceRaw.Points=u;traceResult.Points=v;
  }
 }
}
