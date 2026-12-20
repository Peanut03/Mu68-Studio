from pathlib import Path
import subprocess,tempfile
code=(Path(__file__).resolve().parents[1]/'usb_gamepad.c').read_text()
code=code[code.index('#include <string.h>'):].replace('__asm__ volatile("dsb" ::: "memory");','')
stub="""
#include <assert.h>
#include <stdint.h>
#include <stdio.h>
#define XPAD_EP 4
#define USB_PORTSC1_CCS 1
#define USB_PORTSC1_SUSP 128
#define USB_ENDPTCTRL_TXS (1<<16)
#define NVIC_DISABLE_IRQ(x)
#define NVIC_ENABLE_IRQ(x)
#define arm_dcache_delete(a,b)
#define arm_dcache_flush_delete(a,b)
#define usb_config_tx(a,b,c,d)
#define usb_config_rx(a,b,c,d)
#define usb_receive(a,b)
#define usb_transmit(a,b)
unsigned USB1_ENDPTCTRL4,USB1_ENDPTFLUSH,USB1_ENDPTPRIME,USB1_ENDPTSTATUS,USB1_PORTSC1=1,clockms;
volatile uint8_t usb_configuration=1;
typedef struct {unsigned callback_param,status;} transfer_t;
#define usb_transfer_status(t) ((t)->status)
#define usb_prepare_transfer(t,b,s,i) ((t)->status=128)
unsigned millis(void){return clockms;}
"""
test="""
int main(){
 uint8_t report[20]={0,20,4};
 xpad_configure();clockms=1200;xpad_send(report);
 clockms+=249;xpad_send(report);assert(!stalls&&!flushing);
 USB1_PORTSC1=129;clockms++;xpad_send(report);assert(stalls==1&&!flushing);
 USB1_PORTSC1=1;xpad_send(report);assert(flushing&&USB1_ENDPTFLUSH==(1<<20));
 USB1_ENDPTFLUSH=0;xpad_send(report);assert(restarts==1&&txbuf[0][2]==0);
 tx[0].status=0;xpad_send(report);assert(completed==1&&txbuf[1][2]==4);
 clockms+=1200;xpad_send(report);assert(flushing);
 clockms+=21;xpad_send(report);assert(!flushing&&failures==1);
 puts("PASS 249/250ms watchdog, suspend, EP4 IN only, neutral, resume, flush timeout");
}
"""
with tempfile.TemporaryDirectory() as folder:
 path=Path(folder)/'mock.c';path.write_text(stub+code+test,'utf8')
 exe=path.with_suffix('.exe')
 subprocess.run(['gcc',str(path),'-o',str(exe)],check=True)
 subprocess.run([str(exe)],check=True)
