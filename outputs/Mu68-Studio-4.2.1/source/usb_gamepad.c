// Wired XUSB game-control interface for Teensy 4.1. The CDC port stays independent.
// USB controller 1 is device mode. Controller 2 remains available to USBHost_t36.
#include "usb_desc.h"
#include "usb_dev.h"
#include "core_pins.h"
#include <string.h>

extern volatile uint8_t usb_configuration;
static transfer_t tx[2] __attribute__((aligned(32)));
static transfer_t rx[2] __attribute__((aligned(32)));
static uint8_t txbuf[2][32] __attribute__((section(".dmabuffers"),aligned(32)));
static uint8_t rxbuf[2][32] __attribute__((section(".dmabuffers"),aligned(32)));
static uint8_t current[20] = {0,20};
static volatile unsigned nextTx;
static volatile uint8_t active;
static volatile unsigned completed,stalls,restarts,failures,blocked_ms;
static unsigned since,attempt;
static uint8_t pending,flushing,reported,neutral;
void xpad_stats(unsigned *out){
    out[0]=completed;out[1]=stalls;out[2]=restarts;out[3]=failures;out[4]=blocked_ms;
}

// Host feedback (player LED and motor requests) must be drained even though
// there are no motors on this board. Nothing is forwarded to the keyboard.
static void enqueue(unsigned i) {
    arm_dcache_delete(rxbuf[i],32);
    usb_prepare_transfer(rx+i, rxbuf[i],32,i);
    usb_receive(XPAD_EP,rx+i);
}
static void receive_done(transfer_t *t) {
    if (active && usb_configuration) enqueue(t->callback_param & 1u);
}
void xpad_configure(void) {
    active=0;
    if (!usb_configuration) return;
    memset(tx,0,sizeof tx);
    memset(rx,0,sizeof rx);
    memset(current,0,sizeof current);
    current[1]=20;
    pending=flushing=reported=neutral=0;blocked_ms=0;nextTx=0;
    usb_config_tx(XPAD_EP,32,0,NULL);
    usb_config_rx(XPAD_EP,32,0,receive_done);
    active=1;
    enqueue(0);
    enqueue(1);
}
void xpad_get_report(uint8_t *dst) {
    memcpy(dst,current,sizeof current);
}
// Main loop only. No waiting for the host, no backlog of old stick values.
// Alternate TDs even for a single in-flight packet because usb.c keeps last_transfer.
void xpad_send(const uint8_t *src) {
    if (!usb_configuration || !active) return;
    NVIC_DISABLE_IRQ(IRQ_USB1);
    __asm__ volatile("dsb" ::: "memory");
    if (usb_configuration && active) {
        memcpy(current,src,20);
        const unsigned bit=1u<<(16+XPAD_EP),now=millis();
        // Recover only EP4 IN. Never spin in an interrupt-disabled region.
        if(flushing){
            if(!((USB1_ENDPTFLUSH|USB1_ENDPTPRIME|USB1_ENDPTSTATUS)&bit)){
                usb_config_tx(XPAD_EP,32,0,NULL);
                memset(tx,0,sizeof tx);nextTx=0;pending=flushing=0;
                neutral=1;restarts++;
            }else{
                if(now-attempt>=20){failures++;flushing=0;since=now;}
                goto done;
            }
        }
        if(pending){
            unsigned status=usb_transfer_status(tx+(nextTx^1u));
            if(!(status&0xe8)){completed++;pending=0;reported=0;blocked_ms=0;}
            else {
                blocked_ms=now-since;
                if(blocked_ms>=250 && !reported){reported=1;stalls++;}
                if(blocked_ms>=250 && now-attempt>=1000 &&
                   (USB1_PORTSC1&(USB_PORTSC1_CCS|USB_PORTSC1_SUSP))==USB_PORTSC1_CCS &&
                   !(USB1_ENDPTCTRL4&USB_ENDPTCTRL_TXS)){
                    USB1_ENDPTFLUSH=bit;flushing=1;attempt=now;
                }
                goto done;
            }
        }
        unsigned i=nextTx;
        if (!((usb_transfer_status(tx) | usb_transfer_status(tx+1)) & 0x80)) {
            if(neutral){memset(txbuf[i],0,20);txbuf[i][1]=20;neutral=0;}
            else memcpy(txbuf[i],current,20);
            since=now;pending=1;
            arm_dcache_flush_delete(txbuf[i],32);
            usb_prepare_transfer(tx+i,txbuf[i],20,0);
            usb_transmit(XPAD_EP,tx+i);
            nextTx=i^1u;
        }
    }
done:
    NVIC_ENABLE_IRQ(IRQ_USB1);
}
