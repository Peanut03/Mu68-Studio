"""Patch a project-local COPY of the Teensyduino 1.60 core, never the installed SDK."""
from pathlib import Path
import shutil, re

PRODUCT = 'Xbox 360 for Windows Controller'
REV = 0x0381  # USB layout revision only. Preserve the board identity.

def sub_once(s, a, b):
    assert s.count(a)==1,a
    return s.replace(a,b)

def configure(original, dest):
    assert original.resolve()!=dest.resolve()
    shutil.copytree(original,dest,dirs_exist_ok=True)
    h=dest/'usb_desc.h'
    s=h.read_text('utf8')
    p=s.index('#if defined(USB_SERIAL)\n')
    end=s.index('#elif defined(USB_DUAL_SERIAL)',p)
    desc="""#if defined(USB_SERIAL) && defined(MU68_XUSB)
  #define VENDOR_ID 0x16C0
  #define PRODUCT_ID 0x0487
  #define BCD_DEVICE 0x%04x
  #define DEVICE_CLASS 0x00
  #define DEVICE_SUBCLASS 0x00
  #define DEVICE_PROTOCOL 0x00
  #define MANUFACTURER_NAME {'M','i','c','r','o','s','o','f','t'}
  #define MANUFACTURER_NAME_LEN 9
  #define PRODUCT_NAME {%s}
  #define PRODUCT_NAME_LEN %d
  #define EP0_SIZE 64
  #define NUM_ENDPOINTS 4
  #define NUM_USB_BUFFERS 12
  #define NUM_INTERFACE 1
  #define EXPERIMENTAL_INTERFACE 0
  #define XPAD_EP 4
  #define ENDPOINT4_CONFIG ENDPOINT_RECEIVE_INTERRUPT + ENDPOINT_TRANSMIT_INTERRUPT

"""%(REV,','.join(map(repr,PRODUCT)),len(PRODUCT))
    h.write_text(s[:p]+desc+s[end:],'utf8')
    f=dest/'usb_desc.c'
    s=f.read_text('utf8')
    s=sub_once(s,"'W','I','N','U','S','B',0,0","'X','U','S','B','1','0',0,0")
    s=sub_once(s,"#define EXPERIMENTAL_INTERFACE_DESC_SIZE 9+7+7","#define EXPERIMENTAL_INTERFACE_DESC_SIZE 9+17+7+7")
    # MS-XUSBI 3.2.1.1.2. Endpoints use the available Teensy device controller pair.
    pattern=r'#ifdef EXPERIMENTAL_INTERFACE\n\s*// configuration for (480|12) Mbit/sec speed.*?#endif // EXPERIMENTAL_INTERFACE'
    def function(m):
        period=4 if m[1]=='480' else 1
        return """#ifdef EXPERIMENTAL_INTERFACE
        9,4,EXPERIMENTAL_INTERFACE,0,2,0xff,0x5d,1,2,
        17,0x21,0,1,1,0x25,0x80|XPAD_EP,20,0,0,0,0,0x13,XPAD_EP,8,0,0,
        7,5,0x80|XPAD_EP,3,32,0,%d,
        7,5,XPAD_EP,3,32,0,%d,
#endif // EXPERIMENTAL_INTERFACE"""%(period,period)
    s,n=re.subn(pattern,function,s,flags=re.S)
    assert n==2
    # Keep the descriptor offsets consistent with physical order at both speeds.
    for macro,value in (
        ('EXPERIMENTAL_INTERFACE_DESC_POS', 'CONFIG_HEADER_DESCRIPTOR_SIZE'),
        ('CDC_IAD_DESCRIPTOR_POS', 'EXPERIMENTAL_INTERFACE_DESC_POS+EXPERIMENTAL_INTERFACE_DESC_SIZE'),
        ('CONFIG_DESC_SIZE', 'MULTITOUCH_INTERFACE_DESC_POS+MULTITOUCH_INTERFACE_DESC_SIZE')):
        s,n=re.subn(r'(?m)^#define '+macro+r'[ \t]+.*$', '#define '+macro+' '+value,s)
        assert n==1,macro
    for speed in ('480','12'):
        start=s.index('const uint8_t usb_config_descriptor_'+speed+'[')
        iad=s.index('#ifdef CDC_IAD_DESCRIPTOR',start)
        pad=s.index('#ifdef EXPERIMENTAL_INTERFACE',iad)
        end=s.index('#endif // EXPERIMENTAL_INTERFACE',pad)+len('#endif // EXPERIMENTAL_INTERFACE')
        assert end==s.index('\n};',start)
        # The original first CDC Call Management descriptor hardcodes interface 1.
        cdc,n=re.subn(r'(?m)^([ \t]*)1,[ \t]*// bDataInterface',r'\1CDC_DATA_INTERFACE,  // bDataInterface',s[iad:pad],count=1)
        assert n==1
        s=s[:iad]+s[pad:end]+'\n\n'+cdc+s[end:]
    f.write_text(s,'utf8')
    f=dest/'usb.c'
    s=f.read_text('utf8')
    s=sub_once(s,"static uint8_t endpoint0_buffer[8];","extern void xpad_configure(void);\nstatic uint8_t endpoint0_buffer[8];")
    s=sub_once(s,"static uint8_t reply_buffer[8];","""static uint8_t reply_buffer[8];
extern void xpad_get_report(uint8_t *);
static void xpad_reply(uint32_t available, uint32_t requested) {
    uint32_t length=available<requested ? available : requested;
    arm_dcache_flush_delete(usb_descriptor_buffer, 32);
    endpoint0_transmit(usb_descriptor_buffer, length, 0);
}""")
    s=sub_once(s,'if (status & USB_USBSTS_URI) {','if (status & USB_USBSTS_URI) {\n\t\tusb_configuration = 0;\n\t\txpad_configure();')
    p=s.index('#if defined(EXPERIMENTAL_INTERFACE)')
    q=s.index('#endif',p)+len('#endif')
    s=s[:p]+'xpad_configure();'+s[q:]
    p=s.index('case 0xF8C0:')
    s=s[:p]+"""case 0x01C0: // GET_DEVICE_ID: this board's own hardware ID
        if (setup.wValue || setup.wIndex) break;
        {
            uint32_t local_id=HW_OCOTP_MAC0 & 0xffffffu;
            memcpy(usb_descriptor_buffer,&local_id,4);
            xpad_reply(4,setup.wLength);
        }
        return;
      case 0x01A1:
        if (setup.wIndex!=EXPERIMENTAL_INTERFACE || setup.wValue!=0x100) break;
        xpad_get_report(usb_descriptor_buffer);
        xpad_reply(20,setup.wLength);
        return;
      case 0x0921: // LED and rumble control data, no physical output hardware
        if (setup.wIndex!=EXPERIMENTAL_INTERFACE || setup.wLength>sizeof(endpoint0_buffer)) break;
        endpoint0_receive(endpoint0_buffer,setup.wLength,0);
        return;
      case 0x0A81: // GET_INTERFACE
        if (setup.wIndex>=NUM_INTERFACE || setup.wValue) break;
        usb_descriptor_buffer[0]=0;
        xpad_reply(1,setup.wLength);
        return;
      case 0x0B01: // SET_INTERFACE, no alternate settings
        if (setup.wIndex>=NUM_INTERFACE || setup.wValue || setup.wLength) break;
        endpoint0_receive(NULL,0,0);
        return;
      """+s[p:]
    s=sub_once(s, 'if (usb_cdc_line_coding[0] == 134) {','if (0) { /* Program button only */')
    f.write_text(s,'utf8')

    # Only use the standard no-op Stream for libraries with default Serial arguments.
    f=dest/'yield.cpp'
    f.write_text(sub_once(f.read_text('utf8'),'if (Serial.available()) serialEvent();','/* no CDC events */'),'utf8')
    for name in ('usb_serial.h','usb_inst.cpp'):
        f=dest/name
        f.write_text(f.read_text('utf8').replace('USB_DISABLED','MU68_XUSB'),'utf8')
