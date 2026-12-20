#define main original_protocol_main
#include "protocol.cpp"
#undef main
using namespace sticks;
using namespace studioMock;
int main(){
 for(unsigned a=0;a<=300;a++){
  float prev=0;
  for(int i=0;i<=1000;i++){
   float r=i*.001f;auto v=compensate({-.6f*r,.8f*r},a);
   float m=norm(v);
   assert(fabs(m-(i?r+.001f*a*(1-r):0))<.000002f);
   assert(m>=prev&&fabs(.8f*v.x+.6f*v.y)<.000002f);prev=m;
  }
 }
 for(int mode=0;mode<6;mode++){
  Config c=defaults;c.map[0][0]=mode;c.map[1][0]=39;c.map[1][1]=5;c.map[1][2]=15;c.map[1][3]=25;
  Engine e,base;assert(e.configure(c)&&base.configure(c));e.anti={50,130};
  for(int i=0;i<200;i++){
   int dx=i<40?2:i<60?-4:0;
   e.step({.12f,-.16f},dx,dx,1000,i==65);base.step({.12f,-.16f},dx,dx,1000,i==65);
   Vec r=compensate(base.right,130);
   assert(fabs(r.x-e.right.x)<.000002&&fabs(r.y-e.right.y)<.000002);
   assert(fabs(norm(e.left)-.24f)<.000001f);
  }
  assert(norm(e.right)==0);
 }
 setup();tick();
 want("!ANTI","STICKS3 ANTI 1\n");
 want(set(defaults)+" A301,0","STICKS3 ERR INPUT\n");
 want(set(defaults)+" A1,9x","STICKS3 ERR INPUT\n");
 want(set(defaults)+" A0,-1","STICKS3 ERR INPUT\n");
 string params=cfg(defaults);params.pop_back();params+=" A50,300\n";
 want(set(defaults)+" A50,300",params);want("!GET",params);
 assert(!EEPROM.writes);
 want("!SAVE","STICKS3 SAVED\n");setup();tick();want("!GET",params);
 assert(loadAnti().left==50&&loadAnti().right==300);
 want(set(defaults),cfg(defaults));want("!SAVE","STICKS3 SAVED\n");
 setup();tick();expectConfig(defaults);
 assert(!loadAnti().left&&!loadAnti().right);
 std::cout<<"PASS anti: 301301 samples, six modes + custom, persistence, legacy, invalid bounds\n";
}
