// Same test doubles as protocol.cpp; drive the host callbacks up to XInput.
#define XPAD_EP 1
#define bit(n) (1UL << (n))
#include "../Mu68VgnStudio/Mu68VgnStudio.ino"
#include <initializer_list>
static uint8_t xusb[20];
void studioUSBInfo(char *out,size_t cap){snprintf(out,cap,"STICKS3 USB 0 0\n");}
extern "C" void xpad_send(const uint8_t *p){memcpy(xusb,p,sizeof(xusb));}
static void tick(unsigned step=1){while(step--){++t;loop();}}
static void inject(unsigned i,uint8_t value){
  const unsigned code=sticks::defaults.v[sticks::PosW+i];
  uint8_t report[64]={1,33,0,0,0,3,0,uint8_t(code>>8),uint8_t(code),value};
  Transfer_t tr={report};
  static_cast<USBHIDInput*>(&travelSource)->hid_process_in_data(&tr);
}
static void shift(bool down){
  // Model a missing raw edge by feeding the actual modifier instead of down()/up().
  static_cast<KeyboardController*>(&kb1)->hid_input_data(0x700e1,down);
}
static bool centered(){
  return sticks::hid(engine.left.x)==512 && sticks::hid(engine.left.y)==512 &&
    !(xusb[6]|xusb[7]|xusb[8]|xusb[9]);
}
static int axis(unsigned offset){
  const int bits=xusb[offset]+256*xusb[offset+1];
  return bits>=32768?bits-65536:bits;
}
// Read the signed XInput packet on the intended axis, not the 10-bit monitor.
static int extent(unsigned i){
  assert(xusb[0]==0 && xusb[1]==20);
  assert(axis(i%2?8:6)==0);
  return axis(i%2?6:8)*((i==1||i==2)?-1:1);
}
static int endpoint(unsigned i,int depth){
  return (((i==1||i==2)?32768:32767)*depth+20)/40;
}
static void checkSegment(unsigned i,int depth){
  int last=extent(i);
  const int goal=endpoint(i,depth);
  const bool rising=goal>last;
  for(int ms=0;ms<8;ms++){
    // Repeat the same report on alternate frames, otherwise let the sensor idle.
    if(ms%2==0)inject(i,depth);
    tick();assert(travel.raw[i]==depth);
    const int now=extent(i);
    assert(rising ? last<=now && now<=goal : goal<=now && now<=last);
    if(!ms && last!=goal)assert(now!=last && now!=goal);
    last=now;
  }
  assert(last==goal);
}
static void checkFastChanges(){
  // Equal opposing keys cancel throughout. Lifting one reveals the full
  // contribution of the other, with no second round of smoothing on the sum.
  inject(1,20);inject(3,20);
  for(int i=0;i<8;i++){tick();assert(centered());}
  inject(1,0);tick();assert(extent(3)==endpoint(3,20));
  inject(1,20);tick();assert(extent(3)>0 && extent(3)<endpoint(3,20));
  tick(7);assert(centered());
  inject(3,0);tick();assert(extent(1)==endpoint(1,20));
  inject(1,0);tick();assert(centered());

  // An interrupted return must change direction with the next sample.
  inject(0,40);tick(8);assert(extent(0)==32767);
  inject(0,10);tick();const int partial=extent(0);
  assert(partial>endpoint(0,10) && partial<32767);
  inject(0,40);tick();assert(extent(0)>partial);
  inject(0,0);tick();assert(centered());

  // A zero observed between two 1 ms outputs must clear velocity, even when
  // followed immediately by another press before the next USB packet.
  inject(0,40);tick(8);assert(extent(0)==32767);
  inject(0,0);loop();assert(travel.raw[0]==0 && extent(0)==32767);
  inject(0,1);tick();assert(extent(0)>0 && extent(0)<endpoint(0,1));
  inject(0,0);tick();assert(centered());

  inject(0,25);tick();kb1.down(41);tick();assert(lastPad.menuReset && centered());
  inject(0,0);kb1.up(41);tick();assert(centered());
  inject(0,25);tick();Serial.incoming='R';tick();assert(!travel.raw[0] && centered());
  inject(3,20);tick();Serial.incoming='O';tick();assert(observer && centered());
  inject(3,30);tick(8);assert(travel.raw[3]==30 && centered());
  Serial.incoming='P';tick();tick(8);assert(!observer && !travel.raw[3] && centered());

  // micros() rolls over between the first and second samples of this ramp.
  t=4294965u;tick();checkSegment(0,1);
  inject(0,0);tick();assert(centered());
}
int main(){
  setup();tick();
  Device_t mu,other;
  USBHIDInput *tr=&travelSource,*kb=&kb1;
  hid1.number=1;hid1.protocol=1;
  assert(kb->claim_collection(&hid1,&mu,0x10006)==CLAIM_REPORT);
  kb1.mydevice=&mu;
  kb1.plug(0x0416,0x7372);
  assert(tr->claim_collection(&hid3,&mu,0xff1b0091u)==CLAIM_INTERFACE);
  tick();tick(220);inject(0,0);tick();
  const unsigned ids[]={26,4,22,7};
  for(unsigned i=0;i<4;i++){
    for(unsigned n=0;n<=40;n++){
      checkSegment(i,n);
      tick(10000);assert(travel.raw[i]==n && extent(i)==endpoint(i,n) && centered()==(n==0));
    }
    for(unsigned n:{1u,5u,12u,40u})for(unsigned order=0;order<3;order++){
      kb1.down(ids[i]);shift(true);inject(i,40);tick();tick(180000);
      assert(travel.raw[i]==40 && (xusb[2]&64) && !centered());
      if(order==0){shift(false);tick();assert(!(xusb[2]&64)&&!centered());}
      inject(i,n);kb1.up(ids[i]);
      if(order==1)shift(false);
      tick(47);assert(travel.raw[i]==n && !centered());
      if(order==2){assert(xusb[2]&64);shift(false);}
      tick();assert(centered()&&travel.raw[i]==0&&!(xusb[2]&64));
    }
    // Slow release refreshes the guard. Delayed zero takes effect immediately.
    kb1.down(ids[i]);inject(i,40);kb1.up(ids[i]);
    for(int n=39;n>0;n--){tick(28);checkSegment(i,n);}
    tick(35);inject(i,0);tick();assert(travel.raw[i]==0);
    assert(centered());
    tick(MuRelease::tailMs);inject(i,1);tick(5000);assert(travel.raw[i]==1);
    kb1.down(ids[i]);inject(i,35);kb1.up(ids[i]);tick(12);
    inject(i,30);inject(i,12);inject(i,13);tick(500);assert(travel.raw[i]==13);
    kb1.down(ids[i]);kb1.up(ids[i]);tick(30);kb1.down(ids[i]);tick(6000);
    assert(travel.raw[i]==13);
    // An isolated 0->1 is a shallow hold. A delayed 0->1 immediately after
    // release also approaches 2.5%, then expires only if it stays quiet.
    kb1.up(ids[i]);inject(i,0);inject(i,1);tick(47);assert(travel.raw[i]==1);
    tick();assert(centered());
    tick(MuRelease::tailMs);inject(i,1);tick(80);assert(travel.raw[i]==1);
    // A second keyboard cannot clear this sensor.
    travelSource.digital(&other,i,true);travelSource.digital(&other,i,false);
    tick(100);assert(travel.raw[i]==1);
    t=UINT32_MAX-14;kb1.down(ids[i]);kb1.up(ids[i]);tick(47);
    assert(travel.raw[i]==1);tick();assert(!travel.raw[i]&&centered());
  }
  kb1.down(26);kb1.down(4);shift(true);inject(0,20);inject(1,1);tick();
  kb1.up(4);tick(50);assert(travel.raw[0]==20 && !travel.raw[1] && (xusb[2]&64));
  // A real Shift=0 usage clears the pending key even without a base driver callback.
  shift(false);tick();assert(!(xusb[2]&64)&&travel.raw[0]==20);
  kb1.up(26);inject(0,0);tick();assert(centered());
  kb1.down(104);tick();assert(xusb[2]&64);shift(false);tick();assert(!(xusb[2]&64));
  char status[128];sticks::keysReply(status,sizeof(status));
  assert(!strcmp(status,"STICKS3 KEYS 0 0 14 15 14 14\n"));
  checkFastChanges();
  kb1.down(4);inject(1,1);tick();kb1.up(4);tick(12);
  tr->disconnect_collection(&mu);kb->disconnect_collection(&mu);tick();tick(100);
  assert(centered() && !lastPad.buttons && !travel.online && !EEPROM.writes);
  printf("PASS Mu68 XInput ramps, 164 levels and holds, 48 missing zeros with Shift in 3 orders, reversal, subframe re-press, slow return, opposite cancellation, reset, observer, rollover, disconnect, !KEYS\n");
}
