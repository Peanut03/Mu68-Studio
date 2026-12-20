// Offline check for the real formatter in host_diag.inc.
#include <cassert>
#include <cstdio>
#include <cstring>
#include <cstdint>
struct Pipe {struct {uint32_t token;} qh;};
struct Device_t {
    Device_t *next{};
    unsigned idVendor{},idProduct{},address{},hub_address{},hub_port{},speed{},enum_state{},enum_error_count{};
    Pipe *control_pipe{};
};
Device_t *devlist;
struct USBHub {
    static inline bool reset_busy, enumeration_busy;
    Device_t *device{};
    unsigned numports{},protocol{},sending_control_transfer{},portstate[7]{},studioStatus[7]{};
} hub1,hub2;
static bool locked;
void noInterrupts(){assert(!locked);locked=true;}
void interrupts(){assert(locked);locked=false;}
#include "../host_diag.inc"
int main(){
    char buf[768]={};
    studioUSBInfo(buf,sizeof(buf));assert(!strcmp(buf,"STICKS3 USB 0 0\n") && !locked);
    Device_t nodes[12]={};
    Pipe a={{0x8100}};
    nodes[0]={nullptr,0x214b,0x7260,1,0,0,2,10,0,&a};
    devlist=nodes;hub1.device=devlist;hub1.numports=1;
    hub1.portstate[0]=9;hub1.studioStatus[0]=0x00100103;
    studioUSBInfo(buf,sizeof(buf));
    assert(!strcmp(buf,"STICKS3 USB 0 1 D214B:7260,1,0,0,2,10,0,00008100 H1,1,0,0 9/00100103\n"));
    for(unsigned i=1;i<12;i++)nodes[i-1].next=&nodes[i];
    hub1.numports=7;hub2=hub1;hub2.device=nodes+1;
    for(auto &d:nodes){d.address=127;d.hub_address=126;d.hub_port=7;d.enum_error_count=25;}
    USBHub::reset_busy=USBHub::enumeration_busy=true;
    studioUSBInfo(buf,sizeof(buf));
    assert(!strncmp(buf,"STICKS3 USB 3 12 ",17) && buf[strlen(buf)-1]=='\n' && !locked);
    buf[32]='X';studioUSBInfo(buf,32);
    assert(!strcmp(buf,"STICKS3 ERR FORMAT\n") && buf[32]=='X' && !locked);
    puts("PASS USB status: empty, hub, busy, 12 devices, two hubs, truncation");
}
