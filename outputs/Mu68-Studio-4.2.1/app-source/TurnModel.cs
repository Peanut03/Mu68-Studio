using System;
using System.IO;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Mu68Calibration {
 // Reference distance and the host application's angular speed are independent
 // of the converter's gain. They never go into the STICKS3 profile.
 sealed class TurnReference {
  public double Cm360,Turns=1,Seconds=1,PitchPercent=100;
  public string Source;
  public bool Measured;
  public double Yaw {get{return 360*Turns/Seconds;}}
  public double Limit {get{return Cm360*Turns/Seconds;}}
  public double IdealGain(int[] v){return v[1]/(10.0*Limit);}
  public TurnReference Copy(){return (TurnReference)MemberwiseClone();}
  internal static TurnReference Read(int dpi) {
   var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
     "Saved Games","Respawn","Apex","local","settings.cfg");
   try{
    if(File.Exists(path)&&new FileInfo(path).Length<1024*1024)
     return Parse(dpi,File.ReadAllText(path));
   }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
   return Parse(dpi,"");
  }
  internal static TurnReference Parse(int dpi,string text) {
   var m=Regex.Match(text,"(?mi)^[ \\t]*mouse_sensitivity[ \\t]+\"?([0-9]+(?:\\.[0-9]+)?)\"?[ \\t]*\\r?$");
   double sens;
   if(m.Success&&double.TryParse(m.Groups[1].Value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out sens)&&sens>0&&dpi>0){
    double cm=360*2.54/(dpi*.022*sens);
    if(cm>=.5&&cm<=1000)return new TurnReference{Cm360=cm,Source="腰射估算  ·  "+dpi+" DPI  ×  "+m.Groups[1].Value+
     (Regex.IsMatch(text,"(?mi)^\\s*m_acceleration\\s+\"?0(?:\\.0+)?\"?\\s*$")?"":"  ·  请复测")};
   }
   return new TurnReference{Cm360=30,Source="未读取到灵敏度，请填实测值"};
  }
 }

 // Foreground Raw Input packets are grouped by arrival millisecond. Rendering
 // never supplies a time step. This is a local model, not a read of the game.
 sealed class TurnModel {
  internal const int TrailSize=900;
  internal struct Trace {
   public double X,Y,U,V;
  }
  internal readonly Trace[] History=new Trace[TrailSize];
  internal int Index,Length;
  readonly int[] cfg,axis=new int[2],xs=new int[6],ys=new int[6];
  readonly double[] mouseSpeed=new double[50],stickSpeed=new double[50];
  readonly double degrees,full,vertical,outer;
  int cursor,sx,sy,dx,dy,at,phase,still;
  long clock;
  bool open;
  double sumMouse,sumStick;
  public double X,Y,U,V,MousePath,StickPath,PeakSpeed,PeakStick,PeakError,Deflection,PeakDeflection;
  public double RequiredYaw,PeakCm;
  public long Moving,Clipped;
  public double Error {get{return Math.Sqrt((X-U)*(X-U)+(Y-V)*(Y-V));}}
  public double MouseRate {get{return Math.Max(0,sumMouse*20);}}
  public double StickRate {get{return Math.Max(0,sumStick*20);}}
  public int Z {get{return axis[0];}}
  public int Rz {get{return axis[1];}}
  readonly Profile response;
  readonly MouseModel rc;
  public TurnModel(int[] v,TurnReference r,Profile profile=null) {
   response=profile;
   if(profile!=null&&(profile.SignedRc||profile.Player[0]==3)){
    response=Profile.Parse(profile.Encode());response.V=(int[])v.Clone();rc=new MouseModel();
   }
   cfg=(int[])v.Clone();
   degrees=360*2.54/(v[0]*r.Cm360);
   full=r.Yaw/1000;vertical=full*r.PitchPercent/100;
   outer=v[0]*v[1]*v[10]/(25400.0*v[18]);
   axis[0]=axis[1]=512;
   Record();
  }
  static double Signed(int h){return (h-512)/(h<512?512.0:511.0);}
  static double Bound(double y){return Math.Max(-90,Math.Min(90,y));}
  public static double Wrap(double x){return x-360*Math.Floor((x+180)/360);}
  void Record(){
   History[Index]=new Trace{X=X,Y=Y,U=U,V=V};
   Index=(Index+1)%TrailSize;Length=Math.Min(Length+1,TrailSize);
  }
  // One 1 ms sample. Preserve aggregate yaw across revolutions. Pitch is
  // limited separately for each cursor and cannot drift past a pole.
  internal void Step(int x,int y) {
   int n=rc!=null?1:cfg[12];
   sx+=x-xs[cursor];sy+=y-ys[cursor];
   xs[cursor]=x;ys[cursor]=y;cursor=(cursor+1)%n;
   if(rc!=null)rc.Step(response,x,y,1000).CopyTo(axis,0);else Pad.MouseInto(cfg,sx,sy,1000*n,axis,response);
   double a=Signed(axis[0]),b=Signed(axis[1]);
   Deflection=Math.Sqrt(a*a+b*b);
   if(sx!=0||sy!=0) {
    Moving++;
    double max=n*outer;
    if((double)sx*sx+(double)sy*sy>max*max+1e-9)Clipped++;
   }
   double mx=x*degrees,my=Bound(Y+y*degrees)-Y,ux=a*full,uy=Bound(V+b*vertical)-V;
   // The game would have to deliver this much angular velocity at full
   // deflection, even with an ideal linear response and independent scaling.
   double scaledPitch=my*full/vertical;
   RequiredYaw=Math.Max(RequiredYaw,1000*Math.Sqrt(mx*mx+scaledPitch*scaledPitch));
   PeakCm=Math.Max(PeakCm,Math.Sqrt((double)x*x+(double)y*y)*2540/cfg[0]);
   X+=mx;Y+=my;U+=ux;V+=uy;
   double m=Math.Sqrt(mx*mx+my*my),s=Math.Sqrt(ux*ux+uy*uy);
   MousePath+=m;StickPath+=s;
   sumMouse+=m-mouseSpeed[at];sumStick+=s-stickSpeed[at];
   mouseSpeed[at]=m;stickSpeed[at]=s;at=(at+1)%50;
   PeakSpeed=Math.Max(PeakSpeed,MouseRate);PeakStick=Math.Max(PeakStick,StickRate);
   PeakError=Math.Max(PeakError,Error);PeakDeflection=Math.Max(PeakDeflection,Deflection);
   if(x!=0||y!=0||sx!=0||sy!=0){
    if((m!=0||s!=0)&&++phase>=4){Record();phase=0;}
    still=0;
   }else if(still++==0&&phase>0){Record();phase=0;}
  }
  public void Advance(long ms) {
   if(!open){clock=ms;open=true;return;}
   if(ms<=clock)return;
   // At most six filter samples and fifty display samples can survive a gap.
   long elapsed=ms-clock;
   if(dx!=0||dy!=0||still<51){
    Step(dx,dy);dx=dy=0;
    for(int j=1;j<elapsed&&still<51;j++)Step(0,0);
   }
   clock=ms;
  }
  public void Add(long ms,int x,int y) {
   Advance(ms);
   dx=(int)Math.Max(-4000000L,Math.Min(4000000L,(long)dx+x));
   dy=(int)Math.Max(-4000000L,Math.Min(4000000L,(long)dy+y));
  }
  public void Finish(long ms){
   Advance(ms);Advance(clock+cfg[12]);
  }
 }

 // Keep only relative movement in memory for the open trial. Multiple packets
 // in a millisecond coalesce exactly as they do in TurnModel.Add.
 sealed class TurnTrial {
  const int Capacity=60000;
  readonly long[] ms=new long[Capacity];
  readonly int[] vx=new int[Capacity],vy=new int[Capacity];
  int used;
  long stop;
  bool overflow;
  public bool Available {get{return !overflow&&used>0;}}
  public bool Full {get{return overflow;}}
  public void Clear(){used=0;overflow=false;stop=0;}
  public void Input(TurnModel model,long now,int x,int y){
   if(x==0&&y==0)return;
   model.Add(now,x,y);
   if(overflow)return;
   if(used==0||ms[used-1]!=now){
    if(used>=Capacity){overflow=true;return;}
    ms[used]=now;vx[used]=vy[used]=0;used++;
   }
   int i=used-1;
   vx[i]=(int)Math.Max(-4000000L,Math.Min(4000000L,(long)vx[i]+x));
   vy[i]=(int)Math.Max(-4000000L,Math.Min(4000000L,(long)vy[i]+y));
  }
  public void Stop(TurnModel model,long now){stop=now;model.Finish(now);}
  public void Replay(TurnModel model){
   if(!Available)return;
   for(int i=0;i<used;i++)model.Add(ms[i],vx[i],vy[i]);
   model.Finish(stop);
  }
 }
}
