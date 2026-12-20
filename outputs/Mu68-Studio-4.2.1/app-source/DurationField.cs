using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Mu68Calibration {
 sealed partial class Studio {
  bool durationInvalid;
  static bool ParseDuration(string text,out int tenths){
   tenths=0;
   string value=text.Trim().Replace('。','.').Replace('，','.').Replace(',','.').Replace('．','.');
   decimal number;
   if(!Decimal.TryParse(value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out number)
     ||number<0.1m||number>15m||number*10m!=Decimal.Truncate(number*10m))return false;
   tenths=(int)(number*10m);return true;
  }
  Action DurationField(Panel parent,Action<byte> change){
   var row=new Grid();
   var box=Box(parent,row,Pale,null,9,0);box.Margin=M(0,10);box.Padding=M(13,8,13,8);
   var layout=GridCols(row,-1,-1,0,-1);
   T(At(layout,0),"主键盘 3  →  Y",14,Teal,true).Margin=M(0,0,18);
   var stepper=At(layout,1,true);
   T(stepper,"长按",13,Ink,true).Margin=M(0,0,8);
   Action<int> step=null;
   var minus=B(stepper,"−",()=>step(-1));
   var input=Add(stepper,new TextBox{Tag="duration-seconds",Width=70,Height=32,MaxLength=8,
      TextAlignment=TextAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,BorderBrush=Teal,
      FontSize=15,Foreground=Ink,FontWeight=FontWeights.SemiBold,Padding=M(2,0,2,0),
      ToolTip="输入秒数，或用上下方向键以 0.1 秒为单位调整。"});
   InputMethod.SetIsInputMethodEnabled(input,false);
   System.Windows.Automation.AutomationProperties.SetName(input,"3 键长按 Y 的秒数");
   var plus=B(stepper,"+",()=>step(1));
   foreach(var b in new[]{minus,plus}){b.MinHeight=32;b.Width=32;b.Padding=M();b.Margin=M(4,0,4,0);b.FontSize=17;}
   minus.Tag="duration-decrease";plus.Tag="duration-increase";
   T(stepper,"秒",13,Ink,true).Margin=M(4,0,16);
   var hint=T(At(layout,2),"",12.5,Muted);
   var reset=B(At(layout,3),"恢复 0.8 秒",()=>change(ButtonModes.TimedY),White,Teal);
   reset.MinHeight=32;reset.Padding=M(10,4,10,4);reset.Margin=M(8);reset.Tag="duration-default";
   bool drawing=false,typing=false;
   Func<int> current=()=>ButtonModes.Tenths(cfg.Player[ButtonModes.Three]);
   Action<bool> validation=invalid=>{
    input.BorderBrush=invalid?Gold:Teal;
    hint.Foreground=invalid?Gold:Muted;
    hint.Text=invalid?"请输入 0.1–15 秒，最多一位小数":"可直接输入 0.1–15 秒，每次增减 0.1 秒";
    if(durationInvalid!=invalid){durationInvalid=invalid;Controls();}
   };
   Action paint=()=>{
    int n=current();bool show=!watchEdit&&n!=0;
    box.Visibility=show?Visibility.Visible:Visibility.Collapsed;
    if(!show){validation(false);return;}
    minus.IsEnabled=n>ButtonModes.MinTenths;plus.IsEnabled=n<ButtonModes.MaxTenths;
    if(typing)return;
    drawing=true;
    try{input.Text=ButtonModes.Seconds(cfg.Player[ButtonModes.Three]);}finally{drawing=false;}
    validation(false);
   };
   step=by=>{
    int n=Math.Max(ButtonModes.MinTenths,Math.Min(ButtonModes.MaxTenths,current()+by));
    change(ButtonModes.TimedCode(n));paint();
   };
   input.TextChanged+=(o,e)=>{
    if(drawing||watchEdit||!cfg.RequiresTimedY)return;
    int n;bool valid=ParseDuration(input.Text,out n);validation(!valid);
    if(!valid)return;
    typing=true;
    try{change(ButtonModes.TimedCode(n));}finally{typing=false;}
   };
   input.PreviewKeyDown+=(o,e)=>{
    if(e.Key==Key.Up||e.Key==Key.Down){step(e.Key==Key.Up?1:-1);input.SelectAll();e.Handled=true;}
    else if(e.Key==Key.Escape||e.Key==Key.Enter){
     if(!durationInvalid||e.Key==Key.Escape)paint();
     input.SelectAll();e.Handled=true;
    }
   };
   input.LostKeyboardFocus+=(o,e)=>{if(!durationInvalid)paint();};
   return paint;
  }
 }
}
