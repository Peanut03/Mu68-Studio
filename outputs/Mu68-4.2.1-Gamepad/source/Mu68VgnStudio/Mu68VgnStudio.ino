/* Standalone gamepad, stored player profile, no Studio communication. */
#include <Arduino.h>
#include <USBHost_t36.h>
#include "StickSettings.h"
#include "Mu68Travel.h"
#include "InputProtocol.h"
#include "XInputReport.h"
#if !defined(ARDUINO_TEENSY41) || !defined(XPAD_EP)
#error Build the Teensy 4.1 XUSB target via build.py
#endif
extern "C" void xpad_send(const uint8_t *);

sticks::Engine engine;
sticks::Mapper mapper;
sticks::PadState lastPad;

// 相对位移按 HID 报告累加，避免多份报告在一次主循环之间相互覆盖。
// 滚轮每个方向只保留一帧，不排队、不自动重复。
class VgnMouse : public MouseController {
  volatile int32_t dx=0,dy=0;
  volatile uint8_t wheelBits=0;
  bool moved=false,relative=true;
  void hid_input_begin(uint32_t u,uint32_t flags,int lo,int hi) override {
    relative=(flags&4)!=0;
    MouseController::hid_input_begin(u,flags,lo,hi);
  }
 protected:
  hidclaim_t claim_collection(USBHIDParser *p,Device_t *dev,uint32_t usage) override {
    if(!dev || !p || (isVgnReceiver(dev)&&p->interfaceNumber()!=2) ||
       (usage!=0x10002 && usage!=0x10001))return CLAIM_NO;
    auto result=MouseController::claim_collection(p,dev,usage);
    if(result!=CLAIM_NO)++collections;
    return result;
  }
  void disconnect_collection(Device_t *dev) override {
    MouseController::disconnect_collection(dev);
    if(--collections==0){
      dx=dy=0;wheelBits=0;moved=false;mouseDataClear();
      packets=moves=0;lastBytes=lastButtons=0;
    }
  }
  // 只统计首个鼠标集合收到的非空传输，仍由 USBHost_t36 按报告描述符解析。
  bool hid_process_in_data(const Transfer_t *tr) override {
    if(tr && tr->buffer){
      const unsigned remaining=(tr->qtd.token>>16)&0x7FFFu;
      if(remaining<tr->length){++packets;lastBytes=tr->length-remaining;}
    }
    return false;
  }
  void hid_input_data(uint32_t usage,int32_t value) override {
    if(!relative&&(usage==0x10030||usage==0x10031||usage==0x10038))return;
    if((usage==0x10030 || usage==0x10031) && value)moved=true;
    if(usage==0x10030)dx=add(dx,value);
    if(usage==0x10031)dy=add(dy,value);
    if(usage==0x10038 && value)wheelBits|=value>0?1:2;
    MouseController::hid_input_data(usage,value);
  }
  void hid_input_end() override {
    MouseController::hid_input_end();
    if(moved){++moves;moved=false;}
    lastButtons=getButtons();
  }
 public:
  volatile unsigned collections=0,packets=0,moves=0,lastButtons=0,lastBytes=0;
  static int32_t add(int32_t current,int32_t delta){
    int64_t sum=int64_t(current)+delta;
    return sum>4000000?4000000:(sum< -4000000?-4000000:int32_t(sum));
  }
  explicit VgnMouse(USBHost& h):MouseController(h){}
  void take(int32_t& x,int32_t& y,uint8_t& wheel,uint8_t& b){
    noInterrupts();
    x=dx;y=dy;dx=0;dy=0;
    int w=getWheel();
    wheel=wheelBits|(w>0?1:w<0?2:0);wheelBits=0;
    b=getButtons();mouseDataClear();
    interrupts();
  }
};

USBHost host;
Mu68Travel travelSource(host);
IrokTravel irokSource(host);
PassiveTravel passive(host);
sticks::Travel travel;
USBHub hub1(host),hub2(host);
StudioKeyboard kb1(host,0),kb2(host,1);
StudioHidParser hid1(host),hid2(host),hid3(host),hid4(host);
StudioHidParser hid5(host),hid6(host),hid7(host),hid8(host);
VgnMouse mouse1(host),mouse2(host);
USBHIDInput *links[]={&kb1,&kb2,&mouse1,&mouse2};
VgnMouse *mice[]={&mouse1,&mouse2};
volatile bool pendingKeys[2][128]={};
bool key[128]={},observer=false;
uint8_t mouseButtons[2]={},previousButtons=0,previousFlags=0,wheelPending=0;
uint32_t lastLight=0,lastFrameUs=0;
int32_t sumX=0,sumY=0;

// 只读快照。仅复制计数和 USB 元数据时关中断，格式化与串口发送时不阻塞输入。
void sticks::mouseReply(char *out,size_t capacity){
  StudioHidParser *parsers[]={&hid1,&hid2,&hid3,&hid4,&hid5,&hid6,&hid7,&hid8};
  struct HidInfo {unsigned vid,pid,number,size,protocol;};
  HidInfo info[sizeof(parsers)/sizeof(parsers[0])];
  unsigned count=0,collections=0,packets=0,moves=0,buttons=0,bytes=0;
  noInterrupts();
  for(auto *p:parsers)if(*p){
    info[count++]={unsigned(p->idVendor()),unsigned(p->idProduct()),
      unsigned(p->interfaceNumber()),unsigned(p->inSize()),unsigned(p->interfaceProtocol())};
  }
  for(auto *m:mice){
    collections+=m->collections;packets+=m->packets;moves+=m->moves;
    buttons|=m->lastButtons;
    if(m->lastBytes)bytes=m->lastBytes;
  }
  interrupts();
  int n=snprintf(out,capacity,"STICKS3 MOUSE %u %u %u %u %u %u",
    collections,packets,moves,buttons,bytes,count);
  for(unsigned i=0;i<count && n>=0 && size_t(n)<capacity;i++){
    const HidInfo &h=info[i];
    int written=snprintf(out+n,capacity-n," %04X:%04X,%u,%u,%u",
      h.vid,h.pid,h.number,h.size,h.protocol);
    if(written<0){n=-1;break;}
    n+=written;
  }
  if(n<0 || size_t(n)+2>capacity){snprintf(out,capacity,"STICKS3 ERR FORMAT\n");return;}
  out[n++]='\n';out[n]=0;
}

void keyEvent(unsigned port,uint8_t code,bool down) {
  if(code>=224 && code<=231)code-=121;
  if(code>=128||port>1)return;
  pendingKeys[port][code]=down;
  const int i=sticks::travelIndex(code);
  if(i>=0)travelSource.digital((port?kb2:kb1).physical(),unsigned(i),down);
}

// Five live bits only (W,A,S,D,left Shift), no keyboard history.
void sticks::keysReply(char *out,size_t cap){
  unsigned mask=0,waiting=0,totals[4];
  const unsigned codes[]={26,4,22,7,104};
  for(unsigned i=0;i<5;i++)if(key[codes[i]])mask|=1u<<i;
  travelSource.diagnostics(waiting,totals);
  snprintf(out,cap,"STICKS3 KEYS %u %u %u %u %u %u\n",mask,waiting,
    totals[0],totals[1],totals[2],totals[3]);
}
void sticks::travelReply(char *out,size_t cap){travelSource.status(out,cap);}
void press1(uint8_t c){keyEvent(0,c,true);}
void press2(uint8_t c){keyEvent(1,c,true);}
void release1(uint8_t c){keyEvent(0,c,false);}
void release2(uint8_t c){keyEvent(1,c,false);}

uint8_t interfaces(KeyboardProfile) {
  uint8_t mask=(hub1?16:0)|(hub2?32:0);
  for(unsigned i=0;i<4;i++){
    if(!*links[i])continue;
    mask|=1u<<i;
  }
  return mask;
}

#ifdef ARDUINO_TEENSY41
#if defined(__IMXRT1062__)
extern "C" void xpad_stats(unsigned *);
#else
static void xpad_stats(unsigned *out){for(unsigned i=0;i<5;i++)out[i]=0;}
#endif
static unsigned frames390,full390,cost390,peak390;
static int raw390;
void studioPerf(char *out,size_t len){
  unsigned t[5];xpad_stats(t);
  unsigned packets=0;
  for(auto *m:mice)packets+=m->packets;
  snprintf(out,len,"STICKS3 PERF %u %u %u %u %u %u %u %u %u %u %u %d %u %u\n",
    unsigned(millis()),packets,t[0],t[1],t[2],t[3],t[4],frames390,full390,cost390,peak390,
    raw390,sticks::hid(engine.right.x),engine.config().map[0][0]);
  peak390=0;
}
#endif
void sendPad(){
  uint8_t report[20];
  compat::encode(report,lastPad.buttons,lastPad.hat,lastPad.lt,lastPad.rt,
                 engine.left.x,engine.left.y,engine.right.x,engine.right.y);
  xpad_send(report);
}

static bool imported=false;
static float digital[4]={};
bool studioInput(const char* cmd,char* out,size_t size){
  if(!strcmp(cmd,"!INPUTS")){
    unsigned n=snprintf(out,size,"STICKS3 INPUTS");
    for(auto *d:links)n+=snprintf(out+n,size-n," %u %u",*d?unsigned(d->idVendor()):0,*d?unsigned(d->idProduct()):0);
    snprintf(out+n,size-n," %u %u %u\n",unsigned(travel.online),unsigned(passive.attached()),unsigned(imported));return true;
  }
  bool save=!strncmp(cmd,"!RULESAVE ",10),apply=!strncmp(cmd,"!RULESET ",9);
  if(!save&&!apply&&strcmp(cmd,"!RULE"))return false;
  if(save||apply){
    InputRule r={};const char *q=cmd+(save?9:8);
    for(auto &v:r.v){
      uint32_t value;
      if(!sticks::space(q)||!sticks::number(q,value,65535)){snprintf(out,size,"STICKS3 ERR RULE\n");return true;}
      v=value;
    }
    if(*q||!r.valid()){snprintf(out,size,"STICKS3 ERR RULE\n");return true;}
    if(save&&!storeRule(r)){snprintf(out,size,"STICKS3 ERR STORAGE\n");return true;}
    passive.install(r);
  }
  unsigned n=snprintf(out,size,"STICKS3 RULE");
  for(auto v:passive.rule.v)n+=snprintf(out+n,size-n," %u",unsigned(v));
  snprintf(out+n,size-n,"\n");return true;
}

__attribute__((used,section(".progmem.profile_slot"))) extern const uint8_t baked[800]={'M','U','3','8','C','F','G','<'};
void setup(){
  pinMode(LED_BUILTIN,OUTPUT);
#ifdef __IMXRT1062__
#endif
  engine.configure(sticks::loadConfig());
  engine.anti=sticks::loadAnti();
  engine.rampMode=sticks::loadRamp();
  const volatile uint8_t* slot=baked;
  if(slot[8]=='P'&&slot[9]<=2){
    char line[790];for(unsigned i=0;i<789;i++)line[i]=char(slot[10+i]);line[789]=0;
    sticks::Config c={};
    sticks::Anti a{};
    if(sticks::parseConfig(line,c,&a)&&engine.configure(c)){engine.rampMode=slot[9];engine.anti=a;}
  }
  kb1.attachRawPress(press1);kb1.attachRawRelease(release1);
  kb2.attachRawPress(press2);kb2.attachRawRelease(release2);
  passive.install(loadRule());
  host.begin();
  lastFrameUs=micros();
}

void loop(){
  host.Task();
  const uint32_t now=millis();
  const KeyboardProfile profile=keyboardProfile(engine.config());
  const uint8_t mask=interfaces(profile);
  bool reset=(mask&15)!=(previousFlags&15);
  previousFlags=mask;
  bool changed=false;
  for(unsigned i=0;i<128;i++){
    bool down=((mask&1)&&pendingKeys[0][i])||((mask&2)&&pendingKeys[1][i]);
    if(key[i]!=down){changed=true;key[i]=down;}
  }
  if(profile==KeyboardProfile::Mu68)travelSource.poll(now,engine.config(),travel);
  else if(profile==KeyboardProfile::Mixed)travel=sticks::Travel{};
  irokSource.poll(profile==KeyboardProfile::Irok,engine.config(),key,travel);
  float custom[4]={};
  imported=!travel.online&&passive.poll(now,kb1.physical(),kb2.physical(),travel,custom);
  if(reset) {
    engine.clear();travelSource.clear();irokSource.clear();
    for(auto &depth:travel.raw)depth=0;
    wheelPending=0;sumX=sumY=0;
  }
  for(unsigned i=0;i<2;i++){
    if(!(mask&(1u<<i)))for(auto &s:pendingKeys[i])s=false;
    VgnMouse &m=*mice[i];
    int32_t x=0,y=0;uint8_t wheel=0;
    if(m.available())m.take(x,y,wheel,mouseButtons[i]);
    if(!(mask&(4u<<i))){mouseButtons[i]=0;continue;}
    if(!reset && (x||y||wheel)){
      changed=true;
      sumX=VgnMouse::add(sumX,x);sumY=VgnMouse::add(sumY,y);
      wheelPending|=wheel;
    }
  }
  uint8_t b=mouseButtons[0]|mouseButtons[1];
  if(changed||b!=previousButtons)lastLight=now;
  previousButtons=b;
  digitalWrite(LED_BUILTIN,observer?((now/400)%2):now-lastLight<80);

  // 锁存按主循环检测上升沿，手柄输出按 1 ms 刷新，右杆默认只取当前帧。
  uint32_t frameNow=micros(),dt=frameNow-lastFrameUs;
  const bool frame=reset||dt>=sticks::frameUs;
  const float *depths=engine.depths(travel,reset||observer,frame,dt);
  bool center=!observer&&engine.config().map[0][0]==1&&(wheelPending&1);
  float resolved[4]={};
  const unsigned directions[4]={26,4,22,7};
  for(unsigned i=0;i<4;i++){
    bool down=false;
    for(unsigned port=0;port<2;port++){
      if(!(mask&(1u<<port))||!pendingKeys[port][directions[i]])continue;
      auto *k=links[port];
      if(imported&&passive.owns(port?kb2.physical():kb1.physical()))continue;
      if(profile==KeyboardProfile::Mu68&&k->idVendor()==0x0416&&k->idProduct()==0x7372)continue;
      if(profile==KeyboardProfile::Irok&&k->idVendor()==0x2f81&&k->idProduct()==0x3007)continue;
      down=true;
    }
    if(reset||observer||dt>40000||imported)digital[i]=0;
    else if(frame){
      unsigned ms=passive.rule.v[down?InputRule::UP:InputRule::DOWN];
      const float delta=ms?float(dt)/(1000*ms):1;
      digital[i]=down?fminf(1,digital[i]+delta):fmaxf(0,digital[i]-delta);
    }
    resolved[i]=(reset||observer)?0:(imported?custom[i]:fmaxf(digital[i],depths[i]));
  }
  depths=resolved;
  sticks::PadState next=mapper.read(engine.config(),observer,key,b,center?(wheelPending&2):wheelPending,travel,reset,now,depths);
  if(frame){
#ifdef ARDUINO_TEENSY41
    unsigned start390=micros();
#endif
    lastPad=next;
    if(reset||next.menuReset)engine.clear();
    else if(observer){engine.clear();engine.left=sticks::compensate(sticks::leftCurve(next.rawLeft,engine.config()),engine.anti.left);}
    else engine.step(next.rawLeft,observer?0:sumX,observer?0:sumY,dt,center);
    sendPad();
#ifdef ARDUINO_TEENSY41
    unsigned elapsed390=micros()-start390;
    frames390++;cost390+=elapsed390;if(elapsed390>peak390)peak390=elapsed390;
    if(sticks::norm(engine.right)>.999f)full390++;
    raw390=sticks::hid(sticks::motion(sumX,sumY,dt,engine.config()).x);
#endif
    sumX=sumY=0;wheelPending=0;lastFrameUs=frameNow;
  }
}
