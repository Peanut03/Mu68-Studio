"""Check the actual linked ARM descriptors, image checksums and flash contents before use."""
import subprocess as sp, re, sys, hashlib
from pathlib import Path
legacy='--legacy' in sys.argv
if legacy: from core_legacy import PRODUCT, REV
else: from core_target import PRODUCT, REV
here=Path(__file__).resolve().parent
work=here.parents[2]/'work'
obj=work/'gamepad420'/('legacy' if legacy else 'target')/'obj'
elf=obj/'test.elf'
image=obj/'test.hex'
arm=work/'local/tools/arm/bin'
def tool(exe,*args):
    return sp.check_output([arm/('arm-none-eabi-'+exe+'.exe'),*args]).decode('utf-8','replace')
symbols={}
for row in tool('nm','-S',elf).splitlines():
    fields=row.split()
    if len(fields)==4: symbols[fields[3]]=(int(fields[0],16),int(fields[1],16))
data=elf.read_bytes()
sections=[]
for row in tool('objdump','-h',elf).splitlines():
    parts=row.strip().split()
    if len(parts)>=7 and parts[0].isdigit() and parts[1].startswith(('.text.','.data')):
        size,vma,lma,offset=[int(val,16) for val in parts[2:6]]
        sections.append((vma,lma,offset,size))
def get(name):
    address,n=symbols[name]
    for vma,lma,offset,size in sections:
        i=address-vma
        if 0<=i<=size-n:return data[offset+i:offset+i+n]
    raise LookupError(name)
device=get('device_descriptor')
assert device[:8]==bytes.fromhex('12 01 00 02 00 00 00 40')
assert device[8:12]==bytes.fromhex('c0 16 87 04') and int.from_bytes(device[12:14],'little')==REV
assert device[14:]==bytes([1,2,3,1])
assert 'usb_init_serialnumber' in symbols and 'usb_joystick_send' not in symbols
assert {'xpad_configure','xpad_send','xpad_get_report'}<=symbols.keys()
product=get('usb_string_product_name')
assert product[:2]==bytes([len(product),3]) and product[2:].decode('utf-16-le')==PRODUCT
assert get('microsoft_os_string_desc')==bytes([18,3])+'MSFT100'.encode('utf-16-le')+bytes([0xf8,0])
ms=get('microsoft_os_compatible_id_desc')
assert len(ms)==40 and ms[:9]==bytes([40,0,0,0,0,1,4,0,1])
assert ms[16:26]==bytes([2 if legacy else 0,1])+b'XUSB10\0\0' and not any(ms[26:])
print('USB name:',PRODUCT,'Legacy' if legacy else 'MI00',hex(REV))
for speed,interval in [('480',4),('12',1)]:
    buf=get('usb_config_descriptor_'+speed)
    assert len(buf)==int.from_bytes(buf[2:4],'little')==49 and buf[4]==1
    pos=0;blocks=[]
    while pos<len(buf):
        n=buf[pos]
        assert n>=2 and pos+n<=len(buf)
        blocks.append(buf[pos:pos+n])
        pos+=n
    assert [a[2] for a in blocks if a[1]==4]==[0]
    assert len(blocks)==5
    assert [b[2] for b in blocks if b[1]==5]==[132,4]
    assert blocks[1]==bytes.fromhex('09 04 00 00 02 ff 5d 01 02')
    assert blocks[2]==bytes.fromhex('11 21 00 01 01 25 84 14 00 00 00 00 13 04 08 00 00')
    for ep,block in zip([132,4],blocks[3:5]):
        assert block==bytes([7,5,ep,3,32,0,interval])
    print(speed,'Mbit/s: valid EP 4 interrupt IN/OUT, period 1 ms')
binary=obj/'check.bin'
tool('objcopy','-O','binary','-R','.eeprom',elf,binary)
ref=binary.read_bytes()
upper=0; mem={}; finished=False
for line in image.read_text().splitlines():
    assert line.startswith(':') and not finished
    raw=bytes.fromhex(line[1:])
    assert sum(raw)%256==0 and len(raw)==raw[0]+5
    idx=int.from_bytes(raw[1:3],'big'); body=raw[4:-1]
    if raw[3]==4:upper=int.from_bytes(body,'big')<<16
    elif raw[3]==1:finished=True
    elif raw[3]==0:
        for j,v in enumerate(body):
            loc=upper+idx+j
            assert 0x60000000<=loc<0x607c0000 and loc not in mem
            mem[loc]=v
    else:assert raw[3]==5
assert finished and min(mem)==0x60000000 and max(mem)-min(mem)+1==len(ref)
# Teensyduino 1.60, teensy4/bootdata.c ImageVectorTable[0] = 0x432000D1.
assert ref[:4]==b'FCFB' and ref[4096:4100]==bytes.fromhex('d1 00 20 43')
assert bytes(mem.get(0x60000000+i,0) for i in range(len(ref)))==ref
print('Verified HEX vs ELF, bytes',len(ref),'SHA256',hashlib.sha256(image.read_bytes()).hexdigest())
assert get('qualifier_descriptor')[4:7]==bytes(3)
assert not any(k.startswith(('usb_serial_', 'usb_seremu_', 'usb_cdc_')) for k in symbols)
assert b'MU37KEY<' not in ref
assert get('usb_string_manufacturer_name')[2:].decode('utf-16-le')=='Microsoft'
assert ref.count(b'MU38CFG<'+bytes(792))==1
print('pad',len(ref),hashlib.sha256(ref).hexdigest(),ref.find(b'MU38CFG<'))
print('Single interface, no CDC or IAD, no pairing key')
