#define XPAD_EP 1
#define bit(n) (1UL << (n))
#include "../Mu68VgnStudio/Mu68VgnStudio.ino"
#include <initializer_list>
void studioUSBInfo(char *out,size_t cap){snprintf(out,cap,"STICKS3 USB 0 0\n");}
static uint8_t xusb[20];
extern "C" void xpad_send(const uint8_t *p){memcpy(xusb,p,sizeof(xusb));}
static int leftX(){return int16_t(uint16_t(xusb[6])|(uint16_t(xusb[7])<<8));}
static void tick(unsigned n=1){while(n--){++t;loop();}}
static USBHIDInput *tr=&travelSource;
static void frame(unsigned kind,unsigned len,unsigned raw=0){
  uint8_t data[64]={1,33,0,0,0,uint8_t(kind),0,3,2,uint8_t(raw)};
  Transfer_t xfer={data};
  xfer.qtd.token=(64-len)<<16;
  tr->hid_process_in_data(&xfer);
}
static void testTail(uint32_t start){
  MuRelease g;
  // No digital press and no reversal => no timeout, even at one count.
  g.sample(0,1,start);assert(!g.pending()&&!g.recover(start+90000));
  g.sample(1,0,start+90001);g.sample(0,1,start+90002);
  assert(!g.pending()&&!g.recover(start+120000));
  // Genuine analog-only return to 1 without a corresponding digital pair.
  g.sample(1,19,start);g.sample(19,1,start+1);assert(g.pending());
  for(unsigned n=2;n<49;n++){g.sample(1,1,start+n);assert(!g.recover(start+n));}
  assert(g.recover(start+49));assert(!g.recover(start+50));
  // The same late 1 can appear after recovery, or after a zero-before-key-up.
  g.sample(0,1,start+60);assert(g.recover(start+108));
  g.digital(true,0,start+130);g.sample(0,40,start+131);g.sample(40,0,start+132);
  g.digital(false,0,start+133);g.sample(0,1,start+155);
  assert(!g.recover(start+154)&&!g.recover(start+202)&&g.recover(start+203));
  // New rising travel and real re-press cancel the residual path.
  g.sample(0,1,start+220);assert(g.pending());g.sample(1,2,start+221);assert(!g.recover(start+1000));
  g.sample(2,1,start+1001);assert(g.pending());g.digital(true,1,start+1002);
  assert(!g.recover(start+10000));g.reset(true);g.sample(20,1,start+10001);
  assert(!g.pending());g.digital(false,1,start+10002);assert(g.recover(start+10050));
  g.sample(0,1,start+10171);assert(!g.recover(start+11000));
  g.digital(true,1,start+11001);g.digital(false,40,start+11002);
  g.sample(40,12,start+11003);g.sample(12,13,start+11004);g.sample(13,1,start+11005);
  assert(g.recover(start+11053));
  g.reset();g.sample(0,1,start+11054);assert(!g.recover(start+12000));
}
int main(){
  setup();tick();
  Device_t mu,wrong={0x416,0x7372,"Other"};
  assert(tr->claim_collection(&hid3,&wrong,0xff1b0091u)==CLAIM_NO);
  kb1.mydevice=&mu;kb1.plug(0x0416,0x7372);mouse1.plug(0x3554,0xf503);tick(2);
  for(unsigned pass=0;pass<40;pass++){
    t=UINT32_MAX-pass*115;
    unsigned baseline=hid3.sent;
    hid3.outBytes=pass%2?0:64;hid3.failures=3;
    assert(tr->claim_collection(&hid3,&mu,0xff1b0091u)==CLAIM_INTERFACE);
    travelSource.poll(t-1,engine.config(),travel);
    tick(199);assert(hid3.sent==baseline&&!travel.online);
    tick();assert(hid3.sent==baseline+1);
    tick(500);assert(hid3.sent==baseline+3&&!travel.online);
    frame(1,64);tick();assert(!travel.online); // failed sends cannot accept old ack
    tick(249);assert(hid3.sent==baseline+4);
    frame(1,5);frame(3,9,1);tick();assert(!travel.online);
    tick(1699);assert(hid3.sent==baseline+6);
    tick(3999);assert(hid3.sent==baseline+6);
    tick();assert(hid3.sent==baseline+7); // low frequency retries
    if(pass%2){
      frame(1,6);tick();assert(travel.online && leftX()==0);
      frame(3,64,1);
    }else frame(3,10,1); // A valid first data report also counts as ACK.
    tick();assert(travel.online && travel.raw[1]==1 && leftX()<0 && leftX()>-819);
    frame(3,64,1);tick(7); // Duplicate reports must not restart smoothing.
    assert(travel.raw[1]==1 && sticks::hid(engine.left.x)==499 && leftX()==-819);
    tick(5000);assert(hid3.sent==baseline+7 && travel.raw[1]==1);
    kb1.down(4);frame(3,64,32);tick();
    assert(leftX()<-819);
    mouse1.connected=false;tick();assert(leftX()==0);
    mouse1.plug(0x3554,0xf503);tick();assert(leftX()==0);
    frame(3,64,1);tick(200);assert(travel.raw[1]==1);
    kb1.up(4);tick(48);assert(!travel.raw[1] && sticks::hid(engine.left.x)==512);
    // Losing only the travel interface must also cancel a ramp immediately.
    frame(3,64,20);tick();assert(leftX()<0);
    tr->disconnect_collection(&mu);frame(3,64,32);tick();
    assert(!travel.online && !travel.raw[1] && leftX()==0);
    tick(4999);assert(leftX()==0);
    assert(!travel.online && !travel.raw[1] && !travel.frames && hid3.sent==baseline+7);
  }
  Serial.buffer="!TRAVEL\n";Serial.out.clear();tick(4);
  assert(Serial.out=="STICKS3 TRAVEL 40 0 0 0 0 0 0 0 0 0\n"&&!EEPROM.writes);
  for(unsigned s:{0u,4294967295u,4294967263u,4294967199u})testTail(s);
  puts("PASS 40 Mu68 attach/retry/disconnect cycles, delayed ACK, short ACK/data, queue failures, no retry after ACK, 1/40 release tail, shallow hold, mouse unplug and clock wrap");
}
