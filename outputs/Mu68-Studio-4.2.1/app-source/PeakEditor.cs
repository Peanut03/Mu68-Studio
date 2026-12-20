using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Globalization;
namespace Mu68Calibration {
 sealed partial class Studio {
  readonly TextBox[] peaks=new TextBox[4];
  readonly Grid[] peakRows=new Grid[4];
  readonly TextBlock[] peakHints=new TextBlock[4];
  StackPanel peakBatch;
  void AddPeakEditor(Panel card,int i){
   var row=peakRows[i]=GridCols(card,32,0,32);
   row.Margin=M(0,7,0,0);
   var box=peaks[i]=Add(At(row,1),new TextBox{Text=cfg.V[i+2].ToString(),FontSize=16,Height=34,VerticalContentAlignment=VerticalAlignment.Center,TextAlignment=TextAlignment.Center,Margin=M(4,0,4),BorderBrush=Line,Foreground=Ink});
   System.Windows.Automation.AutomationProperties.SetName(box,names[i]+" 满程");
   Action<int> step=delta=>box.Text=Math.Max(2,Math.Min(255,cfg.V[i+2]+delta)).ToString();
   foreach(int delta in new[]{-1,1}){
    var btn=B(At(row,delta<0?0:2),delta<0?"−":"+",()=>step(delta),Pale,Teal);
    btn.Margin=btn.Padding=M();btn.MinHeight=34;btn.FontSize=17;
    btn.ToolTip=names[i]+(delta<0?" 满程减一":" 满程加一");
   }
   var hint=peakHints[i]=T(card,"",12,Muted);hint.Margin=M(0,6,0,0);
   Action<int> draw=n=>{hint.Foreground=Muted;hint.Text=String.Format("每格 {0:0.##}%  ·  半程 {1:0.#}",100.0/n,n/2.0);};
   draw(cfg.V[i+2]);
   box.TextChanged+=(o,e)=>{
    if(page!=2||peaks[i]!=box||mu!=null)return;
    int n;
    if(!int.TryParse(box.Text.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out n)||n<2||n>255){
     peakErrors|=1<<i;box.BorderBrush=Gold;hint.Foreground=Gold;hint.Text="请输入 2–255 的整数";
     Controls();Note("满程无效。按 Esc 恢复上一个有效值。",true);return;
    }
    peakErrors&=~(1<<i);box.BorderBrush=Line;draw(n);
    if(n!=cfg.V[i+2]){
     InvalidateCalibration();cfg.V[i+2]=n;manualPeaks|=1<<i;calOnly=calOnly||!dirty;dirty=true;
    }
    Controls();
    if(peakErrors==0)Note("当前满程已更新。临时应用可试用，保存到板子后断电保留。");
   };
   box.PreviewKeyDown+=(o,e)=>{
    if(e.Key==Key.Escape)box.Text=cfg.V[i+2].ToString();
    else if(e.Key==Key.Up||e.Key==Key.Down)step(e.Key==Key.Up?1:-1);
    else if(e.Key!=Key.Enter)return;
    box.SelectAll();e.Handled=true;
   };
  }
  void SetAllPeaks(int n){
   if(mu!=null||n<2||n>255)return;
   for(int i=0;i<4;i++)peaks[i].Text=n.ToString();
   manualPeaks=15;calOnly=calOnly||!dirty;dirty=true;Controls();
   Note("四键满程已设为 "+n+"，传感器编号未变。");
  }
  void AddPeakBatch(Panel info){
   peakBatch=Stack(info,true);
   T(peakBatch,"统一满程",14,Ink,true).Margin=M(0,8,14,0);
   B(peakBatch,"将 W 的值用于四键",()=>{if((peakErrors&1)!=0){Note("请先修正 W 满程。",true);return;}SetAllPeaks(cfg.V[2]);},Pale,Teal);
   B(peakBatch,"四键设为 40",()=>SetAllPeaks(40));
   Hint(info,"每格百分比按线性、1× 和零死区计算。调整满程不会更改传感器编号。");
  }
 }
}