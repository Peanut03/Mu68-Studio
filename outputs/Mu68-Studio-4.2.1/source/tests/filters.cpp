#include <cassert>
#include <cstdio>
#include "Mu68VgnStudio/StickEngine.h"
using namespace sticks;
int main(){
 Config c=defaults;Engine e;
 c.v[FullSpeed10]=247;c.v[RGain]=101;
 for(int mode=2;mode<=5;mode++)for(int t=1;t<=8;t++)for(int stop=1;stop<=8;stop++)for(int gate=1;gate<=4;gate++){
  auto m=c.map[0];m[0]=mode;m[1]=t;m[2]=stop;m[3]=gate;
  assert(e.configure(c));e.step({},1,0,1000);
  if(mode!=5&&gate>1)assert(!e.right.x);
  e.clear(); // isolate diagonal tracking from the preceding horizontal impulse
  for(int i=0;i<10;i++){e.step({},5,5,1000);if(!(e.right.x>0&&fabs(e.right.x-e.right.y)<.00001)){printf("failure %d %d %d %d %d %f %f\n",mode,t,stop,gate,i,e.right.x,e.right.y);return 1;}}
  e.step({},-5,0,1000);assert(e.right.x<0);
  for(int i=0;i<stop;i++)e.step({},0,0,1000);
  assert(!e.right.x&&!e.right.y);
 }
 auto q=c.map[1];q[0]=39;q[1]=8;q[2]=19;q[3]=31;
 assert(e.configure(c));float prev=0;
 for(int x=0;x<100;x++){e.step({},x,x,10000);assert(e.right.x+.00001>=prev&&norm(e.right)<1.0001);prev=e.right.x;}
 q[2]=2;assert(!e.configure(c));puts("PASS 1024 filter combinations and radial curve");
}
