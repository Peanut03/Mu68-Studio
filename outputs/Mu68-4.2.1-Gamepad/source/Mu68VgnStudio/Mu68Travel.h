#pragma once
#include "StickEngine.h"
#include "MuRelease.h"
#include <USBHost_t36.h>

inline bool isVgnReceiver(const Device_t *dev){
  return dev && dev->idVendor==0x3554 && dev->idProduct==0xF503;
}

// VGN 接收器的 MI_00 也是键盘。勿让键盘驱动向接收器发送 SET_IDLE。
void keyEvent(unsigned port,uint8_t code,bool down);
class StudioKeyboard : public KeyboardController {
  const unsigned port;
  bool muKeys=false;
protected:
  hidclaim_t claim_collection(USBHIDParser *p,Device_t *dev,uint32_t usage) override {
    if(!dev||isVgnReceiver(dev)||usage!=0x10006)return CLAIM_NO;
    const auto claim=KeyboardController::claim_collection(p,dev,usage);
    if(claim!=CLAIM_NO && dev && dev->idVendor==0x0416 && dev->idProduct==0x7372 &&
       p && p->interfaceNumber()==1 && usage==0x10006)muKeys=true;
    return claim;
  }
  void hid_input_data(uint32_t usage,int32_t value) override {
    KeyboardController::hid_input_data(usage,value);
    // Resync from actual modifier bits even if the base driver missed an edge.
    // Missing usages in a different report are not releases.
    if(muKeys && usage>=0x700E0 && usage<=0x700E7){
      keyEvent(port,uint8_t(103+(usage&7)),value!=0);
    }
  }
  void disconnect_collection(Device_t *dev) override {
    KeyboardController::disconnect_collection(dev);
    if(!mydevice)muKeys=false;
  }
public:
  StudioKeyboard(USBHost &host,unsigned index):KeyboardController(host),port(index){}
  Device_t *physical()const{return mydevice;}
};

// USBHost_t36 的解析器会在换设备后复用接收缓冲。旧接口可能只有 8 字节，
// 每个解析器独立预留双缓冲，避免换到 64 字节行程接口时覆盖相邻数据。
class StudioHidParser : public USBHIDParser {
  alignas(32) uint8_t rx[2][64],tx[2][64];
protected:
  bool claim(Device_t *dev,int type,const uint8_t *desc,uint32_t len) override {
    // 3554:F503 仅 MI_02 是实测鼠标，跳过键盘和厂商接口。
    if(isVgnReceiver(dev) && (type!=1 || !desc || len<9 || desc[2]!=2))return false;
    if(!USBHIDParser::claim(dev,type,desc,len))return false;
    if(inSize()<=64)setRXBuffers(rx[0],rx[1],64);
    else setRXBuffers(nullptr,nullptr,0);
    if(outSize()==64)setTXBuffers(tx[0],tx[1],64);
    return true;
  }
public:
  explicit StudioHidParser(USBHost &host):USBHIDParser(host){}
  unsigned busyTX(){return activeSendMask();}
};

// STICKS3 原有位置字段保留 Mu68 行列编码。IROK 使用 0x8000 | 单字节键号。
// 未分配的 0xffff 不参与判断，混合两种传感器编号时禁用行程。
enum class KeyboardProfile { Mu68, Irok, Mixed };
inline KeyboardProfile keyboardProfile(const sticks::Config &cfg){
  bool mu=false,irok=false;
  for(unsigned i=sticks::PosW;i<=sticks::PosD;i++){
    const uint16_t id=cfg.v[i];
    if(id==0xffff)continue;
    if(id>0x8000 && id<=0x80ff)irok=true;
    else mu=true;
  }
  if(!irok)return KeyboardProfile::Mu68;
  return mu?KeyboardProfile::Mixed:KeyboardProfile::Irok;
}

// 仅接收已确认的 Mu68 厂商行程接口。消息格式参考 KeyAxis PROTOCOL.md。
// 和本机实测一致，报告编号包含在索引 0，行、列和原始深度在 7、8、9。
class Mu68Travel : public USBHIDInput {
  USBHIDParser *volatile driver=nullptr;
  volatile uint16_t codes[4]={65535,65535,65535,65535};
  volatile uint8_t depth[4]={};
  MuRelease release[4];
  unsigned recovered[4]={};
  volatile uint32_t frames=0;
  volatile bool started=false, acknowledged=false;
  volatile uint32_t lastTry=0;
  volatile unsigned attempts=0;
  volatile unsigned queued=0,completed=0,incoming=0,claims=0;
  volatile unsigned retryMs=200;
  alignas(32) uint8_t startReport[64]={1,0x21,0,0,0,0x18,2,
       0x3e,0x26,0x3e,0x1e,0x1e,0x1e,0x3e,0x1e,0x1e,0x3e,0x1e,0x3e,0x2e,0x10,0x2e,0x30,0x3e};
  void erase(bool keepDown=false){
    for(unsigned i=0;i<4;i++){depth[i]=0;release[i].reset(keepDown);}
  }
protected:
  hidclaim_t claim_collection(USBHIDParser *p,Device_t *dev,uint32_t usage) override {
    if(!p||!dev||driver||dev->idVendor!=0x0416||dev->idProduct!=0x7372||
       usage!=0xff1b0091u||p->interfaceNumber()!=2||p->inSize()!=64||
       (p->outSize()&&p->outSize()!=64))return CLAIM_NO;
    mydevice=dev;
    const uint8_t *name=product();
    if(!name||strcmp((const char *)name,"Mu68")!=0){mydevice=nullptr;return CLAIM_NO;}
    erase();frames=0;lastTry=millis();attempts=0;started=false;acknowledged=false;
    ++claims;queued=completed=incoming=0;retryMs=200;
    for(auto &n:recovered)n=0;
    driver=p;
    return CLAIM_INTERFACE;
  }
  void disconnect_collection(Device_t *dev) override {
    if(dev!=mydevice)return;
    driver=nullptr;mydevice=nullptr;started=false;acknowledged=false;frames=0;
    attempts=queued=completed=incoming=0;
    erase();
  }
  bool hid_process_out_data(const Transfer_t *tr) override {
    if(driver && tr && tr->length==64)++completed;
    return true;
  }
  bool hid_process_control(const Transfer_t *tr) override {
    if(driver && started && tr && tr->length==64 && tr->setup.word1==0x02010921u){
      ++completed;return true;
    }
    return false;
  }
  bool hid_process_in_data(const Transfer_t *tr) override {
    if(!driver||!started||!tr||!tr->buffer||tr->length!=64)return true;
    const uint32_t missing=(tr->qtd.token>>16)&0x7fff;
    if(missing>58)return true;
    ++incoming;
    const uint8_t *p=(const uint8_t *)tr->buffer;
    if(p[0]!=1||p[1]!=0x21)return true;
    if(p[5]==1)acknowledged=true;
    if(p[5]!=3 || missing>54)return true;
    acknowledged=true;
    const uint16_t code=uint16_t(p[7])*256+p[8];
    if(code==65535)return true;
    for(unsigned i=0;i<4;i++)if(codes[i]==code){
      release[i].sample(depth[i],p[9],millis());
      depth[i]=p[9];frames++;break;
    }
    return true;
  }
public:
  explicit Mu68Travel(USBHost &){USBHIDParser::driver_ready_for_hid_collection(this);}
  void status(char *out,size_t cap){
    noInterrupts();
    USBHIDParser *p=driver;
    const unsigned a=claims,b=p!=nullptr,c=p?p->outSize():0,d=attempts,
      e=queued,f=completed,g=incoming,h=acknowledged,j=frames,
      k=p?static_cast<StudioHidParser*>(p)->busyTX():0;
    interrupts();
    snprintf(out,cap,"STICKS3 TRAVEL %u %u %u %u %u %u %u %u %u %u\n",
             a,b,c,d,e,f,g,h,j,k);
  }
  // Digital edges from the same keyboard as the live analog interface only.
  void digital(Device_t *device,unsigned i,bool down){
    if(device && device==mydevice && i<4)release[i].digital(down,depth[i],millis());
  }
  void diagnostics(unsigned &waiting,unsigned totals[4]){
    waiting=0;
    noInterrupts();
    for(unsigned i=0;i<4;i++){
      if(release[i].pending())waiting|=1u<<i;
      totals[i]=recovered[i];
    }
    interrupts();
  }
  // Unrelated mouse hot-plug and page changes clear output but never invent
  // a digital release. A real Mu68 disconnect still forgets all four keys.
  void clear(){noInterrupts();erase(true);interrupts();}
  void poll(uint32_t now,const sticks::Config& cfg,sticks::Travel &t){
    noInterrupts();
    for(unsigned i=0;i<4;i++){
      const uint16_t id=cfg.v[sticks::PosW+i];
      if(codes[i]!=id){codes[i]=id;depth[i]=0;release[i].reset();}
      if(release[i].recover(now)){depth[i]=0;++recovered[i];}
    }
    USBHIDParser *p=driver;
    // Retry only until the keyboard acknowledges. Back off instead of giving
    // up after three sends. Timestamp can be newer than now if USB preempted loop.
    if(p&&!acknowledged && int32_t(now-lastTry)>=int32_t(retryMs)){
      lastTry=now;attempts++;
      bool sent=p->outSize()==64?p->sendPacket(startReport,64):
         p->sendControlPacket(0x21,9,0x0201,p->interfaceNumber(),64,startReport);
      if(sent){started=true;++queued;}
      retryMs=attempts>=6?4000u:(queued>=3?2000u:(sent?850u:250u));
    }
    t.online=p!=nullptr&&acknowledged;
    t.frames=frames;
    // 只在行程变化时才有新报告。持续按住不应逐渐漂回中心。
    for(unsigned i=0;i<4;i++)t.raw[i]=t.online?depth[i]:0;
    interrupts();
  }
};

// MG75V2 C12 一帧只报行程最大的键。每帧重建四个方向，避免旧键残留。
// 组合键其余方向使用当前最大行程近似，不能独立测得第二个键的行程。
inline void irokDirections(const sticks::Config &cfg,const bool *keys,
                           uint8_t id,uint8_t amount,sticks::Travel &t){
  const unsigned usages[4]={26,4,22,7};
  for(unsigned i=0;i<4;i++){
    const uint16_t code=cfg.v[sticks::PosW+i];
    const unsigned peak=cfg.v[sticks::PeakW+i];
    t.raw[i]=0;
    if(!id||!amount||code<=0x8000||code>0x80ff)continue;
    if(code==(0x8000u|id))t.raw[i]=amount;
    else if(keys[usages[i]])t.raw[i]=amount>peak?peak:amount;
  }
}

// MG75V2 C12 的 FF01:0001 接口无报告 ID。只切换临时行程报告模式。
class IrokTravel : public USBHIDInput {
  USBHIDParser *volatile driver=nullptr;
  volatile uint8_t keyId=0,depth=0;
  volatile uint32_t seen=0,frames=0;
  volatile uint32_t lastTry=0;
  volatile unsigned attempts=0;
  volatile bool started=false,acknowledged=false;
  alignas(32) uint8_t startReport[64]={0x43,1};
  alignas(32) uint8_t stopReport[64]={0x43,0};
  void erase(){keyId=0;depth=0;}
protected:
  hidclaim_t claim_collection(USBHIDParser *p,Device_t *dev,uint32_t usage) override {
    if(!p||!dev||driver||dev->idVendor!=0x2f81||dev->idProduct!=0x3007||
       usage!=0xff010001u||p->interfaceNumber()!=2||p->inSize()!=64||
       p->outSize()!=64)return CLAIM_NO;
    mydevice=dev;
    const uint8_t *name=product();
    if(!name||strcmp((const char*)name,"IROK MG75V2 C12")!=0){mydevice=nullptr;return CLAIM_NO;}
    erase();frames=0;lastTry=millis();attempts=0;started=false;acknowledged=false;
    driver=p;
    return CLAIM_INTERFACE;
  }
  void disconnect_collection(Device_t *dev) override {
    if(dev!=mydevice)return;
    driver=nullptr;mydevice=nullptr;started=false;acknowledged=false;frames=0;
    erase();
  }
  bool hid_process_in_data(const Transfer_t *tr) override {
    if(!started||!tr||!tr->buffer||tr->length!=64||((tr->qtd.token>>16)&0x7fff))return true;
    const uint8_t *p=(const uint8_t *)tr->buffer;
    if(p[0]==0xa5){acknowledged=true;return true;}
    if(p[0]!=0xa0)return true;
    acknowledged=true;frames++;seen=millis();
    const unsigned raw=unsigned(p[4])*256+p[5];
    if(!p[1]||!raw){erase();return true;}
    keyId=p[1];
    // This C12 reports about 3.4 mm at the hard stop. 85 units per step.
    depth=raw>=3400?40:(raw+42)/85;
    return true;
  }
public:
  explicit IrokTravel(USBHost &){USBHIDParser::driver_ready_for_hid_collection(this);}
  void clear(){noInterrupts();erase();interrupts();}
  void poll(bool enabled,const sticks::Config& cfg,const bool *keys,sticks::Travel &t){
    if(!enabled&&!started&&!attempts)return;
    noInterrupts();
    USBHIDParser *p=driver;
    const uint32_t now=millis();
    if(!enabled){
      if(started&&p&&p->sendPacket(stopReport,64))started=false;
      acknowledged=false;attempts=0;frames=0;erase();
      interrupts();
      return;
    }
    if(uint32_t(now-seen)>=20)erase();
    if(p&&!acknowledged&&attempts<3&&uint32_t(now-lastTry)>=(attempts?850u:200u)){
      lastTry=now;attempts++;
      if(p->sendPacket(startReport,64))started=true;
    }
    t.online=p!=nullptr&&acknowledged;t.frames=frames;
    const uint8_t id=keyId,amount=depth;
    interrupts();
    irokDirections(cfg,keys,id,t.online?amount:0,t);
  }
};
