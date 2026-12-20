#include "Mu68VgnStudio/PadMapping.h"
#include "XInputReport.h"
#include <cassert>
#include <initializer_list>
#include <iostream>
using namespace sticks;

constexpr int C=6,Ctrl=103,Space=44,Other=8,RightCtrl=107;
constexpr unsigned A=1,B=2,X=4;
static unsigned reports=0;
struct Fixture {
  Config config=defaults;
  Mapper mapper;
  bool watch=false;
  void frame(std::initializer_list<int> keys, unsigned expected, bool reset=false) {
    bool key[128]={};
    for(int n:keys)key[n]=true;
    auto p=mapper.read(config,watch,key,0,0,{},reset,reports++);
    uint8_t report[20]={};
    compat::encode(report,p.buttons,p.hat,p.lt,p.rt,0,0,0,0);
    assert(p.buttons==expected && report[3]==(expected<<4));
  }
};

int main(){
  // Each frame is a physical snapshot. Only manual Space transitions can create A.
  Mapper m;bool keys[128]={};
  auto read=[&](unsigned t){return m.read(defaults,false,keys,0,0,{},false,t).buttons;};
  keys[6]=true;assert(read(0)==2);keys[6]=false;keys[104]=true;assert(read(1)==256);
  keys[6]=true;assert(read(2)==258);keys[6]=keys[104]=false;keys[44]=true;
  assert(read(10)==3&&read(41)==3&&read(42)==1);
  keys[103]=true;keys[104]=true;assert(read(43)==259);
  Engine e;e.configure(defaults);e.step({},1,-1,1000);assert(norm(e.right)==0);
  e.step({},-1,1,1000);assert(norm(e.right)==0);
  e.step({},1,0,1000);e.step({},1,0,1000);assert(e.right.x>0);
  Config p=defaults;p.map[0][0]=1;assert(e.configure(p));
  e.step({},158,0,1000);assert(e.right.x>.49&&e.right.x<.51);
  float start=e.right.x;for(int i=0;i<100;i++)e.step({},0,0,1000);
  assert(e.right.x==start);e.step({},0,0,1000,true);
  for(int i=1;i<120;i++){float v=e.right.x;e.step({},0,0,1000);assert(v>=e.right.x);}
  assert(norm(e.right)==0);e.step({},400,400,1000);assert(norm(e.right)>.999f);
  e.clear();assert(norm(e.right)==0);
  {
   Config c=defaults;Mapper ads;bool k[128]={};
   auto run=[&](int mouse){return ads.read(c,false,k,mouse,0,{});};
   for(int source:{9,21,16,43,12,20,29,30,31,32,34,35,36,37,38,25}){
     assert(run(2).lt);assert(run(0).lt);
     k[source]=true;auto v=run(0);assert(!v.lt);k[source]=false;assert(!run(0).lt);
   }
   for(int mask:{8,16}){assert(run(2).lt);run(0);assert(!run(mask).lt);assert(!run(0).lt);}
   assert(run(2).lt);k[9]=true;assert(!run(2).lt);assert(!run(0).lt);
   assert(run(2).lt);run(0);k[21]=true;assert(!run(0).lt);
   k[9]=k[21]=false;run(0);assert(run(2).lt);assert(run(5).lt);
   k[44]=k[103]=k[104]=true;assert(run(0).lt);
   assert(!ads.read(c,false,k,0,0,{},true).lt);
   c.map[1][129]=40;c.map[1][21]=3;
   ads.read(c,true,k,0,0,{});assert(ads.read(c,true,k,2,0,{}).lt);
   k[21]=true;assert(ads.read(c,true,k,0,0,{}).lt);
   std::cout<<"PASS ADS keyboard/mouse, shares, holds, observer, resets\n";
  }
  Fixture f;
  f.frame({C},B);f.frame({C},B);f.frame({},B);f.frame({C},0);f.frame({},0);
  f.frame({C},B);f.frame({},B);f.frame({Ctrl},B);f.frame({},0);
  f.frame({C},B);f.frame({},B);f.frame({Space},A|B);f.frame({Space},A|B);f.frame({},0);
  f.frame({C,Space},A);f.frame({C},0);f.frame({},0);
  f.frame({C},B);f.frame({C,Ctrl},B);f.frame({C},0);f.frame({},0);
  f.frame({C},B);f.frame({},B);f.frame({Ctrl},B);
  for(int i=0;i<32;i++){
    f.frame({Ctrl,Space},A|B);f.frame({Ctrl,Space},A|B);f.frame({Ctrl},B);
  }
  f.frame({Ctrl,C,Space},A|B);f.frame({Ctrl,C},B);f.frame({Ctrl},B);f.frame({},0);
  f.frame({Ctrl,Space},A|B);f.frame({Space},A);f.frame({},0);
  f.frame({Space},A);f.frame({Space,C},A|B);f.frame({},B);
  f.frame({Space},A|B);f.frame({},0);
  // No global B release. Another hold or a toggle started by a different key survives.
  f.config.map[0][Other]=2;
  f.frame({C},B);f.frame({Other},B);f.frame({Other,Space},A|B);f.frame({Other},B);f.frame({},0);
  f.config.map[0][Other]=41;
  f.frame({Other},B);f.frame({},B);f.frame({Ctrl,Space},A|B);f.frame({},B);
  f.frame({Other},0);f.frame({},0);
  f.config.map[0][RightCtrl]=2;
  f.frame({C},B);f.frame({RightCtrl},B);f.frame({},B);
  f.config.map[0][Ctrl]=3; f.config.map[0][Space]=3;
  f.frame({Ctrl},B|X);f.frame({Space},B|X);f.frame({},B);f.frame({},0,true);
  f.config=defaults;
  f.config.map[0][C]=2;f.frame({C,Space},A|B);f.frame({},0);
  f.config=defaults;
  f.config.map[1][C]=41;f.config.map[1][Ctrl]=2;f.config.map[1][Space]=1;
  f.frame({C},B);f.watch=true;f.frame({},0);f.frame({C},B);f.frame({},B);
  f.frame({Ctrl,Space},A|B);f.frame({},B);f.watch=false;f.frame({},0);
  f.frame({C},B);f.frame({C},0,true);f.frame({C},0);f.frame({},0);
  // All 32,768 possible five-frame sequences for the three default keys.
  for(unsigned sequence=0;sequence<(1u<<15);sequence++){
    Fixture g;
    bool latched=false,bridge=false;
    unsigned last=0;
    for(unsigned t=0;t<5;t++){
      const unsigned down=(sequence>>(t*3))&7;
      const bool c=down&1, ctrl=down&2, space=down&4;
      if(!space||ctrl||(c&&!(last&1)))bridge=false;
      else if(!(last&4)&&latched)bridge=true;
      if(ctrl || (space && !(last&4)))latched=false;
      else if(c && !(last&1))latched=!latched;
      g.frame({c?C:0,ctrl?Ctrl:0,space?Space:0},(space?A:0)|(ctrl||latched||bridge?B:0));
      last=down;
    }
  }
  std::cout<<"PASS crouch: 32768 sequences, "<<reports<<" mapper + XInput reports, 32 manual jumps, observer/remaps/reset\n";
}
