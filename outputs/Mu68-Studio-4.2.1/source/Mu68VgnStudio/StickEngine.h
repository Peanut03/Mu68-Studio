#pragma once
#include <math.h>
#include <stdint.h>
#include "KeyRamp.h"

namespace sticks {
constexpr uint32_t frameUs=1000;
constexpr unsigned sourceCount=135;
constexpr unsigned mainThree=32;
// 主键盘 3 的定时 Y 用一个字节表示。旧版 47 仍是 1.5 秒，拒绝重复编码 118。
constexpr uint32_t timedYMs(unsigned action){
  if(action==47)return 1500;
  return action>=104 && action<=253 && action!=118 ? (action-103)*100u : 0;
}
constexpr uint8_t defaultTimedY=111;
static_assert(timedYMs(defaultTimedY)==800,"Default main 3 duration");
enum Field : unsigned {
  Dpi, FullSpeed10, PeakW, PeakA, PeakS, PeakD,
  LDead, LOuter, LPower, RDead, ROuter, RPower, Window,
  PosW, PosA, PosS, PosD, LGain, RGain, ParamCount
};
// STICKS3 前 17 项沿用 STICKS2。速度单位 0.1 cm/s，指数和倍率的单位是 0.01。
struct Config { uint16_t v[ParamCount]; uint8_t map[2][sourceCount]; };
constexpr Config low={{100,20,2,2,2,2, 0,60,50, 0,60,50, 1,0,0,0,0,10,10},{}};
constexpr Config high={{32000,1500,255,255,255,255, 30,100,250, 30,100,250, 6,
                        65535,65535,65535,65535,500,500},{}};
constexpr Config makeDefaults(){
  Config c={{800,170,40,40,40,40, 0,100,100, 0,100,100, 1,514,770,771,772,100,100},{}};
  uint8_t *p=c.map[0];
  p[26]=43; p[7]=44; p[22]=45; p[4]=46;          // W D S A
  p[44]=1; p[103]=2; p[6]=41; p[9]=p[21]=3;     // Space / 左 Ctrl 按住 B / C 切换 B / F+R
  p[30]=p[31]=4; p[mainThree]=defaultTimedY;     // 1、2 按住 Y，主键盘 3 定时 Y
  p[20]=5; p[29]=39;                             // Q / Z
  p[16]=p[40]=7; p[43]=p[12]=8; p[41]=42;        // M,Enter / Tab,I / Esc
  p[104]=9; p[25]=10;                             // 左 Shift / V
  p[34]=p[82]=35; p[79]=36; p[11]=p[81]=37; p[5]=p[17]=p[80]=38;
  p[128]=34; p[129]=40; p[130]=6; p[131]=36; p[132]=5;
  const uint8_t extra[]={35,36,37,38,27,23,58,59,105,53,63,65,67,69};
  const uint8_t watch[]={13,14,15,18,19,24,28,89,90,91,92,93,94,95,96,97,84,85,86,87,99,47,48,46,73};
  for(unsigned i=0;i<sizeof(extra);i++)p[extra[i]]=11+i;
  for(unsigned i=0;i<sizeof(watch);i++)c.map[1][watch[i]]=1+i;
  return c;
}
constexpr Config defaults=makeDefaults();
// 保留旧版的 LT=40、B=41。其他 1..39 动作加 64 编码切换，
// 每种动作只接受一个切换码。0、菜单复位和摇杆方向不能切换。
constexpr unsigned toggleTarget(unsigned action){
  if(action==40)return 33;
  if(action==41)return 2;
  return action>=65 && action<=103 && action!=66 && action!=97 ? action-64 : 0;
}
inline bool valid(const Config& c) {
  for(unsigned i=0;i<ParamCount;i++)if(c.v[i]<low.v[i]||c.v[i]>high.v[i])return false;
  for(unsigned i=PosW;i<=PosD;i++)for(unsigned j=i+1;j<=PosD;j++)
    if(c.v[i]!=65535 && c.v[i]==c.v[j])return false;
  const auto *q=c.map[1];
  if(c.map[0][0]==6&&c.map[0][1]>40)return false;
  // Reserved observer slots 0..3. Mode 38 inverts a strictly increasing curve.
  if(q[0]==38&&(!q[1]||q[1]>=q[2]||q[2]>=q[3]||q[3]>=40))return false;
  if(q[0]==39&&(q[1]>q[2]||q[2]>q[3]||q[3]>40))return false;
  for(unsigned page=0;page<2;page++)for(unsigned u=0;u<sourceCount;u++){
    const unsigned action=c.map[page][u];
    if(page==0 && u==mainThree && timedYMs(action))continue;
    if(action>46&&!toggleTarget(action))return false;
  }
  return true;
}
struct Vec {float x,y;};
inline float norm(Vec a){return sqrtf(a.x*a.x+a.y*a.y);}
inline Vec scale(Vec v,float k){return {v.x*k,v.y*k};}
// Tenths of a percent. Apply once after shaping, including the optional mouse curve.
struct Anti {uint16_t left=0,right=0;};
inline Vec compensate(Vec v,unsigned amount){
  if(!amount)return v;
  float r=norm(v);
  if(!(r>0))return {};
  if(r>=1)return v;
  return scale(v,1.0f+amount*.001f*(1-r)/r);
}
inline Vec shape(Vec v,const uint16_t *p,uint16_t gain){
  v=scale(v,gain*0.01f);
  const float r=norm(v),inner=p[0]*0.01f,outer=p[1]*0.01f;
  if(r<=inner)return {};
  if(r>=outer)return scale(v,1.0f/r);
  if(!p[0] && p[1]==100 && p[2]==100)return v;
  float q=(r-inner)/(outer-inner);
  float mag=p[2]==100?q:powf(q,p[2]*0.01f);
  return scale(v,mag/r);
}
inline unsigned hid(float v) {
  if(v<=-1.0f)return 0;
  if(v>=1.0f)return 1023;
  return (unsigned)(512+lroundf(v*(v<0?512.0f:511.0f)));
}
struct Travel {
  uint8_t raw[4]={};
  bool online=false;
  uint32_t frames=0;
};
inline float depthAt(const Travel& t,unsigned i,const Config& c) {
  // 从 0 起线性转换，1 也保留。无行程报告时禁止用普通按键模拟满幅。
  if(!t.online || c.v[PosW+i]==65535)return 0;
  const unsigned peak=c.v[PeakW+i];
  return t.raw[i]>=peak?1.0f:float(t.raw[i])/peak;
}
inline Vec leftCurve(Vec raw,const Config& c) {
  return shape(raw,&c.v[LDead],c.v[LGain]);
}
inline Vec motion(int64_t dx,int64_t dy,uint32_t us,const Config& c) {
  if(!us)return {};
  const float ratio=25400000.0f/(float(c.v[Dpi])*c.v[FullSpeed10]*us);
  return shape({float(dx)*ratio,float(dy)*ratio},&c.v[RDead],c.v[RGain]);
}
struct Sample {int32_t dx,dy;uint32_t us;};
// Piecewise inverse: swap the input and output of each forward knot.
inline Vec inverseResponse(Vec v,const uint8_t *q){
  float r=norm(v);
  if(!(r>0.f)||r>=1.f)return v;
  float x=r*40.f;
  unsigned i=x<=q[1]?0:x<=q[2]?1:x<=q[3]?2:3;
  float lo=i?q[i]:0, hi=i==3?40:q[i+1];
  float output=(i+(x-lo)/(hi-lo))*.25f;
  return scale(v,output/r);
}
class Engine {
  // USB usage zero is reserved. Player slot zero selects displacement mode.
  Vec stick={},origin={};
  int pendingX=0,pendingY=0;
  uint32_t age=6000,returnUs=0;
  bool moving=false,spring=false;
  void filter(int32_t& x,int32_t& y,uint32_t us){
    age+=us;
    if(age>5000){pendingX=pendingY=0;moving=false;age=6000;}
    if(!x&&!y)return;
    if(!moving){
      if(!pendingX&&!pendingY)age=0;
      x+=pendingX;y+=pendingY;
      if(x>=-1&&x<=1&&y>=-1&&y<=1){pendingX=x;pendingY=y;x=y=0;return;}
      pendingX=pendingY=0;
    }
    moving=true;age=0;
  }
  // Low-speed time-weighted window. Blend to raw velocity for fast input.
  Sample history[8]={};
  unsigned count=0,quiet=0,gap=0;
  float waitingX=0,waitingY=0;
  Vec lastMotion={};
  Vec smooth={},derivative={},prev={};
  Vec curve(Vec v) const {return compensate(custom(v),anti.right);}
  Vec custom(Vec v) const {
    const auto *q=cfg.map[1];
    if(q[0]==38)return inverseResponse(v,q);
    if(q[0]!=39)return v;
    float r=norm(v);
    if(r<=0||r>=1)return v;
    unsigned i=unsigned(r*4);
    float lo=i?q[i]*.025f:0,hi=i==3?1:q[i+1]*.025f;
    return scale(v,(lo+(hi-lo)*(r*4-i))/r);
  }
  Vec adaptive(int32_t x,int32_t y,unsigned dt){
    const auto *m=cfg.map[0];
    const unsigned span=(m[1]>=1&&m[1]<=8?m[1]:4)*1000u;
    const unsigned stop=(m[2]>=1&&m[2]<=8?m[2]:3)*1000u;
    const unsigned gate=m[3]>=1&&m[3]<=4?m[3]-1:1;
    quiet+=dt;gap+=dt;
    if(gap>12000){waitingX=waitingY=0;gap=dt;moving=false;}
    if(x||y){
      if(!moving){
        if(!waitingX&&!waitingY)gap=dt;
        waitingX+=x;waitingY+=y;
        if(fabsf(waitingX)<=gate&&fabsf(waitingY)<=gate)return {};
        if(abs(x)<=int(gate)&&abs(y)<=int(gate)){x=int(waitingX);y=int(waitingY);dt=gap;}
        waitingX=waitingY=0;moving=true;
      }
      if(lastMotion.x*x+lastMotion.y*y<0)count=0;
      lastMotion={float(x),float(y)};quiet=gap=0;
    }else if(quiet>=stop){
      count=0;lastMotion={};quiet=stop;return {};
    }
    if(!count&&!x&&!y)return {};
    if(m[0]==6){
      // Signed setting is encoded as 0..40. A negative value boosts the
      // transient along the current vector; the low-pass pole stays stable.
      int rc=int(m[1])-20;
      if(!rc)return motion(x,y,dt,cfg);
      float ratio=25400000.f/(float(cfg.v[Dpi])*cfg.v[FullSpeed10]*dt);
      Vec v={x*ratio,y*ratio};
      float n=norm(v);if(n>1){v=scale(v,1/n);n=1;}
      if(!count){smooth={};count=1;}
      float a=dt/(dt+abs(rc)*500.f);
      if(rc<0){
        smooth.x+=a*(n-smooth.x);
        if(!n)return {};
        float gain=1.f+.75f*(n-smooth.x)/n;
        v=scale(v,gain<.5f?.5f:gain);
        if(norm(v)>1)v=scale(v,1/norm(v));
      }else{
        if(smooth.x*v.x+smooth.y*v.y<0)smooth={};
        smooth.x+=a*(v.x-smooth.x);smooth.y+=a*(v.y-smooth.y);
        v=smooth;
        if(quiet>1000&&stop>1000)v=scale(v,float(stop-quiet)/(stop-1000));
      }
      return shape(v,&cfg.v[RDead],cfg.v[RGain]);
    }
    if(m[0]==3||m[0]==4){
      float k=25400000.f/(float(cfg.v[Dpi])*cfg.v[FullSpeed10]*dt);
      Vec v={x*k,y*k};
      float n=norm(v);if(n>1)v=scale(v,1/n);
      if(!count){smooth=prev=v;derivative={};count=1;}
      float tau=span*0.5f;
      if(m[0]==4){
        float a=dt/(dt+5305.f);
        derivative.x+=a*((v.x-prev.x)*1e6f/dt-derivative.x);
        derivative.y+=a*((v.y-prev.y)*1e6f/dt-derivative.y);
        tau=159155.f/(159155.f/tau+2.f*norm(derivative));
      }
      prev=v;
      float alpha=dt/(dt+tau);
      smooth.x+=alpha*(v.x-smooth.x);smooth.y+=alpha*(v.y-smooth.y);
      v=smooth;
      if(quiet>1000&&stop>1000)v=scale(v,float(stop-quiet)/(stop-1000));
      return shape(v,&cfg.v[RDead],cfg.v[RGain]);
    }
    if(count<8)++count;
    for(unsigned i=count-1;i;i--)history[i]=history[i-1];
    history[0]={x,y,dt};
    float sx=0,sy=0;unsigned used=0;
    for(unsigned i=0;i<count&&used<span;i++){
      const auto &h=history[i];unsigned t=h.us<span-used?h.us:span-used;
      sx+=float(h.dx)*t/h.us;sy+=float(h.dy)*t/h.us;used+=t;
    }
    const float k=25400000.f/(float(cfg.v[Dpi])*cfg.v[FullSpeed10]);
    Vec v={sx*k/used,sy*k/used},instant={x*k/dt,y*k/dt};
    float mix=(norm(instant)-0.30f)/0.55f;
    if(mix>1)mix=1;
    if(mix<0)mix=0;
    mix=mix*mix*(3-2*mix);
    if(mix>=1)count=1;
    v={v.x+(instant.x-v.x)*mix,v.y+(instant.y-v.y)*mix};
    if(quiet>1000&&stop>1000)v=scale(v,float(stop-quiet)/(stop-1000));
    return shape(v,&cfg.v[RDead],cfg.v[RGain]);
  }
  Sample samples[6]={};
  KeyRamp travelRamps[4]={};
  float fractional[4]={};
  unsigned cursor=0;
  Config cfg=defaults;
 public:
  Anti anti{};
  uint8_t rampMode=defaultRamp;
  // Use physical keys before directional remapping. Clearing a key also works
  // between two output frames, including a release immediately followed by a press.
  const float *depths(const Travel& t,bool disabled,bool frame,uint32_t us){
    for(unsigned i=0;i<4;i++){
      if(disabled||!t.online||!t.raw[i]||cfg.v[PosW+i]==65535||us>40000){
        travelRamps[i].clear();fractional[i]=0;
      }else if(frame){
        fractional[i]=travelRamps[i].step(t.raw[i],cfg.v[PeakW+i],us,rampMode);
      }
    }
    return fractional;
  }
  Vec left={},right={};
  const Config& config() const {return cfg;}
  void clear(){
    smooth=prev=derivative={};count=quiet=gap=0;waitingX=waitingY=0;lastMotion={};
    left=right=stick=origin=Vec{};pendingX=pendingY=0;age=6000;moving=spring=false;returnUs=0;
    for(auto &r:travelRamps)r.clear();
    for(auto &f:fractional)f=0;
    cursor=0;
    for(auto &s:samples)s={0,0,frameUs};
  }
  bool configure(const Config& c){
    if(!valid(c))return false;
    cfg=c;clear();return true;
  }
  void step(Vec raw,int32_t dx,int32_t dy,uint32_t us,bool center=false){
    if(!us||us>40000){clear();return;}
    left=compensate(leftCurve(raw,cfg),anti.left);
    if(center){pendingX=pendingY=0;moving=false;dx=dy=0;origin=stick;spring=true;returnUs=0;}
    auto mode=cfg.map[0][0];
    if(mode==5){right=curve(motion(dx,dy,us,cfg));return;}
    if((mode>=2&&mode<=4)||mode==6){right=curve(adaptive(dx,dy,us));return;}
    filter(dx,dy,us);
    if(cfg.map[0][0]==1){
      if(dx||dy){
        spring=false;
        const float k=2.54f*cfg.v[RGain]*0.01f/cfg.v[Dpi];
        stick.x+=dx*k;stick.y+=dy*k;
        float r=norm(stick);if(r>1)stick=scale(stick,1/r);
      }else if(spring){
        returnUs+=us;
        float t=returnUs/120000.f;
        if(t>=1){stick={};spring=false;}
        else stick=scale(origin,(1-t)*(1-t)*(1+2*t));
      }
      right=curve(shape(stick,&cfg.v[RDead],100));return;
    }
    const unsigned n=cfg.v[Window];
    samples[cursor]={dx,dy,us};
    cursor=(cursor+1)%n;
    int64_t sx=0,sy=0; uint32_t span=0;
    for(unsigned i=0;i<n;i++){sx+=samples[i].dx;sy+=samples[i].dy;span+=samples[i].us;}
    right=curve(motion(sx,sy,span,cfg));
  }
};
} // namespace sticks
