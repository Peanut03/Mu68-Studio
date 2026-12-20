#pragma once
// Passive, vendor-defined interrupt IN only. No scripts, output or control transfers.
#include "Mu68Travel.h"
struct InputRule {
  enum {VID,PID,IFACE,PAGE,USAGE,LEN,REPORT,WIDTH,BIG,MINIMUM,MAXIMUM,W,A,S,D,TIMEOUT,KEY,VALUE,UP,DOWN,N};
  uint16_t v[N]={};
  bool valid() const {
    if(v[UP]>500||v[DOWN]>500)return false;
    if(!v[VID]){for(int i=1;i<UP;i++)if(v[i])return false;return true;}
    if(v[VID]==65535||v[IFACE]>255||v[PAGE]<0xff00||!v[USAGE]||!v[LEN]||v[LEN]>64||
       v[REPORT]>256||!v[WIDTH]||v[WIDTH]>2||v[BIG]>1||v[MAXIMUM]<=v[MINIMUM]||
       (v[WIDTH]==1&&v[MAXIMUM]>255)||v[TIMEOUT]<10||v[TIMEOUT]>1000||v[KEY]>64)return false;
    const int first=v[REPORT]==256?0:1;
    if(v[KEY]==64){if(v[VALUE])return false;}
    else if(v[KEY]<first||v[KEY]>=v[LEN]||v[VALUE]<first||v[VALUE]+v[WIDTH]>v[LEN]||
            (v[KEY]>=v[VALUE]&&v[KEY]<v[VALUE]+v[WIDTH]))return false;
    for(int i=W;i<=D;i++){
      if(v[KEY]==64?(v[i]<first||v[i]+v[WIDTH]>v[LEN]):v[i]>255)return false;
      for(int j=W;j<i;j++)if(abs(int(v[j])-int(v[i]))<(v[KEY]==64?v[WIDTH]:1))return false;
    }
    return true;
  }
};
struct InputRecord {uint32_t magic;InputRule rule;uint32_t hash;};
inline uint32_t ruleHash(const InputRule& r){
  uint32_t h=2166136261u;for(auto x:r.v)h=(h^x)*16777619u;return h;
}
inline bool ruleOK(const InputRecord& b){return b.magic==0x34444948&&b.rule.valid()&&b.hash==ruleHash(b.rule);}
static_assert(sizeof(InputRecord)<=64,"Input protocol overlaps anti-deadzone storage");
inline int ruleAddress(){return sticks::rampAddress()-int(sizeof(InputRecord));}
inline InputRule loadRule(){
  InputRecord b={};if(ruleAddress()>=0)EEPROM.get(ruleAddress(),b);
  return ruleOK(b)?b.rule:InputRule{};
}
inline bool storeRule(const InputRule& r){
  if(ruleAddress()<0||!r.valid())return false;
  InputRecord b={};EEPROM.get(ruleAddress(),b);
  if(!ruleOK(b))for(unsigned i=0;i<sizeof(b);i++)if(reinterpret_cast<uint8_t*>(&b)[i]!=255)return false;
  InputRecord out={0x34444948,r,ruleHash(r)};
  if(memcmp(&b,&out,sizeof(b)))EEPROM.put(ruleAddress(),out);
  EEPROM.get(ruleAddress(),b);return ruleOK(b)&&!memcmp(&b,&out,sizeof(b));
}
class PassiveTravel : public USBHIDInput {
  using R=InputRule;
  USBHIDParser *driver=nullptr;
  volatile uint32_t seen[4]={},frames=0;
  volatile uint8_t amount[4]={};
  volatile bool enabled=false;
  void clear(){frames=0;for(int i=0;i<4;i++){amount[i]=0;seen[i]=0;}}
 public:
  R rule={};
  explicit PassiveTravel(USBHost&){USBHIDParser::driver_ready_for_hid_collection(this);}
  void install(const R& v){
    noInterrupts();
    if(memcmp(&v,&rule,sizeof(rule))){enabled=false;clear();rule=v;}
    interrupts();
  }
  hidclaim_t claim_collection(USBHIDParser* p,Device_t* dev,uint32_t usage) override {
    const auto *v=rule.v;
    if(!v[R::VID]||!p||!dev||driver||dev->idVendor!=v[R::VID]||dev->idProduct!=v[R::PID]||
       p->interfaceNumber()!=v[R::IFACE]||usage!=(uint32_t(v[R::PAGE])<<16|v[R::USAGE])||
       p->inSize()<v[R::LEN]||p->inSize()>64)return CLAIM_NO;
    mydevice=dev;driver=p;clear();enabled=true;return CLAIM_INTERFACE;
  }
  void disconnect_collection(Device_t* d) override {
    if(d==mydevice){enabled=false;driver=nullptr;mydevice=nullptr;clear();}
  }
  bool hid_process_in_data(const Transfer_t* t) override {
    if(!enabled||!t||!t->buffer||t->length>64)return true;
    unsigned missing=(t->qtd.token>>16)&32767;
    const auto *v=rule.v;const auto *p=(const uint8_t*)t->buffer;
    if(missing>t->length||t->length-missing!=v[R::LEN]||(v[R::REPORT]<256&&p[0]!=v[R::REPORT]))return true;
    for(int i=0;i<4;i++){
      if(v[R::KEY]<64&&p[v[R::KEY]]!=v[R::W+i])continue;
      unsigned off=v[R::KEY]==64?v[R::W+i]:v[R::VALUE];
      unsigned n=p[off];
      if(v[R::WIDTH]==2)n=v[R::BIG]?n*256+p[off+1]:n+256*p[off+1];
      if(n>v[R::MAXIMUM]||n<v[R::MINIMUM])continue;
      unsigned range=v[R::MAXIMUM]-v[R::MINIMUM];
      amount[i]=uint8_t(((n-v[R::MINIMUM])*40+range/2)/range);
      seen[i]=millis();frames++;
    }
    return true;
  }
  bool poll(uint32_t now,Device_t *one,Device_t *two,sticks::Travel& out,float *levels){
    noInterrupts();
    bool matched=enabled&&mydevice&&(mydevice==one||mydevice==two);
    bool fresh=false;
    if(matched)for(int i=0;i<4;i++){
      bool ok=frames&&int32_t(now-seen[i])<=rule.v[R::TIMEOUT]&&seen[i]!=0;
      fresh|=ok;levels[i]=ok?amount[i]*.025f:0;
    }
    if(fresh){
      out.online=true;out.frames=frames;
      for(int i=0;i<4;i++)out.raw[i]=uint8_t(levels[i]*40+.5f);
    }
    interrupts();return fresh;
  }
  bool owns(Device_t *d)const{return d&&d==mydevice;}
  bool attached()const{return enabled;}
};
