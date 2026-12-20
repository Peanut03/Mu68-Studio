using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
namespace Mu68Calibration {
 static class ManualLinear {
  public static string DefaultPath {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Mu68 Studio","Manual-Default.mu68");}}
  // Only the mouse response fields are changed. Slots 0 through 3 are profile metadata.
  internal static void Use(Profile p){
   p.SelectMode(3);
   p.Player[1]=6;p.Player[2]=3;p.Player[3]=2;
   p.V[9]=p.V[20]=0;p.V[10]=p.V[11]=100;p.V[12]=1;
   Array.Clear(p.Observer,0,4);p.Validate();
  }
  internal static Profile Fallback(){
   var p=new Profile();p.V[1]=215;p.V[18]=101;Use(p);return p;
  }
  internal static Profile Startup(){
   if(File.Exists(DefaultPath)){
    try{
     if(new FileInfo(DefaultPath).Length<=4096){
      var lines=File.ReadAllLines(DefaultPath);
      if(lines.Length==2&&lines[0]=="MU68-STUDIO-3")return Profile.Parse(lines[1]);
     }
    }catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidDataException){}catch(FormatException){}
   }
   return Fallback();
  }
  internal static readonly int[] Pattern={0,1,1,0,1,1,1,0,1,1,0,1,0,1,1,0,1,0,1,1,0,1,1,1,0,1,1,0,0,1};
  internal static double Jitter(Profile p,int speed){
   var model=new MouseModel();double sum=0,square=0;int n=0;
   for(int i=0;i<240;i++){
    int v=model.Step(p,speed+Pattern[i%Pattern.Length],0,1000)[0]-512;
    if(i<60)continue;
    sum+=v;square+=v*v;n++;
   }
   return Math.Sqrt(Math.Max(0,square/n-sum*sum/(n*n)))*100/511;
  }
  internal static int Stop(Profile p){
   var m=new MouseModel();
   for(int i=0;i<80;i++)m.Step(p,4,0,1000);
   int last=0;
   for(int i=1;i<=32;i++)if(m.Step(p,0,0,1000)[0]!=512)last=i;
   return last==32?-1:last+1;
  }
  internal static bool Isolated(Profile p){
   var m=new MouseModel();
   for(int i=0;i<40;i++)if(m.Step(p,i%20==0?1:0,0,1000)[0]!=512)return false;
   return true;
  }
 }
 sealed partial class Studio {
  void ManualButton(Panel area){
   B(area,"线性低抖",()=>{
    ManualLinear.Use(cfg);ShowPage(0);Changed();
    Note("右杆已设为线性低抖，保留满速、倍率、键位和左杆。尚未写板。");
   },Pale,Teal).ToolTip="仅调整右杆。EMA 6 ms、3 ms 回中、1 计数门槛，关闭反曲线和反死区。";
  }
  void ManualPanel(Panel area){
   var card=Card(area,8);var bar=GridCols(card,-1,0);
   T(At(bar,0),"右杆稳定性试算",15,Ink,true).Margin=M(0,0,20);
   var result=T(At(bar,1),"",14,Teal,true);
   onValues+=()=>{
    if(cfg.Player[0]==1){result.Text="模拟拨杆保留位移，停手不会自动回中。";return;}
    int stop=ManualLinear.Stop(cfg);
    result.Text=String.Format("微动{0}   ·   慢移波动 {1:0.00}%   ·   回中 {2}",ManualLinear.Isolated(cfg)?"已过滤":"有输出",ManualLinear.Jitter(cfg,0),stop<0?">32 ms":stop+" ms");
   };
   result.ToolTip="固定 1 ms 间隔的合成输入。波动取低速样本的标准差，按右杆满量程折算。回中从停止发送位移开始计时。";
   Hint(card,"本地模拟，不读取游戏。保持同一速度比较波动，微动测试每 20 ms 输入 1 个计数。");
  }
  static void VerifyManual(){
   var p=ManualLinear.Fallback();p.Player[6]=2;p.V[3]=50;p.V[20]=18;p.Player[1]=4;
   var old=Profile.Parse(p.Encode());
   double before=ManualLinear.Jitter(p,0);
   ManualLinear.Use(p);
   Must(p.Player.Skip(4).SequenceEqual(old.Player.Skip(4))&&p.Observer.Skip(4).SequenceEqual(old.Observer.Skip(4)),"maps preserved");
   Must(p.V.Take(9).SequenceEqual(old.V.Take(9))&&p.V.Skip(13).Take(7).SequenceEqual(old.V.Skip(13).Take(7))&&p.Ramp==old.Ramp,"preserve calibration");
   Must(ManualLinear.Isolated(p)&&ManualLinear.Stop(p)==3&&ManualLinear.Jitter(p,0)<before,"manual stability");
   for(int x=-6;x<=6;x++){
    var m=new MouseModel();int[] v=null;
    for(int i=0;i<100;i++)v=m.Step(p,x,0,1000);
    Must(Math.Abs((v[0]-512)-x*(x<0?512:511)*25400*1.01/(800*215))<=.51&&v[1]==512,"steady linear");
   }
   p.SelectMode(6);new byte[]{38,6,15,26}.CopyTo(p.Observer,0);ManualLinear.Use(p);
   Must(!p.HasCurve&&!p.SignedRc&&p.Player[0]==3&&p.Player[1]==6&&p.V[20]==0,"one click reset");
   Console.WriteLine("PASS manual linear, original jitter {0:0.000}% new {1:0.000}%, stop 3ms",before,ManualLinear.Jitter(p,0));
  }
 }
}
