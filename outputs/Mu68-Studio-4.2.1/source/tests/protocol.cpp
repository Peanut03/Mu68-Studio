// From the source directory (XInputReport.h alongside Mu68VgnStudio):
// g++ -std=c++17 -Wall -Wextra -Werror -O2 -Itests -I. tests/protocol.cpp -o protocol.exe
#define XPAD_EP 1
#define bit(n) (1UL << (n))  // Arduino wiring.h
#include "../Mu68VgnStudio/Mu68VgnStudio.ino"
#include <iostream>
#include <sstream>
#include <iomanip>
#include <string>
#include <cstdlib>

static uint8_t xusb[20];
void studioUSBInfo(char *out,size_t cap){snprintf(out,cap,"STICKS3 USB 0 0\n");}
extern "C" void xpad_send(const uint8_t *p){memcpy(xusb,p,sizeof(xusb));}

namespace studioMock {
using std::string;
using namespace sticks;
int cmdCount=0,tries=0;
void tick(int n=1){while(n--){t++;loop();}}
string cfg(const Config& c,bool lower=false){
  std::ostringstream o;
  o<<"STICKS3 CFG";
  for(auto x:c.v)o<<' '<<x;
  o<<std::hex<<std::setfill('0');
  if(!lower)o<<std::uppercase;
  for(const auto &page:c.map){
    o<<' ';for(auto a:page)o<<std::setw(2)<<unsigned(a);
  }
  o<<'\n';return o.str();
}
string cmd(string in) {
  Serial.out.clear();Serial.buffer=in+"\n";++cmdCount;
  tick(22);
  assert(Serial.buffer.empty());
  return Serial.out;
}
void want(string in,string out){
  string result=cmd(in);
  if(result!=out){std::cerr<<in<<"\nwant: "<<out<<"got: "<<result<<"\n";std::abort();}
}
string set(const Config& c,bool lower=false) {
  string s=cfg(c,lower);s.pop_back();
  return "!SET"+s.substr(11);
}
void expectConfig(const Config& c){
  want("!GET",cfg(c));
}
void inject(unsigned r,unsigned c,unsigned v){
  uint8_t msg[64]={1,33,0,0,0,3,0,(uint8_t)r,(uint8_t)c,(uint8_t)v};
  Transfer_t tr={msg};
  USBHIDInput *source=&travelSource;
  source->hid_process_in_data(&tr);
}
void matrix(){
  static_assert(sticks::frameUs==1000,"Expected 1 ms output");
  for(int watch=0;watch<2;watch++)for(int u=4;u<135;u++)for(int code=0;code<256;code++){
    Config c=defaults;
    memset(c.map,0,sizeof(c.map)); c.map[watch][u]=code;
    const bool timed=(code==47 || (code>=104 && code<=253 && code!=118))&&!watch&&u==32;
    const bool allowed=code<=46 || timed || (code>64 && code<104 && code!=66 && code!=97);
    assert(valid(c)==allowed);
    if(!allowed)continue;
    const bool toggle=code==40||code==41||(code>=65&&code<=103);
    const int target=code==40?33:code==41?2:timed?4:code>=65?code-64:code;
    Mapper mapper;
    bool keys[128]={};
    if(u<128)keys[u]=true;
    uint8_t mouse=(u>=128&&u<133)?1u<<(u-128):0;
    uint8_t wheel=u>=133?1u<<(u-133):0;
    Travel v;v.online=true;
    for(auto &x:v.raw)x=20;
    const bool analog=!watch && (u==4||u==7||u==22||u==26);
    auto p=mapper.read(c,watch,keys,mouse,wheel,v);
    uint32_t bits=target==39?48:target==42?128:
        target>=1&&target<=32?(uint32_t(1)<<(target-1)):0;
    assert(p.buttons==bits && p.lt==(target==33) && p.rt==(target==34));
    assert(p.menuReset==(target==42));
    assert(p.hat==(target>=35&&target<=38?(target-35)*90:-1));
    float mag=analog?0.5f:1.0f;
    assert(p.rawLeft.x==(target==44?mag:target==46?-mag:0));
    assert(p.rawLeft.y==(target==43?-mag:target==45?mag:0));
    auto hold=mapper.read(c,watch,keys,mouse,wheel,v);
    assert(hold.buttons==bits && hold.lt==p.lt && hold.rt==p.rt && hold.hat==p.hat);
    memset(keys,0,sizeof(keys)); v=Travel{};
    auto up=mapper.read(c,watch,keys,0,0,v);
    assert(up.buttons==((toggle||timed)?bits:0) && up.lt==(toggle&&p.lt) && up.rt==(toggle&&p.rt));
    assert(up.hat==(toggle?p.hat:-1));
    assert(up.rawLeft.x==0&&up.rawLeft.y==0);
    if(toggle){
      if(u<128)keys[u]=true;
      auto second=mapper.read(c,watch,keys,mouse,wheel,v);
      assert(!second.buttons&&!second.lt&&!second.rt&&second.hat==-1);
    }
    auto release=mapper.read(c,watch,keys,0,0,v,true);
    assert(!release.buttons&&!release.lt&&!release.rt&&release.hat==-1);
    ++tries;
  }
}
// Every target, two hold sources, two toggle sources. Continuous overlap
// produces one toggle edge even if the sources hand off in either order.
void mixedEdges(){
  for(int a=1;a<=39;a++){
    Config c=defaults;memset(c.map,0,sizeof(c.map));
    auto &p=c.map[0];
    p[8]=p[9]=a;
    p[6]=p[128]=a==2?41:a==33?40:a+64;
    p[41]=42;
    assert(valid(c));
    Mapper m;
    bool keys[128]={};
    auto check=[&](int holds,int toggles,bool expect,bool menu=false,bool reset=false){
      keys[8]=holds&1;keys[9]=holds&2;keys[6]=toggles&1;keys[41]=menu;
      const PadState s=m.read(c,false,keys,(toggles&2)?1:0,0,{},reset);
      const uint32_t buttons=a<=32?(1u<<(a-1)):a==39?48:0;
      assert(s.buttons==((expect?buttons:0u)|(menu?128u:0u)));
      assert(s.lt==(expect&&a==33) && s.rt==(expect&&a==34));
      assert(s.hat==(expect&&a>=35&&a<=38?(a-35)*90:-1));
      assert(s.menuReset==menu);
    };
    check(1,0,true);check(3,0,true);check(2,0,true);check(0,0,false);
    check(0,1,true);check(0,3,true);check(0,2,true);check(0,0,true);
    check(1,0,true);check(1,1,true);check(1,0,true);check(0,0,false);
    check(1,3,true);check(0,0,true);check(0,3,false);check(0,0,false);
    check(0,2,true);check(0,2,false,true);check(0,2,false);check(0,0,false);
    check(1,1,true,true);check(0,1,false);check(0,0,false);
    check(0,1,true);check(1,1,false,false,true);check(0,1,false);check(0,0,false);
    check(0,1,true);check(0,0,true);
    assert(!m.read(c,true,keys,0,0,{}).buttons);
    check(0,0,false);
  }
  Config c=defaults;memset(c.map,0,sizeof(c.map));
  auto &p=c.map[0];
  p[6]=103;p[7]=69;p[8]=6;p[9]=39;p[10]=99;p[11]=36;p[12]=37;
  Mapper m;bool keys[128]={};
  auto check=[&](int u,bool down,uint32_t buttons,int hat=-1){
    keys[u]=down;
    const auto s=m.read(c,false,keys,0,0,{});
    assert(s.buttons==buttons && s.hat==hat);
  };
  check(6,true,48);check(6,false,48);check(7,true,48);check(7,false,48);
  check(6,true,16);check(8,true,48);check(9,true,48);check(7,true,48);
  check(9,false,32);check(8,false,0);
  check(10,true,0,0);check(10,false,0,0);check(11,true,0,45);
  check(12,true,0,90);check(11,false,0,-1);check(12,false,0,0);check(10,true,0,-1);
}
void legacy(){
  static_assert(sizeof(Config)==308 && sizeof(Record)==320,"STICKS3 layout");
  assert(address()==3884);
  assert(defaults.map[0][6]==41 && defaults.map[0][103]==2);
  // Tag, version and checksum were computed with the old XInput firmware.
  Record original{0x334b5453u,defaults,3,0x44a7691cu};
  original.cfg.map[0][6]=2;original.cfg.map[0][32]=4;
  memcpy(EEPROM.bytes+3884,&original,sizeof(original));
  setup();tick();expectConfig(original.cfg);
  assert(!EEPROM.writes && !memcmp(EEPROM.bytes+3884,&original,sizeof(original)));
  bool keys[128]={};Mapper m;
  keys[6]=true;assert(m.read(engine.config(),false,keys,0,0,{}).buttons==2);
  keys[6]=false;assert(!m.read(engine.config(),false,keys,0,0,{}).buttons);
  // A 3.6 record with the 3 key still set to plain Y must load unchanged.
  Record prior{tag,defaults,3,0};
  prior.cfg.map[0][32]=4;
  prior.check=hashRecord(prior);
  memcpy(EEPROM.bytes+3884,&prior,sizeof(prior));
  setup();tick();expectConfig(prior.cfg);
  assert(!EEPROM.writes && !memcmp(EEPROM.bytes+3884,&prior,sizeof(prior)));
  keys[32]=true;assert(m.read(engine.config(),false,keys,0,0,{},false,1).buttons==8);
  assert(m.read(engine.config(),false,keys,0,0,{},false,2000).buttons==8);
  keys[32]=false;assert(!m.read(engine.config(),false,keys,0,0,{},false,2001).buttons);
  // 3.6.1 uses 47 for a fixed 1500 ms. Booting with an older EEPROM record
  // must preserve that duration, not substitute the new default.
  prior.cfg.map[0][32]=47;
  prior.check=hashRecord(prior);
  memcpy(EEPROM.bytes+3884,&prior,sizeof(prior));
  setup();tick();expectConfig(prior.cfg);
  assert(!EEPROM.writes && !memcmp(EEPROM.bytes+3884,&prior,sizeof(prior)));
  keys[32]=true;assert(m.read(engine.config(),false,keys,0,0,{},false,3000).buttons==8);
  keys[32]=false;assert(m.read(engine.config(),false,keys,0,0,{},false,4499).buttons==8);
  assert(!m.read(engine.config(),false,keys,0,0,{},false,4500).buttons);
  EEPROM.bytes[3884]^=1;
  assert(!saveConfig(defaults)&&!EEPROM.writes);
  assert(loadConfig().map[0][6]==41);
  memset(EEPROM.bytes,0xff,sizeof(EEPROM.bytes));
}
void modes(){
  want("!CAPS","STICKS3 CAPS 1\n");want("!MODES","STICKS3 MODES 1\n");
  want("!SAVE","STICKS3 ERR SET_FIRST\n");
  Config c=defaults;
  c.map[0][8]=41;c.map[0][133]=67;c.map[1][6]=65;c.map[1][9]=103;
  c.map[0][11]=0;c.map[0][109]=38;
  want(set(c,true),cfg(c));expectConfig(c);
  want("!TEST 0 6 103 0 0 0 0 0","STICKS3 TEST 2 -1 0 0 512 512\n");
  want("!ADSCANCEL","STICKS3 ADSCANCEL 1\n");
  want("!ADSTEST","STICKS3 ADSTEST 22\n");
  want("!CROUCH","STICKS3 CROUCH 1\n");
  want("!TEST 0 6 44 0 0 0 0 0","STICKS3 TEST 1 -1 0 0 512 512\n");
  want("!TEST 1 6 9 0 0 0 0 0","STICKS3 TEST 49 -1 0 0 512 512\n");
  want("!TEST 0 11 109 0 0 0 0 0","STICKS3 TEST 0 270 0 0 512 512\n");
  const auto before=EEPROM.writes;
  for(int page=0;page<2;page++)for(int code=47;code<256;code++){
    if(code>=65 && code<=103 && code!=66 && code!=97)continue;
    auto bad=c;bad.map[page][134]=code;
    want(set(bad),"STICKS3 ERR INPUT\n");
    want("!SAVE","STICKS3 ERR SET_FIRST\n");
    assert(!saveConfig(bad));
    Record rec{tag,bad,3,0};rec.check=hashRecord(rec);assert(!intact(rec));
  }
  expectConfig(c);assert(EEPROM.writes==before);
  want(set(c),cfg(c));want("!MODES","STICKS3 MODES 1\n");
  want("!SAVE","STICKS3 SAVED\n");assert(EEPROM.writes==before+1);
  auto stored=loadConfig();assert(!memcmp(&stored,&c,sizeof(c)));
  want("!SAVE","STICKS3 ERR SET_FIRST\n");

  // Two physical ports, repeat, modifiers, wheel pulses, reset and unplug.
  kb2.plug(0x0416,0x7372);tick(2);
  auto check=[](unsigned buttons){
    tick();
    assert(lastPad.buttons==buttons);
    assert(xusb[0]==0&&xusb[1]==20&&xusb[3]==((buttons&15)<<4));
  };
  kb1.down(6);check(2);kb1.down(6);check(2);
  kb2.down(6);check(2);kb1.up(6);check(2);kb2.up(6);check(2);
  want("!TEST 0 0 0 0 0 0 0 0","STICKS3 TEST 0 -1 0 0 512 512\n");
  check(2);
  kb1.down(224);check(2);kb1.down(6);check(2);kb1.up(6);check(2);
  kb2.down(224);check(2);kb1.up(224);check(2);kb2.up(224);check(0);
  // Raw USB modifier 224 and Space across both keyboard interfaces.
  kb1.down(6);check(2);kb1.up(6);check(2);
  kb1.down(224);check(2);kb1.up(224);check(0);
  kb1.down(6);check(2);kb1.up(6);check(2);
  kb1.down(44);check(3);tick(32);check(1);kb1.up(44);check(0);
  kb1.down(6);check(2);kb1.up(6);check(2);
  kb1.down(224);check(2);
  for(unsigned i=0;i<8;i++){
    kb2.down(44);check(3);check(3);kb2.up(44);check(2);
  }
  kb1.up(224);check(0);
  kb1.down(9);check(4);kb2.down(21);check(4);kb1.up(9);check(4);kb2.up(21);check(0);
  mouse1.move(0,0,1,0);check(4);check(4);mouse1.move(0,0,1,0);check(0);
  kb1.down(6);kb2.down(8);check(2);kb2.up(8);check(2);kb1.up(6);check(2);
  kb1.connected=false;check(0);check(0);kb1.plug(0x0416,0x7372);check(0);
  kb1.down(6);check(2);want("R","STICKS3 READY PLAYER\n");check(0);
  kb1.up(6);check(0);kb1.down(6);check(2);
  want("O","STICKS3 READY OBSERVER\n");check(0);kb1.up(6);check(0);
  kb1.down(6);check(1);want("P","STICKS3 READY PLAYER\n");check(0);
  kb1.up(6);check(0);kb1.down(6);check(2);want(set(c),cfg(c));check(0);
  kb1.up(6);check(0);kb1.down(6);check(2);kb1.connected=false;check(0);
  kb1.plug(0x0416,0x7372);check(0);check(0);
  kb2.down(224);check(2);kb2.connected=false;check(0);check(0);
}
void timedThree(){
  static_assert(defaults.map[0][30]==4 && defaults.map[0][31]==4 && defaults.map[0][32]==111);
  static_assert(defaults.map[0][91]==0 && defaults.map[1][32]==0);
  const unsigned writes=EEPROM.writes;
  auto c=defaults;
  c.map[0][32]=47; // Keep the previous 3.6.1 fixed-duration regression suite.
  want("!TIMED","STICKS3 TIMED 1\n");
  for(int page=0;page<2;page++){
    auto bad=c;bad.map[page][page?32:91]=47;
    want(set(bad),"STICKS3 ERR INPUT\n");
    assert(!valid(bad));
  }
  want(set(c),cfg(c));
  want("!TEST 0 32 0 0 0 0 0 0","STICKS3 TEST 8 -1 0 0 512 512\n");
  want("!TEST 0 32 41 0 0 0 0 0","STICKS3 TEST 128 -1 0 0 512 512\n");
  want("!TEST 1 32 0 0 0 0 0 0","STICKS3 TEST 0 -1 0 0 512 512\n");
  auto y=[](bool expected){
    assert(lastPad.buttons==(expected?8u:0u));
    assert(xusb[3]==(expected?0x80:0));
  };
  y(false);
  for(int code:{30,31,91}){
    kb1.down(code);tick();y(code!=91);kb1.up(code);tick();y(false);
  }
  // A one-frame tap gives 1500 consecutive XUSB reports, including wrap.
  for(uint32_t start:{100u,UINT32_MAX-750u}){
    t=start-1;
    kb1.down(32);tick();y(true);kb1.up(32);
    for(int i=1;i<1500;i++){tick();y(true);}
    tick();y(false);assert(t==start+1500u);
  }
  // Holding 3, or receiving duplicate downs, must not prolong or restart.
  kb1.down(32);tick();y(true);
  for(int i=1;i<=3200;i++){if(i%120==0)kb1.down(32);tick();y(i<1500);}
  kb1.up(32);tick();y(false);
  // Releasing and pressing again starts a fresh 1500 ms, without a gap.
  kb1.down(32);tick();kb1.up(32);tick(900);y(true);
  kb1.down(32);tick();y(true);kb1.up(32);
  want("!TEST 0 0 0 0 0 0 0 0","STICKS3 TEST 0 -1 0 0 512 512\n");
  y(true);tick(1499-22);y(true);tick();y(false);
  // Plain Y and toggled Y stay independent before and after expiry.
  kb1.down(32);tick();kb1.up(32);kb1.down(30);tick();y(true);
  kb1.up(30);tick();y(true);kb1.down(31);tick(1600);y(true);kb1.up(31);tick();y(false);
  c.map[0][8]=68;want(set(c),cfg(c));
  kb1.down(8);tick();kb1.up(8);tick();y(true);
  kb1.down(32);tick();kb1.up(32);tick(1600);y(true);
  kb1.down(8);tick();kb1.up(8);tick();y(false);
  // Reset and remap while 3 stays down. Only a new physical edge can re-arm.
  kb1.down(32);tick();y(true);kb1.down(41);tick();assert(lastPad.buttons==128);
  kb1.up(41);tick();y(false);kb1.up(32);tick();
  kb1.down(32);tick();y(true);want("R","STICKS3 READY PLAYER\n");y(false);
  kb1.up(32);tick();kb1.down(32);tick();y(true);
  want("O","STICKS3 READY OBSERVER\n");y(false);want("P","STICKS3 READY PLAYER\n");y(false);
  kb1.up(32);tick();kb1.down(32);tick();y(true);want(set(c),cfg(c));y(false);
  kb1.up(32);tick();kb1.down(32);tick();y(true);kb1.up(32);tick();y(true);
  kb1.connected=false;tick();y(false);kb1.plug(0x0416,0x7372);tick(2);y(false);
  assert(EEPROM.writes==writes);
}
void durations(){
  static_assert(timedYMs(111)==800 && timedYMs(47)==1500);
  static_assert(timedYMs(104)==100 && timedYMs(253)==15000);
  static_assert(!timedYMs(103) && !timedYMs(118) && !timedYMs(254));
  want("!DURATION","STICKS3 DURATION 1\n");
  want("!TIMED","STICKS3 TIMED 1\n");
  want("!CAPS","STICKS3 CAPS 1\n");
  want("!MODES","STICKS3 MODES 1\n");
  auto c=defaults;
  auto y=[](bool expected){
    assert(lastPad.buttons==(expected?8u:0u));
    assert(xusb[3]==(expected?0x80:0));
  };
  const unsigned writes=EEPROM.writes;
  for(unsigned n=1;n<=150;n++){
    const unsigned ms=n*100;
    c.map[0][32]=n==15?47:103+n;
    assert(timedYMs(c.map[0][32])==ms);
    want(set(c,true),cfg(c));
    want("!DURATION","STICKS3 DURATION 1\n");
    expectConfig(c);
    want("!TEST 0 32 0 0 0 0 0 0","STICKS3 TEST 8 -1 0 0 512 512\n");
    want("!TEST 0 32 41 0 0 0 0 0","STICKS3 TEST 128 -1 0 0 512 512\n");
    want("!TEST 1 32 0 0 0 0 0 0","STICKS3 TEST 0 -1 0 0 512 512\n");
    want("!SAVE","STICKS3 SAVED\n");
    Record saved{};EEPROM.get(address(),saved);
    const auto read=loadConfig();
    assert(intact(saved)&&!memcmp(&read,&c,sizeof(c))&&EEPROM.writes==writes+n);
    // Every duration crosses a simulated unsigned millis() wrap. Check every
    // 1 ms XInput frame, including the first neutral frame after expiry.
    t=UINT32_MAX-ms/2;
    kb1.down(32);tick();y(true);kb1.up(32);
    for(unsigned i=1;i<ms;i++){tick();y(true);}
    tick();y(false);assert(t==ms/2);
  }
  for(unsigned code:{48u,64u,66u,97u,118u,254u,255u}){
    auto bad=c;bad.map[0][32]=code;
    want(set(bad),"STICKS3 ERR INPUT\n");expectConfig(c);
    want("!SAVE","STICKS3 ERR SET_FIRST\n");assert(!saveConfig(bad));
  }
  assert(EEPROM.writes==writes+150);
  // Changing the duration during a press clears the old timer. A held
  // physical key cannot retrigger until a release and another down.
  kb1.down(32);tick();y(true);want(set(defaults),cfg(defaults));y(false);
  tick(801);y(false);kb1.up(32);tick();kb1.down(32);tick();y(true);
  kb1.up(32);tick(799);y(true);tick();y(false);
}
void mouseDiagnostics(){
  const auto writes=EEPROM.writes;
  Device_t vgn={0x3554,0xF503,"VGN"},other={0x3554,0xFFFF,"Other"},mu;
  USBHIDParser *parser=&hid1,*keyboardParser=&hid2;
  USBHIDInput *m=&mouse1,*keyboard=&kb1;
  const string empty="STICKS3 MOUSE 0 0 0 0 0 0\n";
  want("!MOUSE",empty);
  uint8_t desc[25]={9,4,0,0,1,3,1,1,0,9,33,17,1,0,1,34,52,0,7,5,129,3,8,0,1};
  assert(!parser->claim(&vgn,0,nullptr,0));
  assert(!parser->claim(&vgn,1,desc,1));
  for(unsigned iface:{0,1,3}){
    desc[2]=uint8_t(iface);
    assert(!parser->claim(&vgn,1,desc,sizeof(desc)));
  }
  assert(!parser->claims);
  desc[2]=0;
  assert(keyboardParser->claim(&mu,1,desc,sizeof(desc)));
  assert(keyboard->claim_collection(keyboardParser,&vgn,0x10006)==CLAIM_NO);
  assert(kb1.claims==0);
  assert(keyboard->claim_collection(keyboardParser,&mu,0x10006)==CLAIM_REPORT);
  assert(kb1.claims==1);
  assert(m->claim_collection(keyboardParser,&vgn,0x10002)==CLAIM_NO);
  desc[2]=2;desc[7]=2;
  assert(parser->claim(&vgn,1,desc,sizeof(desc)));
  assert(m->claim_collection(parser,&other,0x10002)==CLAIM_REPORT);m->disconnect_collection(&other);
  assert(m->claim_collection(parser,&mu,0x10002)==CLAIM_REPORT);m->disconnect_collection(&mu);
  assert(m->claim_collection(parser,&vgn,0x10006)==CLAIM_NO);
  const string ids=" 2 3554:F503,2,8,2 0416:7372,0,8,1\n";
  want("!MOUSE","STICKS3 MOUSE 0 0 0 0 0"+ids);
  assert(m->claim_collection(parser,&vgn,0x10002)==CLAIM_REPORT);
  tick();
  want("!MOUSE","STICKS3 MOUSE 1 0 0 0 0"+ids);
  uint8_t data[8]={};
  Transfer_t tr={data,8};
  tr.qtd.token=8u<<16;
  assert(!m->hid_process_in_data(&tr));
  tr.qtd.token=1u<<16;  // 8-byte endpoint, 7-byte packet. No payload interpretation.
  assert(!m->hid_process_in_data(&tr));
  mouse1.move(1,-1,0,1);tick();
  assert(lastPad.rt && hid(engine.right.x)==512 && hid(engine.right.y)==512);
  want("!MOUSE","STICKS3 MOUSE 1 1 1 1 7"+ids);
  assert(lastPad.rt);
  assert(!m->hid_process_in_data(&tr));
  mouse1.move(0,0,0,0);tick();
  assert(!lastPad.rt);
  want("!MOUSE","STICKS3 MOUSE 1 2 1 0 7"+ids);
  assert(m->claim_collection(parser,&vgn,0x10001)==CLAIM_REPORT);
  want("!MOUSE","STICKS3 MOUSE 2 2 1 0 7"+ids);
  m->disconnect_collection(&vgn);
  want("!MOUSE","STICKS3 MOUSE 1 2 1 0 7"+ids);
  m->disconnect_collection(&vgn);
  parser->dev=keyboardParser->dev=nullptr;
  tick();want("!MOUSE",empty);
  assert(!mouse1.available()&&!mouseButtons[0]&&EEPROM.writes==writes);
}
void run(){
  matrix();mixedEdges();legacy();
  memset(EEPROM.bytes+EEPROM.length()-80,0x51,80);
  setup();tick();auto c=defaults;assert(c.v[Window]==1);
  mouseDiagnostics();
  expectConfig(c);
  want("!RAMP","STICKS3 RAMP 1\n");
  want("O","STICKS3 READY OBSERVER\n");want("R","STICKS3 READY OBSERVER\n");
  want("P","STICKS3 READY PLAYER\n");want("r","STICKS3 READY PLAYER\n");
  want("!AXES","STICKS3 AXES 512 512 512 512 0 0 0 0 0 0 0 -1 0 0 0 0\n");
  want("!SAVE","STICKS3 ERR SET_FIRST\n");
  want("!TEST 0 0 0 0 1 0 0 0","STICKS3 TEST 0 -1 0 0 512 499\n");
  want("!TEST 0 26 4 0 0 0 0 0","STICKS3 TEST 0 -1 0 0 512 512\n");
  want("!TEST 0 9 21 15 20 0 0 10","STICKS3 TEST 36 90 0 1 640 256\n");
  want("!TEST 0 29 41 3 40 0 0 40","STICKS3 TEST 176 -1 0 1 512 512\n");
  want("!TEST 1 13 73 31 40 0 0 0","STICKS3 TEST 16777217 -1 0 0 512 512\n");
  want("!MOVE 10 0 8000","STICKS3 MOVE 631 512\n");
  want("!MOVE -10 +0 8000","STICKS3 MOVE 392 512\n");
  want("!MOVE 0 -10 1000","STICKS3 MOVE 512 0\n");
  want("!MOVE -2147483648 0 1","STICKS3 MOVE 0 512\n");
  for(const auto &bad:{"!MOVE -2147483649 0 1","!MOVE 0 2147483648 1","!MOVE 1 2 0","!MOVE 1 2 -8",
      "!MOVE 1 2 4294967296","!TEST 1 0 128 0 0 0 0 0","!SET 5","!SET 0 0 0 0","!TEST 2 0 0 0 0 0 0 0"})
    want(bad,"STICKS3 ERR INPUT\n");
  want("!SET "+string(1000,'A'),"STICKS3 ERR FORMAT\n");
  for(unsigned i=0;i<19;i++){
    Config bad=c;
    if(low.v[i]){bad.v[i]=low.v[i]-1;want(set(bad),"STICKS3 ERR INPUT\n");}
    if(high.v[i]<65535){bad=c;bad.v[i]=high.v[i]+1;want(set(bad),"STICKS3 ERR INPUT\n");}
  }
  for(int mode=0;mode<2;mode++){
    auto bad=c;bad.map[mode][134]=47;
    want(set(bad),"STICKS3 ERR INPUT\n");
  }
  string malformed=set(c);malformed.pop_back();
  want(malformed,"STICKS3 ERR INPUT\n");
  want(set(c)+"0","STICKS3 ERR INPUT\n");
  want(set(c)+"Z","STICKS3 ERR INPUT\n");
  expectConfig(c);
  // No serial TX capacity: the mouse and keyboard must still be serviced.
  Serial.space=0;Serial.buffer="!GET\n";Serial.out.clear();
  kb1.plug(0x0416,0x7372);mouse1.plug(0x3554,0xf503);hub1.connected=true;
  tick();kb1.down(104);tick();assert(lastPad.buttons==256);
  mouse1.move(2,0,0,0);tick();assert(hid(engine.right.x)==703);
  tick();assert(hid(engine.right.x)==512);
  kb1.up(104);tick();assert(!lastPad.buttons && Serial.out.empty());
  Serial.space=3;tick(250);assert(Serial.out==cfg(c));Serial.space=4096;
  want("!AXES","STICKS3 AXES 512 512 512 512 0 0 0 0 0 0 0 -1 0 0 7 0\n");
  USBHIDInput *tr=&travelSource; Device_t mu;
  assert(tr->claim_collection(&hid3,&mu,0xff1b0091u)==CLAIM_INTERFACE);
  tick(210);
  inject(2,2,1);kb1.down(104);tick();
  // Raw travel and Shift are visible on frame one. The reported axis
  // progresses between counts and settles at the original calibrated value.
  assert(travel.raw[0]==1 && lastPad.buttons==256 && (xusb[2]&64));
  assert(engine.left.y<0 && engine.left.y>-1.0f/40);
  tick(7);
  want("!AXES","STICKS3 AXES 512 499 512 512 1 1 1 0 0 0 256 -1 0 0 7 0\n");
  want("!TEST 0 0 0 0 0 40 0 0","STICKS3 TEST 0 -1 0 0 0 512\n");
  assert(hid(engine.left.x)==512 && hid(engine.left.y)==499 && (xusb[2]&64));
  kb1.up(104);tick();inject(2,2,0);tick();
  for(auto gain:{10,50,100,120,500}) {
    c.v[LGain]=c.v[RGain]=gain;
    want(set(c,true),cfg(c));
    expectConfig(c);
    for(int i=0;i<=40;i++){
      inject(2,2,i);tick();
      const float target=std::fmin(1.0f,(float(i)/40.0f)*(gain*0.01f));
      assert(travel.raw[0]==i && engine.left.x==0);
      assert((i ? engine.left.y<0 : engine.left.y==0) && -engine.left.y<=target+1e-6f);
      tick(7);
      int expected=512-int(std::lround(512*std::fmin(1.,i/40.*gain/100.)));
      assert(std::abs(int(hid(engine.left.y))-expected)<=1);
    }
  }
  c=defaults;
  c.v[LGain]=50;c.v[RGain]=50;c.v[LPower]=200;c.v[RPower]=200;c.v[Window]=6;
  want(set(c),cfg(c));
  want("!TEST 0 0 0 0 40 0 0 0","STICKS3 TEST 0 -1 0 0 512 384\n");
  want("!MOVE 10 0 8000","STICKS3 MOVE 519 512\n");
  c=defaults;
  c.map[0][26]=32;c.map[0][4]=44;c.map[0][8]=43;c.map[0][9]=0;c.map[0][10]=41;
  c.map[0][41]=20;c.map[0][30]=42;c.map[0][133]=11;c.map[0][134]=22;
  c.map[0][110]=31;c.map[1][8]=44;c.map[1][129]=33;
  want(set(c,true),cfg(c));expectConfig(c);
  assert(!EEPROM.writes);
  want("!SAVE","STICKS3 SAVED\n");assert(EEPROM.writes==1);
  Config stored=loadConfig();assert(!memcmp(&stored,&c,sizeof(c)));
  for(unsigned i=EEPROM.length()-80;i<EEPROM.length();i++)assert(EEPROM.bytes[i]==0x51);
  want("!SAVE","STICKS3 ERR SET_FIRST\n");
  want(set(c),cfg(c));want("!SAVE","STICKS3 SAVED\n");assert(EEPROM.writes==1);
  want(set(c),cfg(c));Serial.open=false;tick();Serial.open=true;
  want("!SAVE","STICKS3 ERR SET_FIRST\n");
  want("!TEST 0 26 8 0 40 0 0 0","STICKS3 TEST 2147483648 -1 0 0 512 0\n");
  kb1.down(26);kb1.down(9);inject(2,2,40);inject(3,2,10);tick();
  assert(lastPad.buttons==0x80000000u && engine.left.y==0);
  assert(engine.left.x>0 && engine.left.x<=0.25f);
  tick(7);
  assert(lastPad.buttons==0x80000000u && hid(engine.left.y)==512 && hid(engine.left.x)==640);
  kb1.up(26);kb1.up(9);inject(3,2,0);tick();
  kb1.down(231);tick();assert(lastPad.buttons==0x40000000u);kb1.up(231);
  mouse1.move(0,0,1,0);tick();assert(lastPad.buttons==1024);
  tick();assert(!lastPad.buttons);
  mouse1.move(0,0,-1,0);tick();assert(lastPad.buttons==2097152);
  tick();assert(!lastPad.buttons);
  kb1.down(10);tick();kb1.up(10);tick();assert(lastPad.buttons==2);
  kb1.down(41);tick();assert(lastPad.buttons==(2u|524288u));kb1.up(41);tick();
  kb1.down(30);tick();assert(lastPad.buttons==128);kb1.up(30);tick();assert(!lastPad.buttons);
  Serial.incoming='O';tick();kb1.down(8);mouse1.move(0,0,0,2);tick();
  assert(observer && hid(engine.left.x)==1023 && lastPad.lt);
  kb1.up(8);mouse1.move(0,0,0,0);tick();assert(!lastPad.lt);
  Serial.incoming='P';tick();assert(!observer);
  t=4294967;tick();mouse1.move(-2,0,0,0);tick();
  assert(hid(engine.right.x)==321);
  tick();assert(hid(engine.right.x)==512);
  modes();timedThree();durations();
  std::cout<<"PASS action combinations="<<tries<<" protocol transactions="<<cmdCount
           <<" DURATION all 150 steps and EEPROM, default 800 ms, legacy TIMED 1500 ms, tap, hold, retrigger, rollover, overlap, reset"
           <<" legacy EEPROM, MODES, CAPS, invalid bytes, all 39 mixed modes, reset, unplug, two ports, XUSB"
           <<", timing, SET, SAVE, AXES, MOVE, TEST, MOUSE, MI_00, RAMP, settled gains, rollover, no Serial backpressure stalls\n";
}
}
int main(){studioMock::run();return 0;}
