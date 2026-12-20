#pragma once
#include <EEPROM.h>
#include <stdio.h>
#include <string.h>
#include "PadMapping.h"
#if defined(__IMXRT1062__) || defined(STUDIO_LINK_TEST)
#include "SecureLine.h"
#define STUDIO_ENCRYPTED 1
#elif defined(ARDUINO)
#error "This build requires the Teensy 4 secure transport"
#endif
#ifdef ARDUINO_TEENSY41
void studioUSBInfo(char *,size_t);
void studioPerf(char *,size_t);
bool studioInput(const char*,char*,size_t);
#endif

namespace sticks {
// 跳过 EEPROM 末尾旧版 STICKS1 和 STICKS2 使用的 36 + 44 字节。
// 记录包含两页完整映射，只有本次串口会话成功 !SET 后才能显式 !SAVE。
struct Record {uint32_t tag;Config cfg;uint32_t version;uint32_t check;};
static_assert(sizeof(Config)==308 && sizeof(Record)==320,"Unexpected STICKS3 layout");
constexpr uint32_t tag=0x334b5453u;
inline int address(){return int(EEPROM.length())-80-int(sizeof(Record));}
inline uint32_t hashRecord(const Record& rec){
  const auto *p=reinterpret_cast<const uint8_t*>(&rec);
  uint32_t h=2166136261u;
  for(unsigned i=0;i<sizeof(Record)-4;i++)h=(h^p[i])*16777619u;
  return h;
}
inline bool intact(const Record& rec){
  return rec.tag==tag && rec.version==3 && valid(rec.cfg) && rec.check==hashRecord(rec);
}
inline Config loadConfig(){
  Record rec={};
  if(address()>=0)EEPROM.get(address(),rec);
  return intact(rec)?rec.cfg:defaults;
}
inline bool saveConfig(const Config& cfg){
  if(address()<0 || !valid(cfg))return false;
  Record prev={};
  EEPROM.get(address(),prev);
  if(!intact(prev)){
    const auto *p=reinterpret_cast<const uint8_t*>(&prev);
    for(unsigned i=0;i<sizeof(prev);i++)if(p[i]!=0xff)return false;
  }
  Record rec={tag,cfg,3,0};
  rec.check=hashRecord(rec);
  if(memcmp(&prev,&rec,sizeof(rec))==0)return true;
  EEPROM.put(address(),rec);
  EEPROM.get(address(),prev);
  return intact(prev) && !memcmp(&prev,&rec,sizeof(rec));
}
// Keep the STICKS3 record and its address unchanged for older firmware.
// An erased extension uses low latency without writing anything on boot.
struct RampPref {uint32_t word,inv;};
constexpr uint32_t rampTag=0x524d5000u;
inline int rampAddress(){return address()-int(sizeof(RampPref));}
inline bool rampValid(const RampPref& p){
  return p.word>=rampTag && p.word<=rampTag+2 && p.inv==~p.word;
}
inline uint8_t loadRamp(){
  if(rampAddress()<0)return defaultRamp;
  RampPref pref={};EEPROM.get(rampAddress(),pref);
  return rampValid(pref)?uint8_t(pref.word-rampTag):defaultRamp;
}
inline bool saveSettings(const Config& cfg,uint8_t mode){
  if(mode>2||rampAddress()<0)return false;
  RampPref before={};EEPROM.get(rampAddress(),before);
  const bool changed=mode!=loadRamp();
  if(changed && !rampValid(before) && (before.word!=UINT32_MAX||before.inv!=UINT32_MAX))return false;
  if(!saveConfig(cfg))return false;
  if(!changed)return true;
  const uint32_t w=rampTag+mode;
  RampPref choice={w,~w};
  EEPROM.put(rampAddress(),choice);
  EEPROM.get(rampAddress(),before);
  return rampValid(before)&&before.word==w;
}
// Reserve the first 64 bytes below rampAddress for the independent input protocol.
struct AntiPref {uint32_t packed,inverse;};
inline int antiAddress(){return rampAddress()-64-int(sizeof(AntiPref));}
inline Anti loadAnti(){
  AntiPref rec={};
  if(antiAddress()>=0)EEPROM.get(antiAddress(),rec);
  unsigned l=(rec.packed>>9)&511,r=rec.packed&511;
  if((rec.packed>>18)!=0x2a41||rec.packed!=~rec.inverse||l>300||r>300)return {};
  return {uint16_t(l),uint16_t(r)};
}
inline bool saveAll(const Config& c,uint8_t mode,Anti a){
  if(a.left>300||a.right>300||antiAddress()<0)return false;
  Anti before=loadAnti();
  bool changed=before.left!=a.left||before.right!=a.right;
  AntiPref here={};EEPROM.get(antiAddress(),here);
  if(changed&&here.packed!=UINT32_MAX&&((here.packed>>18)!=0x2a41||here.packed!=~here.inverse))return false;
  if(!saveSettings(c,mode))return false;
  if(!changed)return true;
  uint32_t word=(0x2a41u<<18)|(uint32_t(a.left)<<9)|a.right;
  AntiPref pref={word,~word};
  EEPROM.put(antiAddress(),pref);EEPROM.get(antiAddress(),here);
  return here.packed==word&&here.inverse==~word;
}
inline bool space(const char *&p){
  if(*p!=' ')return false;
  do{p++;}while(*p==' ');
  return true;
}
inline bool number(const char *&p,uint32_t& value,uint32_t ceiling){
  if(*p<'0'||*p>'9')return false;
  value=0;
  do {
    unsigned digit=unsigned(*p++-'0');
    if(value>ceiling/10u || (value==ceiling/10u && digit>ceiling%10u))return false;
    value=value*10+digit;
  }while(*p>='0'&&*p<='9');
  return true;
}
inline bool signedCount(const char *&p,int32_t &result){
  bool neg=*p=='-';
  if(neg||*p=='+')p++;
  uint32_t v;
  if(!number(p,v,neg?2147483648u:2147483647u))return false;
  result=neg?int32_t(-int64_t(v)):int32_t(v);
  return true;
}
inline int hexDigit(char c){
  if(c>='0'&&c<='9')return c-'0';
  if(c>='A'&&c<='F')return c-'A'+10;
  if(c>='a'&&c<='f')return c-'a'+10;
  return -1;
}
inline bool parseConfig(const char *p,Config& cfg,Anti* anti=nullptr){
  for(unsigned i=0;i<ParamCount;i++){
    uint32_t v;
    if(!space(p)||!number(p,v,high.v[i]))return false;
    cfg.v[i]=uint16_t(v);
  }
  for(auto &page:cfg.map){
    if(!space(p))return false;
    for(auto &a:page){
      int hi=hexDigit(*p); if(hi<0)return false; p++;
      int lo=hexDigit(*p); if(lo<0)return false; p++;
      a=uint8_t(hi*16+lo);
    }
  }
  while(*p==' ')p++;
  Anti next{};
  if(*p=='A'&&anti){
    ++p;uint32_t l,r;
    if(!number(p,l,300)||*p!=',')return false;
    ++p;if(!number(p,r,300))return false;
    next={uint16_t(l),uint16_t(r)};
  }
  if(*p||!valid(cfg))return false;
  if(anti)*anti=next;
  return true;
}

void mouseReply(char *out,size_t capacity);
void keysReply(char *out,size_t capacity);
void travelReply(char *out,size_t capacity);

class Commands {
  // 最大 19 个十进制数与 540 个十六进制字符。每次 loop 最多收、发 96 字节，
  // 发送缓存满时只等下一次轮询，不调用阻塞式串口读行或 flush。
  char input[768]={},output[768]={};
  unsigned used=0,length=0,sent=0;
  bool overflow=false,armed=false;
#if defined(STUDIO_ENCRYPTED)
  SecureLine link;
  void relock(){
    link.clear();armed=false;used=0;overflow=false;
  }
#else
  // Historical parser exercised only by native logic tests, never on the board.
  void transmit(){
    if(sent>=length)return;
    int freeBytes=Serial.availableForWrite();
    if(freeBytes<=0)return;
    unsigned n=length-sent;
    if(n>96)n=96;
    if(n>unsigned(freeBytes))n=unsigned(freeBytes);
    sent+=Serial.write(reinterpret_cast<const uint8_t*>(output+sent),n);
  }
#endif
  void reply(const char *line){
    snprintf(output,sizeof(output),"STICKS3 %s\n",line);
  }
  void configReply(const Config& cfg,Anti anti){
    const char digits[]="0123456789ABCDEF";
    unsigned n=snprintf(output,sizeof(output),"STICKS3 CFG");
    for(auto v:cfg.v)n+=snprintf(output+n,sizeof(output)-n," %u",unsigned(v));
    for(const auto &page:cfg.map){
      output[n++]=' ';
      for(auto a:page){output[n++]=digits[a>>4];output[n++]=digits[a&15];}
    }
    if(anti.left||anti.right)n+=snprintf(output+n,sizeof(output)-n," A%u,%u",unsigned(anti.left),unsigned(anti.right));
    output[n++]='\n';output[n]=0;
  }
  // 两个诊断命令只计算虚拟的输入快照。独立 Mapper 不改变活动锁存或 USB 报告。
  bool bench(const char *p,const Config& cfg,Anti anti){
    uint32_t a[8]={};
    for(unsigned j=0;j<8;j++)if(!space(p)||!number(p,a[j],255))return false;
    if(*p || a[0]>1 || a[1]>=128 || a[2]>=128 || a[3]>31)return false;
    bool keys[128]={};
    if(a[1])keys[a[1]]=true;
    if(a[2])keys[a[2]]=true;
    Travel t;t.online=true;
    for(unsigned i=0;i<4;i++)t.raw[i]=uint8_t(a[4+i]);
    Mapper isolated;
    PadState s=isolated.read(cfg,a[0]!=0,keys,uint8_t(a[3]),0,t);
    Vec l=compensate(leftCurve(s.rawLeft,cfg),anti.left);
    snprintf(output,sizeof(output),"STICKS3 TEST %lu %d %u %u %u %u\n",
             (unsigned long)s.buttons,s.hat,unsigned(s.lt),unsigned(s.rt),hid(l.x),hid(l.y));
    return true;
  }
  bool move(const char *p,const Config& cfg,Anti anti){
    int32_t x,y; uint32_t us;
    if(!space(p)||!signedCount(p,x)||!space(p)||!signedCount(p,y)||
       !space(p)||!number(p,us,UINT32_MAX)||!us||*p)return false;
    Vec r=motion(x,y,us,cfg);
    if(cfg.map[1][0]==38)r=inverseResponse(r,cfg.map[1]);
    r=compensate(r,anti.right);
    snprintf(output,sizeof(output),"STICKS3 MOVE %u %u\n",hid(r.x),hid(r.y));
    return true;
  }
  // Isolated 1 ms trace. Results use normalized positive XInput units. Nothing
  // is injected into the live keyboard, USB report or active interpolation.
  void rampTest(uint8_t mode){
    static const uint8_t raw[]={0,1,1,1,1,1,1,1,1,2,3,6,12,20,20,20,20,20,
                                19,19,19,19,19,19,19,19,15,8,4,2,1,0};
    KeyRamp test;
    unsigned n=snprintf(output,sizeof(output),"STICKS3 RAMPTEST");
    for(auto value:raw){
      const float pos=test.step(value,40,1000,mode);
      n+=snprintf(output+n,sizeof(output)-n," %u",unsigned(pos*32767.f+0.5f));
    }
    output[n++]='\n';output[n]=0;
  }
  void execute(Engine& e,bool watch,bool& reset,const Travel &t,const PadState& s,unsigned hostMask){
    input[used]=0;
    if(overflow){armed=false;reply("ERR FORMAT");return;}
    if(!strcmp(input,"!GET")){configReply(e.config(),e.anti);return;}
    if(!strcmp(input,"!RCTEST")){
      // Isolated sequence only, no input injection or changes to the active engine.
      Engine probe;probe.configure(e.config());probe.anti=e.anti;
      const int samples[]={0,2,2,2,2,4,4,2,-2,-2,0,0,0,0,0,0,0,0};
      unsigned n=snprintf(output,sizeof(output),"STICKS3 RCTEST");
      for(int dx:samples){
        probe.step({},dx,0,1000);
        n+=snprintf(output+n,sizeof(output)-n," %u",hid(probe.right.x));
      }
      output[n++]='\n';output[n]=0;return;
    }
    if(!strcmp(input,"!SIGNEDRC")){reply("SIGNEDRC 1");return;}
    if(!strcmp(input,"!INVERSE")){reply("INVERSE 1");return;}
    if(!strcmp(input,"!ANTI")){reply("ANTI 1");return;}
    if(!strcmp(input,"!CAPS")){reply("CAPS 1");return;}
    if(!strcmp(input,"!MODES")){reply("MODES 1");return;}
    if(!strcmp(input,"!TIMED")){reply("TIMED 1");return;}
    if(!strcmp(input,"!DURATION")){reply("DURATION 1");return;}
    if(!strcmp(input,"!FILTERS")){reply("FILTERS 1");return;}
#ifdef ARDUINO_TEENSY41
    if(studioInput(input,output,sizeof(output)))return;
    if(!strcmp(input,"!PERF")){studioPerf(output,sizeof(output));return;}
#endif
    if(!strcmp(input,"!ADAPT")){reply("ADAPT 1");return;}
    if(!strcmp(input,"!ADSCANCEL")){reply("ADSCANCEL 1");return;}
    // Synthetic ADS sequences run in local mapper instances only.
    if(!strcmp(input,"!ADSTEST")){
      unsigned passed=0;
      const uint8_t codes[]={3,4,5,7,8,10,35,36,37,38,39,108,6,1,2,9,34,0,11,12,13,14};
      for(unsigned i=0;i<sizeof(codes);i++){
        Config test=defaults;Mapper m;bool keys[128]={};
        unsigned u=i>=18?35+i-18:i==11?mainThree:21;
        test.map[0][u]=codes[i];
        bool on=m.read(test,false,keys,2,0,{}).lt;
        m.read(test,false,keys,0,0,{});
        keys[u]=true;bool during=m.read(test,false,keys,0,0,{}).lt;
        keys[u]=false;bool after=m.read(test,false,keys,0,0,{}).lt;
        if(on&&during==(i>=12&&i<18)&&after==during)++passed;
      }
      snprintf(output,sizeof(output),"STICKS3 ADSTEST %u\n",passed);return;
    }
    if(!strcmp(input,"!STICKMODE")){reply("STICKMODE 1");return;}
    if(!strcmp(input,"!CROUCH")){reply("CROUCH 1");return;}
    if(!strcmp(input,"!RAMP")){
      snprintf(output,sizeof(output),"STICKS3 RAMP %u\n",unsigned(e.rampMode));return;
    }
    if(!strcmp(input,"!RAMPTEST")){rampTest(e.rampMode);return;}
    if(!strcmp(input,"!MOUSE")){mouseReply(output,sizeof(output));return;}
    if(!strcmp(input,"!KEYS")){keysReply(output,sizeof(output));return;}
    if(!strcmp(input,"!TRAVEL")){travelReply(output,sizeof(output));return;}
#ifdef ARDUINO_TEENSY41
    if(!strcmp(input,"!USB")){studioUSBInfo(output,sizeof(output));return;}
#endif
    if(!strcmp(input,"!AXES")){
      snprintf(output,sizeof(output),
        "STICKS3 AXES %u %u %u %u %u %lu %u %u %u %u %lu %d %u %u %u %u\n",
        hid(e.left.x),hid(e.left.y),hid(e.right.x),hid(e.right.y),unsigned(t.online),
        (unsigned long)t.frames,unsigned(t.raw[0]),unsigned(t.raw[1]),unsigned(t.raw[2]),
        unsigned(t.raw[3]),(unsigned long)s.buttons,s.hat,unsigned(s.lt),unsigned(s.rt),
        hostMask,unsigned(watch));
      return;
    }
    if(!strncmp(input,"!TEST ",6) && bench(input+5,e.config(),e.anti))return;
    if(!strncmp(input,"!MOVE ",6) && move(input+5,e.config(),e.anti))return;
    if(!strcmp(input,"!SAVE")){
      if(!armed){reply("ERR SET_FIRST");return;}
      armed=false;reset=true;
      reply(saveAll(e.config(),e.rampMode,e.anti)?"SAVED":"ERR STORAGE");
      return;
    }
    Config next={};
    armed=false;
    const char *params=nullptr;
    uint32_t mode=e.rampMode;
    if(!strncmp(input,"!SET ",5))params=input+4;
    else if(!strncmp(input,"!SETX ",6)){
      params=input+6;
      if(!number(params,mode,2)){reply("ERR INPUT");return;}
    }
    Anti a{};
    if(params && parseConfig(params,next,&a) && e.configure(next)){
      e.anti=a;
      e.rampMode=uint8_t(mode);
      reset=true;armed=true;configReply(e.config(),e.anti);
    }else reply("ERR INPUT");
  }
 public:
  void poll(Engine& e,bool open,bool& watch,bool& reset,const Travel& t,
            const PadState& s,unsigned hostMask){
#if defined(STUDIO_ENCRYPTED)
    if(!open){relock();return;}
    if(link.expired())relock();
    if(link.pending()){link.transmit();return;}
    int n=link.receive(input);
    if(n<0){armed=false;link.transmit();return;}
    if(n==0)return;
    used=unsigned(n);output[0]=0;
    for(int j=0;j<n;j++)if(input[j]<32||input[j]>126)overflow=true;
    if(!overflow&&n==1&&(input[0]=='O'||input[0]=='P'||input[0]=='R')){
      if(input[0]!='R')watch=input[0]=='O';
      reset=true;armed=false;
      reply(watch?"READY OBSERVER":"READY PLAYER");
    }else if(!overflow&&input[0]=='!')execute(e,watch,reset,t,s,hostMask);
    else{armed=false;reply("ERR FORMAT");}
    link.respond(output,strlen(output));
    crypto_wipe(input,sizeof(input));crypto_wipe(output,sizeof(output));used=0;overflow=false;
    link.transmit();
#else
    if(!open){sent=length=used=0;overflow=armed=false;return;}
    if(sent<length){transmit();return;}
    for(unsigned i=0;i<96 && Serial.available();i++){
      int c=Serial.read();
      if(c<0)break;
      if(!used) {
        if(c=='!'){input[used++]='!';overflow=false;continue;}
        if(c=='O'||c=='o'||c=='P'||c=='p'||c=='R'||c=='r'){
          if(c=='O'||c=='o')watch=true;
          if(c=='P'||c=='p')watch=false;
          reset=true;
          reply(watch?"READY OBSERVER":"READY PLAYER");
          sent=0;length=strlen(output);transmit();break;
        }
        continue;
      }
      if(c=='\n'||c=='\r'){
        execute(e,watch,reset,t,s,hostMask);
        used=0;overflow=false;
        sent=0;length=strlen(output);transmit();break;
      }
      if(used+1>=sizeof(input)||c<32||c>126)overflow=true;
      else input[used++]=char(c);
    }
#endif
  }
};
} // namespace sticks
