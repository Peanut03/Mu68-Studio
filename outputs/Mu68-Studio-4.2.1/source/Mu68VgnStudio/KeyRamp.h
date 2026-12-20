#pragma once
#include <stdint.h>
#include <math.h>
namespace sticks {
constexpr uint8_t defaultRamp=1;
// Advance once per output frame. Duplicate depth packets do not restart a segment.
// Speed: nominal 1/40-depth units/ms. Acceleration is signed along current motion.
struct KeyRamp {
  float out=0,origin=0,goal=0,velocity=0;
  uint32_t age=0;
  float duration=0,elapsed=0;
  bool moving=false;
  void clear(){*this=KeyRamp{};}
  float step(unsigned depth,unsigned peak,uint32_t us,unsigned mode){
    if(!depth||!peak){clear();return 0;}
    const float x=depth>=peak?1.0f:float(depth)/peak;
    if(!mode||us>40000){clear();return out=goal=x;}
    if(!us)return out;
    if(age<50000)age+=us;
    if(x!=goal){
      const float delta=40.0f*(x-goal);
      // A new movement after rest has no previous nonzero sample interval.
      // A conservative 6 ms prior leaves a one-step press smooth and a large jump fast.
      const bool start=!moving||age>=50000;
      const float dt=start?6.0f:fmaxf(1.0f,float(age)*0.001f);
      const float v=delta/dt;
      const float a=start?0.0f:(v-velocity)*(delta>0?1.0f:-1.0f)/dt;
      const float drive=fminf(1.0f,fmaxf(0.0f,(fabsf(v)-0.17f)*0.72f+
                               0.22f*fminf(1.0f,fmaxf(-1.0f,a))));
      duration=mode==2?8000.0f-5500.0f*drive:4000.0f-2500.0f*drive;
      elapsed=0;origin=out;goal=x;velocity=v;age=0;moving=true;
    }
    if(out==goal)return out;
    elapsed+=float(us);
    if(elapsed>=duration)return out=goal;
    const float u=elapsed/duration;
    // Bounded, monotone interpolation with an immediate response on the first frame.
    const float fraction=u*(0.5f+u*(1.5f-u));
    return out=origin+(goal-origin)*fraction;
  }
};
} // namespace sticks
