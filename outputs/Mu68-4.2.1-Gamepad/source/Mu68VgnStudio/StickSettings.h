#pragma once
#include <EEPROM.h>
#include <stdio.h>
#include <string.h>
#include "PadMapping.h"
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

} // namespace sticks
