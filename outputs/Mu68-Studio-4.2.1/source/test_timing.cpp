#include "Mu68VgnStudio/PadMapping.h"
#include "XInputReport.h"
#include <cassert>
#include <cstdio>
#include <initializer_list>

int main() {
    using namespace sticks;
    // Simulate 1 ms USB reports for each tap and for holds beyond expiry.
    unsigned trials=0;
    for(uint32_t start: {0u, 123456789u, 0xfffffc00u}) {
        for(unsigned duration: {1u,2u,10u,150u,1499u,1500u,1501u,3500u}) {
            for(unsigned overlap: {0u,1u,2u,3u}) {
                Mapper m;
                bool keys[128]={};
                unsigned frames=0;
                for (unsigned t=0; t<4000; ++t) {
                    keys[32]=t<duration;
                    keys[30]=(overlap&1) && t>=350 && t<650;
                    keys[31]=(overlap&2) && t>=750 && t<1100;
                    auto state=m.read(defaults,false,keys,0,0,Travel{},false,start+t);
                    uint8_t packet[20]={};
                    compat::encode(packet,state.buttons,state.hat,state.lt,state.rt,0,0,0,0);
                    bool y=(packet[3]&0x80)!=0;
                    assert(y==(t<800 || keys[30] || keys[31]));
                    assert(packet[2]==0 && (packet[3]&0x7F)==0);
                    frames+=unsigned(y);
                }
                assert(frames==((overlap&2)?1100:800));
                ++trials;
            }
        }
    }
    printf("PASS %u trials x 4000 simulated 1ms XInput packets, holds, overlapping 1/2 and clock rollover\n",trials);
}
