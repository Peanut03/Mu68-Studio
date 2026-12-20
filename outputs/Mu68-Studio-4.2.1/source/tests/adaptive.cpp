#include <cassert>
#include <cstdio>
#include "Mu68VgnStudio/StickEngine.h"
using namespace sticks;
int main(){
 Config c=defaults;c.v[FullSpeed10]=247;c.v[RGain]=101;c.map[0][0]=2;
 Engine e;assert(e.configure(c));
 for(int i=0;i<16;i++){e.step({},i%2?0:1,0,1000);printf("%.2f ",100*e.right.x);}
 puts("");assert(e.right.x>.05&&e.right.x<.07);
 e.step({},-1,0,1000);assert(e.right.x<0);
 for(int i=0;i<3;i++)e.step({},0,0,1000);
 assert(!e.right.x);e.clear();
 e.step({},1,0,1000);assert(e.right.x==0);
 for(int i=0;i<7;i++)e.step({},0,0,1000);
 e.step({},1,0,1000);assert(e.right.x>0&&e.right.x<.04);
 e.step({},100,0,1000);assert(e.right.x>.9999f);
 e.step({},-100,0,1000);assert(e.right.x<-.9999f);
 e.step({},1,0,50000);assert(!e.right.x);
 for(unsigned n=1;n<=8;n++)for(unsigned stop=1;stop<=8;stop++)for(unsigned gate=1;gate<=4;gate++){
  c.map[0][1]=n;c.map[0][2]=stop;c.map[0][3]=gate;assert(e.configure(c));
  for(int t=1;t<=1000;t++){e.step({},(t%101)-50,(t%73)-36,1000+t%800);assert(norm(e.right)<=1.00001f);}
  for(unsigned t=0;t<stop;t++)e.step({},0,0,1000);
  assert(norm(e.right)==0);
 }
 puts("PASS adaptive 256 settings, noise, slow, reversal, stop, saturation");
}