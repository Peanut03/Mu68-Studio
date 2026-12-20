#pragma once
#include "StickEngine.h"

namespace sticks {
struct PadState {
  uint32_t buttons=0;
  int hat=-1;
  bool lt=false,rt=false,menuReset=false;
  Vec rawLeft={};
  void press(unsigned n){buttons|=uint32_t(1)<<(n-1);}
};
inline int travelIndex(unsigned u) {
  return u==26?0:u==4?1:u==22?2:u==7?3:-1;
}

// 0..127 为 USBHost_t36 键码，128..132 为鼠标五键，133/134 是滚轮正、负脉冲。
// 每个动作各占一位。按住和切换分开合并，按住来源不参与切换的边沿检测。
class Mapper {
  uint64_t previousToggles=0,latched=0;
  uint32_t yStarted=0;
  bool previousThree=false,yActive=false;
  bool crouchFromC=false,previousJump=false,previousShift=false,overlap=false;
  uint32_t jumpAt=0;
  // Track physical sources separately even when F/R or 1/2 share an output.
  uint32_t previousAdsBreak[5]={};
  static bool breaksAds(unsigned u,unsigned code){
    const unsigned toggle=toggleTarget(code);
    const unsigned a=toggle?toggle:code;
    return (a>=3&&a<=5)||a==7||a==8||a==10||(a>=35&&a<=39)
      ||(u==mainThree&&timedYMs(code))||(u>=35&&u<=38&&a==u-24);
  }
  int previousPage=-1;
  static constexpr uint64_t actionMask(unsigned a){return uint64_t(1)<<(a-1);}
 public:
  PadState read(const Config& cfg,bool watch,const bool *key,uint8_t mouse,
                uint8_t wheel,const Travel& t,bool reset=false,uint32_t now=0,
                const float *depths=nullptr){
    const uint8_t *page=cfg.map[watch?1:0];
    PadState out;
    uint64_t held=0,toggles=0;
    uint32_t adsBreak[5]={};
    float dir[4]={};
    for(unsigned u=4;u<sourceCount;u++){
      const unsigned a=page[u];
      if(!a)continue;
      const bool down=u<128?key[u]:u<133?bool(mouse&(1u<<(u-128))):bool(wheel&(1u<<(u-133)));
      if(a>=43 && a<=46) {
        // WASD 任意改向时仍取各自传感器的实际行程。其余键使用数字满幅。
        const int idx=watch?-1:travelIndex(u);
        const float amount=idx<0?(down?1.0f:0.0f):
          (depths?depths[idx]:depthAt(t,unsigned(idx),cfg));
        if(amount>dir[a-43])dir[a-43]=amount;
        continue;
      }
      if(!down)continue;
      if(!watch&&breaksAds(u,a))adsBreak[u/32]|=uint32_t(1)<<(u%32);
      if(a<=39)held|=actionMask(a);
      else if(a==42){held|=actionMask(8);out.menuReset=true;}
      else if(const unsigned target=toggleTarget(a))toggles|=actionMask(target);
    }
    // 复位、拔插或切页时，仍按住的切换键要等到全部释放后才能重新触发。
    const bool clear=reset||out.menuReset||(previousPage>=0 && previousPage!=int(watch));
    const uint64_t edges=toggles&~previousToggles;
    if(clear)latched=0;
    else latched^=edges;
    for(unsigned i=0;i<5;++i){
      if(adsBreak[i]&~previousAdsBreak[i])latched&=~actionMask(33);
      previousAdsBreak[i]=adsBreak[i];
    }
    // 玩家页只解除 C 开启的 B 锁定。左 Ctrl 持续接管，空格只在按下时解除。
    // 不碰 held，确保 Ctrl 按住时每次手动跳跃都保留 B。
    constexpr uint64_t b=actionMask(2);
    if(!(latched&b))crouchFromC=false;
    else if(edges&b)crouchFromC=!watch && page[6]==41 && key[6];
    const bool ctrl=!watch && page[103]==2 && key[103];
    const bool jump=!watch && page[44]==1 && key[44];
    const bool shift=!watch&&key[104]&&page[104]==9;
    const bool sprint=shift&&!previousShift;
    previousShift=shift;
    if(clear||ctrl||watch||!jump||sprint||(edges&b)||uint32_t(now-jumpAt)>=32)overlap=false;
    if(crouchFromC && (ctrl || sprint || (jump && !previousJump))){
      if(jump&&!previousJump&&!ctrl&&!sprint&&!(edges&b)){overlap=true;jumpAt=now;}
      latched&=~b;
      crouchFromC=false;
    }
    if(overlap)held|=b;
    previousJump=jump;
    previousToggles=toggles;
    previousPage=int(watch);
    // 3 只在新的按下沿开始或重新计时。无符号时间差允许 millis() 回绕。
    // 即使复位也要同步物理键状态，避免仍按住的 3 重新启动定时。
    const bool three=key[mainThree];
    const uint32_t duration=timedYMs(page[mainThree]);
    if(clear||watch||!duration)yActive=false;
    else if(three&&!previousThree){yStarted=now;yActive=true;}
    else if(yActive && uint32_t(now-yStarted)>=duration)yActive=false;
    previousThree=three;
    if(yActive)held|=actionMask(4);
    if(reset)return {};
    const uint64_t active=held|latched;
    out.buttons=uint32_t(active);
    out.lt=bool(active&actionMask(33));
    out.rt=bool(active&actionMask(34));
    // LB+RB 有自己的锁存，最后再合并到两个单键，互不抵消。
    if(active&actionMask(39)){out.press(5);out.press(6);}
    if(!out.menuReset)out.rawLeft={dir[1]-dir[3],dir[2]-dir[0]};
    const int x=int(bool(active&actionMask(36)))-int(bool(active&actionMask(38)));
    const int y=int(bool(active&actionMask(37)))-int(bool(active&actionMask(35)));
    static constexpr int hats[3][3]={{315,0,45},{270,-1,90},{225,180,135}};
    out.hat=hats[1+y][1+x];
    return out;
  }
};
} // namespace sticks
