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


void tick(int n=1){while(n--){t++;loop();}}
int main(){
 setup();tick(2);
 Device_t device{0x1234,0x4321,"Example"};
 kb1.mydevice=&device;kb1.plug(0x1234,0x4321);tick(2);
 kb1.down(26);tick();assert(engine.left.y==-1);
 kb1.up(26);tick();assert(!engine.left.y);
 kb1.down(44);tick();assert(lastPad.buttons&1);
 kb1.up(44);tick();assert(!lastPad.buttons);
 USBHIDInput *mouse=&mouse1;hid1.number=0;
 assert(mouse->claim_collection(&hid1,&device,0x10002)==CLAIM_REPORT);
 tick(3);mouse1.move(-8,4,0,1);tick();assert(engine.right.x<0&&engine.right.y>0&&lastPad.rt);
 mouse->disconnect_collection(&device);tick();assert(!engine.right.x&&!lastPad.rt);
 InputRule r{{0x1234,0x4321,2,0xff01,1,9,1,2,0,0,1000,1,3,5,7,60,64,0,40,20}};
 assert(r.valid());passive.install(r);
 kb1.down(4);tick(20);assert(fabs(engine.left.x+.5)<.001);
 kb1.up(4);tick(11);assert(engine.left.x==0);
 assert(passive.claim_collection(&hid1,&device,0xff010001)==CLAIM_NO);
 assert(passive.claim_collection(&hid2,&device,0xff010001)==CLAIM_INTERFACE);
 uint8_t buf[64]={1,244,1,0,0,0,0,232,3};Transfer_t tr{buf,9};
 tr.length=8;passive.hid_process_in_data(&tr);tick();assert(!imported);
 tr.length=9;passive.hid_process_in_data(&tr);tick();
 assert(imported&&travel.raw[0]==20&&travel.raw[3]==40&&engine.left.y<0&&engine.left.x>0);
 tick(65);assert(!imported&&!engine.left.x&&!engine.left.y);
 passive.disconnect_collection(&device);
 r.v[5]=4;r.v[8]=1;r.v[16]=1;r.v[17]=2;passive.install(r);
 assert(passive.claim_collection(&hid2,&device,0xff010001)==CLAIM_INTERFACE);
 buf[1]=3;buf[2]=1;buf[3]=244;tr.length=4;passive.hid_process_in_data(&tr);tick();
 assert(travel.raw[1]==20&&engine.left.x==-.5f);
 assert(!EEPROM.writes);assert(storeRule(r));InputRule v=loadRule();assert(!memcmp(&r,&v,sizeof(v)));
 r.v[16]=2;assert(!r.valid()&&!storeRule(r));
 char out[768];assert(studioInput("!RULESET 1 2 3",out,sizeof(out))&&strstr(out,"ERR"));
 puts("PASS generic HID keys, relative mouse, digital ramps, passive frame/keyed import, timeout, validation, EEPROM");
}
