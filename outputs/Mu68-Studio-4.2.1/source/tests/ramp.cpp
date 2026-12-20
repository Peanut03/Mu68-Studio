// Host-side test only. EEPROM and the serial interface are RAM doubles.
#define XPAD_EP 1
#define bit(n) (1UL << (n))
#include "../Mu68VgnStudio/Mu68VgnStudio.ino"
#include <iostream>
#include <sstream>
#include <algorithm>
void studioUSBInfo(char *out,size_t cap){snprintf(out,cap,"STICKS3 USB 0 0\n");}
extern "C" void xpad_send(const uint8_t *){}
static std::string run(const std::string& s){
 Serial.out.clear();Serial.buffer=s+"\n";
 for(unsigned j=0;j<25;j++){t++;loop();}
 assert(Serial.buffer.empty());
 return Serial.out;
}
static void rampStorage(){
 using namespace sticks;
 setup();
 const auto cfg=run("!GET");
 const auto tail=cfg.substr(11,cfg.size()-12);
 assert(!EEPROM.writes && loadRamp()==1 && run("!RAMP")=="STICKS3 RAMP 1\n");
 for(int mode:{2,0,1}){
  const auto cmd="!SETX "+std::to_string(mode)+tail;
  const auto modeReply="STICKS3 RAMP "+std::to_string(mode)+"\n";
  const unsigned writes=EEPROM.writes;
  assert(run(cmd)==cfg && run("!RAMP")==modeReply);
  assert(run("!GET")==cfg && EEPROM.writes==writes);
  auto trace=run("!RAMPTEST");
  std::istringstream input(trace.substr(std::string("STICKS3 RAMPTEST ").size()));
  unsigned n[32];
  for(auto &v:n){input>>v;assert(input && v<=32767);}
  assert(!n[0]&&!n[31]&&n[8]==819&&n[17]==16384);
  if(mode)assert(n[1]>0 && n[1]<n[8] && n[18]<n[17] && n[18]>n[25]);
  else assert(n[1]==819 && n[18]==n[25]);
  assert(!engine.left.x && !engine.left.y && !engine.right.x && !lastPad.buttons);
  assert(run("!SAVE")=="STICKS3 SAVED\n");
  assert(run("!SAVE")=="STICKS3 ERR SET_FIRST\n");
  unsigned saved=EEPROM.writes;
  assert(saved>writes && loadRamp()==mode);
  assert(run(cmd)==cfg && run("!SAVE")=="STICKS3 SAVED\n" && EEPROM.writes==saved);
  assert(run("!SETX "+std::to_string((mode+1)%3)+tail)==cfg);
  assert(loadRamp()==mode && EEPROM.writes==saved);
  Serial.open=false;t++;loop();Serial.open=true;setup();
  assert(run("!GET")==cfg && run("!RAMP")==modeReply && EEPROM.writes==saved);
  assert(run("!SET"+tail)==cfg && run("!RAMP")==modeReply);
  for(std::string bad:{"3","-1","1a","2 0"}){
   assert(run("!SETX "+bad+tail)=="STICKS3 ERR INPUT\n");
   assert(run("!SAVE")=="STICKS3 ERR SET_FIRST\n");
   assert(run("!RAMP")==modeReply && run("!GET")==cfg && EEPROM.writes==saved);
  }
 }
}
int main(){
 using namespace sticks;
 rampStorage();
 for(unsigned mode=0;mode<=2;mode++){
  for(unsigned peak=2;peak<=255;peak++){
   KeyRamp k;
   for(int dir:{1,-1})for(int j=0;j<=int(peak);j++){
    const int raw=dir>0?j:int(peak)-j;
    const float goal=float(raw)/float(peak);
    for(int n=0;n<8;n++){
      const float prev=k.out;
      float next=k.step(raw,peak,1000,mode);
      if(!raw){assert(next==0);continue;}
      assert(next>=std::min(prev,goal)-1e-7f&&next<=std::max(prev,goal)+1e-7f);
      if(!mode || n==7 || (mode==1&&n>=3))assert(next==goal);
    }
   }
  }
  KeyRamp k;
  for(unsigned j=1;j<=50000;j++){
    unsigned raw=(j*239u^(j>>3))%47;
    float last=k.out;
    float p=k.step(raw,40,850+j%700,mode);
    const float target=std::min(1.0f,raw/40.0f);
    assert(p>=0&&p<=1 && p<=std::max(last,target)+1e-7 && p>=std::min(last,target)-1e-7);
    if(!raw)assert(!p);
  }
 }
 // Same last speed and previous interval, different acceleration histories.
 for(int dir:{1,-1}){
  KeyRamp accelerating,decelerating;
  for(int i=0;i<8;i++){
   accelerating.step(20-dir,40,1000,1);
   decelerating.step(20-5*dir,40,1000,1);
  }
  const auto rising=accelerating.step(20,40,1000,1);
  const auto falling=decelerating.step(20,40,1000,1);
  assert(rising!=falling);
  accelerating.step(20+dir,40,1000,1);
  decelerating.step(20+dir,40,1000,1);
  assert(accelerating.duration<decelerating.duration);
 }
 KeyRamp slow,fast;
 for(int i=0;i<10;i++)slow.step(10,40,1000,1);
 slow.step(11,40,1000,1);fast.step(40,40,1000,1);
 assert(slow.duration>=3000&&slow.duration<=4000&&fast.duration>=1000&&fast.duration<=2000);
 std::cout<<"PASS ramp: 3 modes, press/return peaks 2..255, 150000 irregular frames, acceleration both ways, isolation, legacy profile and EEPROM; slow = "<<slow.duration<<" us, fast = "<<fast.duration<<" us\n";
}
