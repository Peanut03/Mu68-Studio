using System;
namespace Mu68Calibration {
 sealed partial class MouseModel {
  public bool Center;
  int px,py,age=6000,elapsed;
  bool moving,spring;
  float x,y,x0,y0;
  public int[] Step(Profile p,int dx,int dy,int us){
   return Basic(p,dx,dy,us);
  }
  internal static double Custom(Profile p,double r){
   if(!p.HasCurve||r<=0||r>=1)return r;
   var q=p.Observer;
   if(p.Inverse){
    double x=40*r;
    int j=x<=q[1]?0:x<=q[2]?1:x<=q[3]?2:3;
    double a=j==0?0:q[j],b=j==3?40:q[j+1];
    return .25*(j+(x-a)/(b-a));
   }
   int i=(int)(4*r);double lo=i==0?0:q[i]*.025,hi=i==3?1:q[i+1]*.025;
   return lo+(hi-lo)*(r*4-i);
  }
  int[] Basic(Profile p,int dx,int dy,int us){
   if(p.Player[0]==5)return Pad.Mouse(p.V,dx,dy,us,p);
   if(p.SignedRc||(p.Player[0]>=2&&p.Player[0]<=4))return Adaptive(p,dx,dy,us);
   int[] v=p.V;
   if(Center){px=py=dx=dy=0;moving=Center=false;x0=x;y0=y;spring=true;elapsed=0;}
   age+=us;
   if(age>5000){px=py=0;moving=false;age=6000;}
   if(dx!=0||dy!=0){
    if(!moving){
     if(px==0&&py==0)age=0;
     dx+=px;dy+=py;
     if(dx>=-1&&dx<=1&&dy>=-1&&dy<=1){px=dx;py=dy;dx=dy=0;}
     else px=py=0;
    }
    if(dx!=0||dy!=0){moving=true;age=0;}
   }
   if(p.Player[0]!=1)return Pad.Mouse(v,dx,dy,us,p);
   if(dx!=0||dy!=0){
    spring=false;float k=2.54f*v[18]*.01f/v[0];x+=dx*k;y+=dy*k;
    float r=(float)Math.Sqrt(x*x+y*y);if(r>1){x/=r;y/=r;}
   }else if(spring){
    elapsed+=us;float t=Math.Min(1,elapsed/120000f),k=(1-t)*(1-t)*(1+2*t);
    x=x0*k;y=y0*k;if(t>=1)spring=false;
   }
   int[] result=new int[2];int[] opts=(int[])v.Clone();opts[18]=100;
   Pad.Shape(opts,true,x,y,result,0,p);return result;
  }
 }
}