#pragma once
#include "monocypher.h"
// Module-private, unpaired template. The Studio packer replaces the entire
// slot in personal images only. The two sentinels prevent ambiguous offsets.
#ifdef __IMXRT1062__
extern "C" {
__attribute__((used,section(".progmem.secure_slot"))) extern const uint8_t studio_slot[48]={
  77,85,51,55,75,69,89,60,
  0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
  0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
  62,75,69,89,51,55,69,78};
}
// i.MX RT1062 TRNG. No time-based fallback and no busy-wait on USB input.
inline void studioStartRandom(){
  CCM_CCGR6|=CCM_CCGR6_TRNG(3);
  TRNG_MCTL=TRNG_MCTL_PRGM|TRNG_MCTL_ERR|TRNG_MCTL_RST_DEF;
  TRNG_SCMISC=TRNG_SCMISC_RTY_CT(1)|TRNG_SCMISC_LRUN_MAX(34);
  TRNG_SCML=(268u<<16)|1384u;
  TRNG_SCR1L=(178u<<16)|405u;TRNG_SCR2L=(122u<<16)|220u;
  TRNG_SCR3L=(88u<<16)|125u;TRNG_SCR4L=(64u<<16)|75u;
  TRNG_SCR5L=(46u<<16)|47u;TRNG_SCR6PL=(46u<<16)|47u;
  TRNG_PKRMAX=26912;TRNG_PKRRNG=2467;TRNG_FRQMAX=25600;TRNG_FRQMIN=1600;
  TRNG_SBLIM=63;TRNG_SDCTL=TRNG_SDCTL_ENT_DLY(3200)|TRNG_SDCTL_SAMP_SIZE(2500);
  TRNG_MCTL=TRNG_MCTL_SAMP_MODE(2);
  (void)TRNG_ENT15;(void)TRNG_ENT0;
}
inline bool studioRandom(uint8_t out[32]){
  uint32_t status=TRNG_MCTL;
  if(status&TRNG_MCTL_ERR){studioStartRandom();return false;}
  if(!(status&TRNG_MCTL_ENT_VAL))return false;
  uint32_t pool[16]={TRNG_ENT0,TRNG_ENT1,TRNG_ENT2,TRNG_ENT3,TRNG_ENT4,TRNG_ENT5,TRNG_ENT6,TRNG_ENT7,
   TRNG_ENT8,TRNG_ENT9,TRNG_ENT10,TRNG_ENT11,TRNG_ENT12,TRNG_ENT13,TRNG_ENT14,TRNG_ENT15};
  (void)TRNG_ENT0;
  uint32_t different=0;
  for(int i=1;i<16;i++)different|=pool[i]^pool[0];
  crypto_blake2b(out,32,(const uint8_t*)pool,sizeof(pool));crypto_wipe(pool,sizeof(pool));
  return different!=0;
}
inline void studioKey(uint8_t key[32]){
  auto slot=(const volatile uint8_t*)studio_slot;
  for(int i=0;i<32;i++)key[i]=slot[8+i];
}
#endif

class SecureLine {
  static constexpr unsigned maxLen=768;
  uint8_t packet[maxLen+16]={},session[32]={};
  char tx[2*sizeof(packet)+4]={};
  unsigned head=0,tail=0,nibble=0,phase=0;
  char kind=0;
  uint64_t seq=0;
  uint32_t last=0;
  void send(char type,unsigned n){
    static const char digits[]="0123456789ABCDEF";
    tail=0;head=0;tx[tail++]=':';tx[tail++]=type;
    for(unsigned i=0;i<n;i++){tx[tail++]=digits[packet[i]>>4];tx[tail++]=digits[packet[i]&15];}
    tx[tail++]='\n';
  }
  void nonce(uint8_t n[24],char side){
    n[0]=side;for(unsigned i=0;i<8;i++)n[16+i]=uint8_t(seq>>(8*i));
  }
  bool begin(){
    uint8_t key[32],buffer[65]={},tag[32],zero[32]={};
    studioKey(key);
    buffer[0]='H';memcpy(buffer+1,packet,32);
    crypto_blake2b_keyed(tag,32,key,32,buffer,33);
    bool ok=crypto_verify32(key,zero)!=0&&crypto_verify32(tag,packet+32)==0&&studioRandom(buffer+33);
    if(ok){
      buffer[0]='S';crypto_blake2b_keyed(session,32,key,32,buffer,65);
      buffer[0]='B';memcpy(packet,buffer+33,32);
      crypto_blake2b_keyed(packet+32,32,key,32,buffer,65);
      seq=1;last=millis();send('B',64);
    }
    crypto_wipe(key,32);crypto_wipe(tag,32);crypto_wipe(buffer,65);
    return ok;
  }
 public:
  bool pending()const{return head<tail;}
  bool expired()const{return seq&&uint32_t(millis()-last)>=45000u;}
  void clear(){
    if(seq||phase||tail){crypto_wipe(session,32);crypto_wipe(packet,sizeof(packet));crypto_wipe(tx,sizeof(tx));}
    head=tail=phase=nibble=0;seq=0;
  }
  void transmit(){
    int available=Serial.availableForWrite();
    if(!pending()||available<=0)return;
    unsigned count=tail-head;if(count>96)count=96;if(count>unsigned(available))count=available;
    head+=Serial.write((const uint8_t*)tx+head,count);
  }
  // Positive result means one authenticated command. -1 means new handshake.
  int receive(char *out){
    for(unsigned budget=0;budget<96&&Serial.available();budget++){
      int c=Serial.read();if(c<0)break;
      if(c==':'){phase=1;nibble=0;continue;}
      if(!phase)continue;
      if(phase==1){
        if(c=='H'||c=='D'){kind=char(c);phase=2;}else phase=0;
        continue;
      }
      if(c=='\n'){
        phase=0;if(nibble&1)continue;
        unsigned n=nibble/2;
        if(kind=='H'){if(n==64&&begin())return -1;continue;}
        if(!seq||n<=16||n>=maxLen+16)continue;
        uint8_t iv[24]={};nonce(iv,'Q');
        if(crypto_aead_unlock((uint8_t*)out,packet,session,iv,nullptr,0,packet+16,n-16)!=0)continue;
        out[n-16]=0;last=millis();return int(n-16);
      }
      int v=(c>='0'&&c<='9')?c-'0':(c>='A'&&c<='F'?c-'A'+10:-1);
      if(v<0||nibble>=2*sizeof(packet)){phase=0;continue;}
      if(nibble&1)packet[nibble/2]|=uint8_t(v);else packet[nibble/2]=uint8_t(v<<4);
      ++nibble;
    }
    return 0;
  }
  void respond(const char *msg,size_t len){
    if(!seq||len>=maxLen||seq==UINT64_MAX){clear();return;}
    uint8_t iv[24]={};nonce(iv,'A');
    crypto_aead_lock(packet+16,packet,session,iv,nullptr,0,(const uint8_t*)msg,len);
    send('D',unsigned(len)+16);++seq;
  }
};
