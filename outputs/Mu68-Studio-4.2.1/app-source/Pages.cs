using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
namespace Mu68Calibration{
 sealed partial class Studio{
  Action onValues;
  sealed class Graph:FrameworkElement{
   public Func<double,double> Response,Before;
   public bool ShowBefore;
   public Brush Accent;

   static void Print(DrawingContext d,string text,double x,double y,Brush ink){
    var fmt=new FormattedText(text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),11.5,ink,1.0);
    d.DrawText(fmt,new Point(x,y));
   }
   protected override void OnRender(DrawingContext d){
    double w=ActualWidth-59,h=ActualHeight-34;if(w<10||h<10)return;
    d.DrawRoundedRectangle(Pearl,null,new Rect(0,0,ActualWidth,ActualHeight),8,8);
    for(int i=0;i<=4;i++){
     double x=38+w*i/4,y=12+h-h*i/4;
     d.DrawLine(new Pen(Line,1),new Point(x,12),new Point(x,h+12));
     d.DrawLine(new Pen(Line,1),new Point(38,y),new Point(38+w,y));
     if(i%2==0){Print(d,(25*i)+"%",4,y-8,Muted);Print(d,(25*i)+"%",x-11,h+13,Muted);}
    }
    if(ShowBefore&&Before!=null){
     var guide=new StreamGeometry();
     using(var ctx=guide.Open()){
      ctx.BeginFigure(new Point(38,h+12),false,false);
      for(int i=1;i<=160;i++)ctx.LineTo(new Point(38+i*w/160,12+h*(1-Before(i/160.0))),true,false);
     }
     d.DrawGeometry(null,new Pen(Muted,1.5){DashStyle=DashStyles.Dash},guide);
    }
    var path=new StreamGeometry();
    using(var ctx=path.Open()){
     ctx.BeginFigure(new Point(38,h+12),true,false);
     for(int i=0;i<=160;i++)ctx.LineTo(new Point(38+i*w/160,12+h*(1-Response((double)i/160))),true,false);
     ctx.LineTo(new Point(38+w,12+h),false,false);
    }
    var fill=Accent.Clone();fill.Opacity=.09;
    d.DrawGeometry(fill,new Pen(Accent,2.5),path);
    for(int j=1;j<=3;j++)d.DrawEllipse(Accent,new Pen(White,1.5),new Point(38+w*j/4,12+h*(1-Response(j*.25))),4,4);
   }
  }
  void Field(Panel pan,string label,int index,int low,int high,double scale,string unit,int step=1){
   var row=GridCols(pan,97,0,65,44);row.Margin=M(0,4,0,3);
   T(At(row,0),label,13);
   var slider=Add(At(row,1),new Slider{Foreground=index==20||index==0||index==1||index==12||index==18||(index>=9&&index<=11)?Gold:Teal,Minimum=low,Maximum=high,Value=cfg.V[index],TickFrequency=step,IsSnapToTickEnabled=true,SmallChange=step,LargeChange=Math.Max(step,(high-low)/10),Margin=M(1,0,10)});
   var input=Add(At(row,2),new TextBox{Text=(cfg.V[index]/scale).ToString(scale==1?"0":scale==10?"0.0":"0.00",CultureInfo.InvariantCulture),TextAlignment=TextAlignment.Right,Padding=M(2,4,5,4),FontSize=13,BorderBrush=Line,Foreground=Ink});
   T(At(row,3),unit,11.8,Muted).Margin=M(4);
   bool sync=false;Func<string> show=()=> (cfg.V[index]/scale).ToString(scale==1?"0":scale==10?"0.0":"0.00",CultureInfo.InvariantCulture);
   slider.ValueChanged+=(o,e)=>{if(sync)return;sync=true;cfg.V[index]=(int)Math.Round(slider.Value);input.Text=show();input.Background=White;sync=false;Changed();};
   input.TextChanged+=(o,e)=>{
    if(sync)return;
    double n;
    if(!double.TryParse(input.Text.Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n)||n*scale<low-.0001||n*scale>high+.0001){input.Background=Orange;return;}
    sync=true;input.Background=White;cfg.V[index]=(int)Math.Round(n*scale);slider.Value=cfg.V[index];sync=false;Changed();
   };
   input.LostKeyboardFocus+=(o,e)=>{sync=true;input.Text=show();input.Background=White;sync=false;};
   input.KeyDown+=(o,e)=>{if(e.Key==Key.Enter){Keyboard.ClearFocus();e.Handled=true;}};
   input.ToolTip="范围 "+low/scale+" – "+high/scale;
  }
  double Curve(int j,double r,bool applyAnti=true){
   int[] v=cfg.V;int i=j==0?6:9;
   double a=v[i]/100.0,z=v[i+1]/100.0;
   double x=r*v[17+j]/100.0;
   double mag=x<=a?0:x>=z?1:Math.Pow((x-a)/(z-a),v[i+2]/100.0);return Pad.Compensate(j==1?MouseModel.Custom(cfg,mag):mag,applyAnti?v[19+j]:0);
  }
  void SetSpeed(int speed10){
   cfg.V[1]=speed10;cfg.V[9]=0;cfg.V[10]=cfg.V[11]=cfg.V[18]=100;cfg.V[12]=1;
   ShowPage(0);Changed();
  }
  void Sticks(){
   if(status.Text=="监测只读，不修改板上配置。")Note("可在下方编辑右杆响应曲线。选择滤波模式后可对比轨迹。");
   var title=GridCols(body,0,-1);PageTitle(At(title,0),"双摇杆响应","上方曲线表示输入比例与摇杆幅度。调整后可在输入测试中预览。");
   var presets=At(title,1,true);
   ManualButton(presets);
   B(presets,"全屏视角校准",OpenTurns,Teal,White).IsEnabled=cfg.Player[0]!=1;
   B(presets,"恢复线性低延迟",()=>{
    var d=new Profile();
    Array.Clear(cfg.Observer,0,4);cfg.SelectMode(0);
    cfg.Ramp=dev!=null&&!dev.RampSupported?0:1;
    foreach(int i in new[]{6,7,8,9,10,11,12,17,18,19,20})cfg.V[i]=d.V[i];ShowPage(0);Changed();
   },Pale,Teal);
   var grid=GridCols(body,0,14,0);
   for(int j=0;j<=1;j++){
    int side=j;bool right=side==1;int i=right?9:6;Brush color=right?Gold:Teal;
    var col=At(grid,j*2);col.VerticalAlignment=VerticalAlignment.Top;
    var card=Card(col);var bar=GridCols(card,0,-1);
    T(At(bar,0),right?"右摇杆  ·  VGN 鼠标":"左摇杆  ·  Mu68 磁轴",17,Ink,true);
    var type=T(At(bar,1),"",13,color,true);
    var graph=Add(card,new Graph{Accent=color,Response=x=>Curve(side,x),Before=x=>Curve(side,x,false),Height=130,Margin=M(0,10,0,8)});
    var caption=T(card,"",13,color,true);caption.Margin=M(0,0,0,7);
    Field(card,"灵敏度",17+j,10,500,100,"×");
    Field(card,"反死区",19+j,0,300,10,"%");
    var antiHint=T(card,"",12,Muted);antiHint.Margin=M(0,1,0,4);
    onValues+=()=>{antiHint.Text=cfg.V[19+side]==0?"已关闭 · 保留原始幅度，0.1% 一档。":
     String.Format("虚线为补偿前  ·  1% → {0:0.##}%  ·  零输入仍回中",100*Pad.Compensate(.01,cfg.V[19+side]));};
    if(right){
     var select=Add(card,new ComboBox{ItemsSource=new[]{"速度映射 · 停手回中","模拟拨杆 · 上滚回中","自适应平滑 · 低速跟随","EMA · 指数平均","One Euro · 变速滤波","无滤波 · 直接输出","RC · 正负可调"},SelectedIndex=cfg.Player[0]<=6?cfg.Player[0]:0,Height=32,Margin=M(0,6)});
     select.SelectionChanged+=(o,e)=>{if(select.SelectedIndex<0)return;cfg.SelectMode(select.SelectedIndex);Changed();ShowPage(0);};
     Field(card,"鼠标 DPI",0,100,32000,1,"DPI",50);
     if(cfg.Player[0]!=1){
     Field(card,"基准满速",1,20,1500,10,"cm/s");
     if(cfg.SignedRc||(cfg.Player[0]>=2&&cfg.Player[0]<=4))AdaptiveControls(card);else if(cfg.Player[0]==0)Field(card,"采样窗口",12,1,6,1,"帧");
     var preset=Stack(card,true);preset.Margin=M(0,5,0,0);
     B(preset,"17 cm/s 满推",()=>SetSpeed(170),Orange,Gold);
     B(preset,"40 计数 / ms 满推",()=>{
      int target=(int)Math.Round(1016000.0/cfg.V[0]);
      if(target>1500||target<20){Note("此 DPI 超出了快捷设置的满速范围。",true);return;}SetSpeed(target);},Pearl,Ink);
     }else Hint(card,"停手保持杆位，反向移动可回拉。上滚约 120 ms 回中，移动可打断。");
    }else{
     LeftTransition(card);
     foreach(int k in new[]{0,1,2,3})Field(card,"WASD"[k]+" 满程",k+2,2,255,1,"");
    }
    var advanced=Add(card,new Expander{Header="高级曲线设置",Margin=M(0,9,0,0),IsExpanded=cfg.V[i]!=0||cfg.V[i+1]!=100||cfg.V[i+2]!=100});
    var settings=new StackPanel();advanced.Content=settings;
    Field(settings,"内死区",i,0,30,1,"%");
    Field(settings,"满偏输入",i+1,60,100,1,"%");
    Field(settings,"响应指数",i+2,50,250,100,"");
    Hint(settings,"反死区抬高有效输出的起点，过大会放大微动。严格线性请将两种死区设为 0%、满偏设为 100%、指数设为 1.00。");
    var explain=T(card,"",12.5,Muted);explain.LineHeight=20;explain.Margin=M(0,11);
    onValues+=()=>{
     graph.ShowBefore=cfg.V[19+side]!=0;graph.InvalidateVisual();var v=cfg.V;
     type.Text=(!right||!cfg.HasCurve)&&v[19+side]==0&&v[i]==0&&v[i+1]==100&&v[i+2]==100?"线性":right&&cfg.Inverse?"反曲线":"自定义";
     if(right){
      double full=v[1]*v[10]/(10.0*v[18]);
      if(cfg.Player[0]==1){
       caption.Text=String.Format("模拟拨杆 · 约 {0:0.##} mm 满推",10.0*v[10]/v[18]);
       explain.Text="开始预览时居中。上滚只用于回中，灵敏度控制满推距离。需 3.7.1 固件。";
       return;
      }
      if(cfg.Player[0]>=3){
       caption.Text=String.Format("{0}   ·   基准满推 {1:0.##} cm/s",ModeName(cfg),full);
       explain.Text=cfg.SignedRc?"正值平滑，负值增强速度变化，0 关闭 RC。负值可能放大抖动，建议从 −0.5 ms 试起。":cfg.Player[0]==5?"保留微小输入，停手立即回中。":cfg.Player[0]==4?"二维速度变化越快，平滑越弱。低速平滑值控制基础时间常数。":"以固定时间常数平滑，反向时清除历史。";
       return;
      }
      if(cfg.Player[0]==2){
       caption.Text=String.Format("自适应平滑   ·   满推 {0:0.##} cm/s",full);
       explain.Text="慢移时按时间平均，快移时接近直通，反向清除历史。下方显示滤波前后的横向输出。";
       return;
      }
      caption.Text=String.Format("满推速度 {0:0.##} cm/s    ·    {1} 帧采样",full,v[12]);
      explain.Text=String.Format("孤立 1 计数已过滤。连续 1 计数 / ms → {0:0.##}%。",100*Curve(1,25400.0/(v[0]*v[1])))+(v[12]==1?"每帧直接按速度输出，不做跨帧平滑。":"多帧平均会降低抖动，也会延缓回中。")+" 倍率越高，推满所需速度越低。";
     }else{
      caption.Text=String.Format("W 稳态  1 → {0:0.##}%    ·    20 → {1:0.##}%",100*Curve(0,1.0/v[2]),100*Curve(0,20.0/v[2]));
      explain.Text=cfg.Ramp==0?"直通模式逐格输出实际行程。满程 40、线性 1× 时每格 2.5%。":
       "按下和回弹的速度、加速度决定过渡快慢。停稳后按上图输出，读数归零时立即回中。";
     }
    };
   }
   ManualPanel(body);
   CurvePanel();
   if(cfg.Player[0]>=2)ComparePanel();
   var proof=Card(body,8);var p=GridCols(proof,120,0,104,-1);
   T(At(p,0),"左杆行程试算",13,Ink,true);
   var demo=Add(At(p,1),new Slider{Minimum=0,Maximum=40,Value=1,Foreground=Teal,TickFrequency=1,IsSnapToTickEnabled=true,Margin=M(0,0,18)});
   var readout=T(At(p,2),"",14,Teal,true);
   var pick=At(p,3,true);
   foreach(int k in new[]{0,1,20,40}){int u=k;var b=B(pick,u.ToString(),()=>demo.Value=u,Pale,Teal);b.Padding=M(12,3,12,3);b.MinHeight=30;}
   Action show=()=>{readout.Text=String.Format("{0} → {1:0.##}%",demo.Value,100*Curve(0,Math.Min(1,demo.Value/cfg.V[2])));};
   demo.ValueChanged+=(o,e)=>show();onValues+=show;
   var cols=GridCols(proof,120,0,104,-1);cols.Margin=M(0,8);
   bool sim=cfg.Player[0]==1;
   T(At(cols,0),sim?"右杆距离试算":"右杆速度试算",13,Ink,true);
   var speed=Add(At(cols,1),new Slider{Minimum=0,Maximum=340,Value=85,Foreground=Gold,TickFrequency=1,IsSnapToTickEnabled=true,Margin=M(0,0,18)});
   var output=T(At(cols,2),"",13,Gold,true);var options=At(cols,3,true);
   foreach(int k in (sim?new[]{0,50,100}:new[]{0,85,170})){int u=k;var b=B(options,(k/10.0).ToString("0.#")+(sim?" mm":" cm/s"),()=>speed.Value=u,Orange,Gold);b.Padding=M(7,3,7,3);b.MinHeight=30;}
   Action velocity=()=>{double basis=sim?100:cfg.V[1];speed.Maximum=Math.Max(sim?120:340,Math.Ceiling(basis*100.0/cfg.V[18]));output.Text=String.Format("{0:0.#} → {1:0.#}%",speed.Value/10,100*Curve(1,speed.Value/basis));};
   speed.ValueChanged+=(o,e)=>velocity();onValues+=velocity;
   onValues();
  }
  bool watchEdit;string search="";int filter;
  static readonly int[] MapTargets=new[]{0}.Concat(Enumerable.Range(1,10)).Concat(Enumerable.Range(33,7))
      .Concat(Enumerable.Range(42,5)).Concat(Enumerable.Range(11,22)).ToArray();
  static string MapName(int target){
   if(target>=11&&target<=32)return Pad.Targets[target]+" · 仅 HID";
   return Pad.Targets[target].Replace("按住","");
  }
  static string[] Sharing(byte[] map,int target){
   if(!ButtonModes.CanToggle(target))return new string[0];
   return Enumerable.Range(4,map.Length-4).Where(i=>Pad.Sources[i]!=null&&ButtonModes.Target(map[i])==target)
    .Select(i=>Pad.Sources[i]+(ButtonModes.IsTimed(map[i])?"（"+ButtonModes.TimedName(map[i])+"）":ButtonModes.IsToggle(map[i])?"（切换）":"（按住）")).ToArray();
  }
  void Mapping(){
   var title=GridCols(body,0,-1);
   T(At(title,0),"按键映射",25,Ink,true);
   var rows=new StackPanel();
   var help=new TextBlock{Foreground=Muted,FontSize=13,Margin=M(0,11,0,4),TextWrapping=TextWrapping.Wrap};
   Action refresh=null;
   var options=At(title,1,true);
   var presetStatus=T(options,"C 切换 B   ·   左 Ctrl 按住 B   /   Apex 手柄蹲伏选「按住」",13,Teal,true);
   var preset=B(options,"套用蹲伏预设",()=>{
    if(watchEdit)return;
    cfg.Player[6]=ButtonModes.Encode(2,true);cfg.Player[103]=ButtonModes.Encode(2,false);
    search="";filter=0;Changed();ShowPage(1);
    Note("已设为 C 切换 B、左 Ctrl 按住 B。请在 Apex 手柄设置中选「按住」蹲伏。");
   },Pale,Teal);
   preset.Margin=M();
   presetStatus.ToolTip=preset.ToolTip="预设只修改玩家的 C 和左 Ctrl。3.7.1 中左 Shift 新按下可解除 C 锁定，跳跃时 A 与 B 最多重叠 32 ms。\nC 锁定 B 后，按左 Ctrl 接管，松开即站起。\n空格映射为「按住 A」时，按下空格解除 C 锁定。按住左 Ctrl 时可连续点空格，B 保持按下。";
   Hint(body,dev!=null&&!dev.AdsCancelSupported?"当前板子未支持自动解镜，仅在预览生效。":"玩家模式 · X、Y、LB、双肩键、地图、背包、近战和十字键会解除切换式 LT。按住式 LT 仍跟随按键。");
   Hint(body,"「按住」跟随按键时长。「切换」按一次开启，再按一次关闭。共用同一按钮时，只要有键按住或切换开启，就会持续输出。");
   Action<byte> setTimer=null;
   var paintDuration=DurationField(body,v=>setTimer(v));
   var card=Card(body);var toolbar=GridCols(card,124,126,0,-1);
   var modes=Choose(At(toolbar,0),new[]{"玩家映射","观战映射"},watchEdit?1:0,n=>{watchEdit=n==1;refresh();});
   var show=Choose(At(toolbar,1),new[]{"全部输入","已绑定","未绑定","鼠标","已修改","共用输出","切换键"},filter,n=>{filter=n;refresh();});
   modes.Margin=show.Margin=M(0,0,9);
   var searchBox=Add(At(toolbar,2),new TextBox{Padding=M(8,5,7,5),Text=search,Margin=M(0,0,10),BorderBrush=Line,ToolTip="搜索键名、动作、输出或触发方式"});
   var right=At(toolbar,3,true);
   B(right,"清空搜索",()=>{searchBox.Clear();show.SelectedIndex=0;});
   B(right,"还原本页",()=>{if(Ask("仅还原当前模式的按键表？")){if(watchEdit){var old=cfg.Observer;cfg.Observer=Pad.Defaults(true);Array.Copy(old,cfg.Observer,4);}else {var original=cfg.Player;cfg.Player=Pad.Defaults(false);Array.Copy(original,cfg.Player,4);}refresh();Changed();}},Pale,Teal).Margin=M();
   card.Children.Add(help);
   var hd=GridCols(card,123,0,200,126,90,68);hd.Background=Pearl;hd.Margin=M(0,6,0,0);hd.Height=35;
   string[] labels={"实体输入","Apex 原始动作","手柄输出","触发方式","共用输出","恢复"};
   for(int j=0;j<labels.Length;j++)T(At(hd,j),labels[j],13,Muted,true).Margin=M(9);
   var scroll=Add(card,new ScrollViewer{Content=rows,Height=Math.Max(230,Math.Min(532,Height-462)),VerticalScrollBarVisibility=ScrollBarVisibility.Visible,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
   var targets=MapTargets.Select(MapName).ToArray();
   string[] regular={"按住","切换"};
   refresh=()=>{
    rows.Children.Clear();scroll.ScrollToTop();byte[] table=watchEdit?cfg.Observer:cfg.Player;var defaults=Pad.Defaults(watchEdit);
    var order=new[]{6,103,9,21,30,31,32,26,4,22,7,128,129,130,131,132,133,134,44,104,25,8,10}.Concat(Enumerable.Range(0,135)).Distinct();
    string q=search.Trim();
    var badges=new Dictionary<int,TextBlock>();
    Action groups=()=>{
     var lookup=MapTargets.ToDictionary(i=>i,i=>Sharing(table,i));
     foreach(var pair in badges){
      var group=lookup[ButtonModes.Target(table[pair.Key])];
      var text=pair.Value;
      text.Text=group.Length>1?group.Length+" 键":"—";
      text.Foreground=group.Length>1?Teal:Muted;
      text.ToolTip=group.Length>1?String.Join("\n",group):null;
     }
     bool matched=cfg.Player[6]==41&&cfg.Player[103]==2;
     preset.Visibility=!watchEdit&&!matched?Visibility.Visible:Visibility.Collapsed;
     presetStatus.Visibility=!watchEdit&&matched?Visibility.Visible:Visibility.Collapsed;
     help.Text="显示 "+rows.Children.Count+" 条    ·    搜索键名或动作    ·    悬停查看共用按键    ·    "+(dev!=null&&!dev.ModesSupported?"旧固件仅支持 B、LT 切换":"XInput 不输出扩展按钮 11–32");
    };
    // The player duration control remains usable when search hides the 3 row.
    setTimer=value=>{
     if(watchEdit||!cfg.RequiresTimedY)return;
     if(table[ButtonModes.Three]!=value){table[ButtonModes.Three]=value;groups();Changed();}
     paintDuration();
    };
    foreach(int x in order){
     int k=x;string s=Pad.Sources[k];if(String.IsNullOrEmpty(s))continue;
     if(filter==1&&table[k]==0||filter==2&&table[k]!=0||filter==3&&k<128||filter==4&&defaults[k]==table[k]||
       filter==5&&Sharing(table,ButtonModes.Target(table[k])).Length<2||filter==6&&!ButtonModes.IsToggle(table[k]))continue;
     if(q.Length>0&&((q.Length==1&&q[0]<128)?!s.Equals(q,StringComparison.OrdinalIgnoreCase):(s+" "+Pad.Hints[k]+" "+MapName(ButtonModes.Target(table[k]))+" "+ButtonModes.Label(table[k])).IndexOf(q,StringComparison.OrdinalIgnoreCase)<0))continue;
     var row=GridCols(rows,123,0,200,126,90,51);row.Height=44;
     var key=T(At(row,0),s,13,Ink,true);key.Margin=M(8);
     var hint=T(At(row,1),String.IsNullOrWhiteSpace(Pad.Hints[k])?"—":Pad.Hints[k],12.5,Muted);
     hint.Margin=M(8,0,8);hint.TextWrapping=TextWrapping.NoWrap;hint.TextTrimming=TextTrimming.CharacterEllipsis;hint.ToolTip=hint.Text;
     Action<byte> set=null;bool updating=false;
     var target=Choose(At(row,2),targets,Array.IndexOf(MapTargets,ButtonModes.Target(table[k])),n=>{
      if(!updating)set(ButtonModes.Encode(MapTargets[n],ButtonModes.IsToggle(table[k])));
     });
     var mode=Choose(At(row,3),regular,-1,n=>{
      if(!updating)set(n==2&&ButtonModes.SupportsTimedY(watchEdit,k,table[k])?ButtonModes.TimedY:ButtonModes.Encode(table[k],n==1));
     });
     target.Tag="target-"+k;mode.Tag="mode-"+k;
     System.Windows.Automation.AutomationProperties.SetName(target,s+" 手柄输出");
     System.Windows.Automation.AutomationProperties.SetName(mode,s+" 触发方式");
     target.Margin=mode.Margin=M(6,0,8);target.FontSize=mode.FontSize=13;
     var shared=badges[k]=T(At(row,4),"",13,Teal,true);shared.Margin=M(10);
     var undo=B(At(row,5),"↺",()=>set(defaults[k]),Pearl,Teal);undo.FontSize=18;undo.Padding=M(3,0,3);undo.MinHeight=30;undo.ToolTip="恢复默认输出和触发方式";undo.Tag="undo-"+k;
     set=value=>{
      bool changed=table[k]!=value;table[k]=value;updating=true;
      target.SelectedIndex=Array.IndexOf(MapTargets,ButtonModes.Target(value));
      mode.IsEnabled=ButtonModes.CanToggle(value);
      bool canTime=ButtonModes.SupportsTimedY(watchEdit,k,value);
      bool timed=ButtonModes.IsTimed(value);
      mode.ItemsSource=canTime?new[]{"按住","切换",timed?ButtonModes.TimedName(value):"定时长按"}:regular;
      mode.SelectedIndex=mode.IsEnabled?(timed?2:ButtonModes.IsToggle(value)?1:0):-1;
      mode.Visibility=mode.IsEnabled?Visibility.Visible:Visibility.Hidden;
      mode.ToolTip=canTime?"选择定时长按，在上方编辑秒数。松开再按会重新计时，按住不连发。":"同一输出有多个切换键时，全部松开后才能再次切换。";
      mode.Foreground=timed?Gold:ButtonModes.IsToggle(value)?Teal:Ink;
      mode.FontWeight=mode.SelectedIndex>0?FontWeights.SemiBold:FontWeights.Normal;
      undo.IsEnabled=value!=defaults[k];row.Background=undo.IsEnabled?Pale:White;
      updating=false;
      if(k==ButtonModes.Three&&!watchEdit)paintDuration();
      if(changed){groups();Changed();}
     };
     if(k==ButtonModes.Three&&!watchEdit)setTimer=set;
     set(table[k]);
    }
    groups();paintDuration();
   };
   searchBox.TextChanged+=(o,e)=>{search=searchBox.Text;refresh();};refresh();
  }
 }
}
