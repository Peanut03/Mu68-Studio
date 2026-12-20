using System;
namespace Mu68Calibration {
 // Same monotone segment and change-to-change timing as KeyRamp.h.
 sealed class KeyRamp {
  float value,origin,goal,velocity,duration,elapsed;
  int age;
  bool moving;
  internal void Clear(){
   value=origin=goal=velocity=duration=elapsed=0;age=0;moving=false;
  }
  internal float Step(int depth,int peak,int elapsedUs,int mode){
   if(depth<=0||peak<=0){Clear();return 0;}
   float x=depth>=peak?1f:(float)depth/peak;
   if(mode==0||elapsedUs>40000){Clear();return value=goal=x;}
   if(elapsedUs<=0)return value;
   if(age<50000)age+=elapsedUs;
   if(x!=goal){
    float delta=40f*(x-goal);
    bool start=!moving||age>=50000;
    float dt=start?6f:Math.Max(1f,age*0.001f);
    float v=delta/dt;
    float a=start?0f:(v-velocity)*(delta>0?1f:-1f)/dt;
    float drive=Math.Min(1f,Math.Max(0f,(Math.Abs(v)-0.17f)*0.72f+
                            0.22f*Math.Min(1f,Math.Max(-1f,a))));
    duration=mode==2?8000f-5500f*drive:4000f-2500f*drive;
    elapsed=0;origin=value;goal=x;velocity=v;age=0;moving=true;
   }
   if(value==goal)return value;
   elapsed+=elapsedUs;
   if(elapsed>=duration)return value=goal;
   float u=elapsed/duration;
   float fraction=u*(0.5f+u*(1.5f-u));
   return value=origin+(goal-origin)*fraction;
  }
 }
}
