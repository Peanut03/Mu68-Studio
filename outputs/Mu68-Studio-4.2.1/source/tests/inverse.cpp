#define main original_protocol_main
#include "protocol.cpp"
#undef main
using namespace sticks;
using namespace studioMock;
int main(){
 Config c=defaults;auto q=c.map[1];q[0]=38;
 int triples=0;
 for(int a=1;a<38;a++)for(int b=a+1;b<39;b++)for(int z=b+1;z<40;z++){
  q[1]=a;q[2]=b;q[3]=z;assert(valid(c));triples++;
  for(int i=0;i<=100;i++){
   int k=i/25;float t=(i%25)*.04f;
   float r=i==100?1:((k?q[k]:0)*(1-t)+(k==3?40:q[k+1])*t)*.025f;
   Vec v=inverseResponse({r*.6f,-r*.8f},q);
   assert(fabs(v.x-.006f*i)<.00001&&fabs(v.y+.008f*i)<.00001);
  }
 }
 q[1]=q[2];assert(!valid(c));
 q[1]=6;q[2]=15;q[3]=26;c.map[0][0]=6;c.map[0][3]=1;
 assert(fabs(inverseResponse({.15f,0},q).x-.25f)<.00001);
 for(int rc=0;rc<=40;rc++)for(int stop=1;stop<=8;stop++)for(int gate=1;gate<=4;gate++){
  c.map[0][1]=rc;c.map[0][2]=stop;c.map[0][3]=gate;
  Engine e;assert(e.configure(c));e.step({},0,0,1000);assert(!norm(e.right));
  e.step({},4,0,1000);auto start=e.right.x;
  assert(start>0&&start<=1);
  float ref=inverseResponse(motion(4,0,1000,c),q).x;
  assert(rc==20?fabs(start-ref)<.00001:rc<20?start>ref:start<ref);
  for(int i=0;i<200;i++)e.step({},4,0,1000);
  assert(fabs(e.right.x-ref)<.00001);
  e.step({},-4,0,1000);assert(e.right.x<0&&e.right.y==0);
  for(int i=0;i<stop;i++){e.step({},0,0,1000);assert(e.right.x<=0);if(rc<=20)assert(!norm(e.right));}
  assert(!norm(e.right));e.step({},7,7,1000);assert(fabs(e.right.x-e.right.y)<.00001&&norm(e.right)<=1.00001);
  e.step({},1,1,40001);assert(!norm(e.right));
 }
 c.map[0][1]=41;assert(!valid(c));c.map[0][1]=18;
 setup();tick();want("!INVERSE","STICKS3 INVERSE 1\n");want("!SIGNEDRC","STICKS3 SIGNEDRC 1\n");
 want(set(c),cfg(c));want("!SAVE","STICKS3 SAVED\n");assert(cmd("!RCTEST").find("STICKS3 RCTEST 512 ")==0);setup();tick();expectConfig(c);
 std::cout<<"PASS inverse "<<triples<<" strict curves x 101 points; 1312 RC settings, reversal, neutral and EEPROM\n";
}
