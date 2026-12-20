// Compiled in enumeration.cpp; never transmits control requests or modifies USB state.
#include <stdio.h>
extern USBHub hub1,hub2;
void studioUSBInfo(char *out, size_t cap) {
    struct Node {unsigned vid,pid,address,parent,port,speed,state,errors,token;};
    struct Hub {unsigned addr,ports,proto,busy,state[7],status[7];};
    Node nodes[12];
    Hub hubs[2]={};
    USBHub *list[]={&hub1,&hub2};
    unsigned count=0;
    noInterrupts();
    const unsigned lock=(hub1.enumeration_busy?1u:0u)|(USBHub::reset_busy?2u:0u);
    for(Device_t *d=devlist;d && count<12;d=d->next) {
        nodes[count++]={d->idVendor,d->idProduct,d->address,d->hub_address,d->hub_port,
            d->speed,d->enum_state,d->enum_error_count,d->control_pipe?unsigned(d->control_pipe->qh.token):0u};
    }
    for(unsigned i=0;i<2;i++){
        USBHub &h=*list[i];
        if(!h.device)continue;
        Hub &t=hubs[i];
        t.addr=h.device->address;
        t.ports=h.numports>7?7:h.numports;
        t.proto=h.protocol;
        t.busy=h.sending_control_transfer;
        for(unsigned p=0;p<t.ports;p++){t.state[p]=h.portstate[p];t.status[p]=h.studioStatus[p];}
    }
    interrupts();
    size_t n=0;
    auto put=[&](const char *fmt,auto... values){
        if(n>=cap)return;
        const int r=snprintf(out+n,cap-n,fmt,values...);
        n=r<0?cap:n+size_t(r);
    };
    put("STICKS3 USB %u %u",lock,count);
    for(unsigned i=0;i<count;i++){
        const Node &d=nodes[i];
        put(" D%04X:%04X,%u,%u,%u,%u,%u,%u,%08X",d.vid,d.pid,d.address,d.parent,d.port,
            d.speed,d.state,d.errors,d.token);
    }
    for(const auto &h:hubs)if(h.addr){
        put(" H%u,%u,%u,%u",h.addr,h.ports,h.proto,h.busy);
        for(unsigned p=0;p<h.ports;p++)put(" %u/%08X",h.state[p],h.status[p]);
    }
    put("\n");
    if(n>=cap)snprintf(out,cap,"STICKS3 ERR FORMAT\n");
}
