from pathlib import Path
import re,shutil
root=Path(__file__).resolve().parent
src=root.parent/'Mu68-Studio-4.2.1'/'source'
dest=root/'source'
dest.mkdir(exist_ok=True)
for file in ['host_target.py','host_diag.inc','usb_gamepad.c','XInputReport.h']:
 shutil.copy2(src/file,dest/file)
shutil.copytree(src/'Mu68VgnStudio',dest/'Mu68VgnStudio',dirs_exist_ok=True,ignore=shutil.ignore_patterns('SecureLine.h'))
def change(name,f):
 s=(src/name).read_text('utf8')
 t=f(s)
 assert t!=s
 (dest/name).write_text(t,'utf8')
def core(s):
 s+="""
    # Only use the standard no-op Stream for libraries with default Serial arguments.
    f=dest/'yield.cpp'
    f.write_text(sub_once(f.read_text('utf8'),'if (Serial.available()) serialEvent();','/* no CDC events */'),'utf8')
    for name in ('usb_serial.h','usb_inst.cpp'):
        f=dest/name
        f.write_text(f.read_text('utf8').replace('USB_DISABLED','MU68_XUSB'),'utf8')
"""
 s=re.sub(r'  #define (?:CDC_\w+|ENDPOINT[23]_CONFIG) .*\n','',s)
 s=re.sub(r'(#define DEVICE_(?:CLASS|SUBCLASS|PROTOCOL)) 0x..',r'\1 0x00',s)
 s=re.sub(r'  #define MANUFACTURER_NAME .*', '  #define MANUFACTURER_NAME {'+','.join(map(repr,'Microsoft'))+'}',s)
 return s.replace('MANUFACTURER_NAME_LEN 11','MANUFACTURER_NAME_LEN 9').replace('NUM_INTERFACE 3','NUM_INTERFACE 1')
change('core_target.py',core)
change('build.py',lambda s:s.replace('secure420','gamepad420').replace(",src/'monocypher.c'",'').replace("legacy='--legacy' in sys.argv","legacy=False"))
change('Mu68VgnStudio/StickSettings.h',lambda s:re.sub(r'#if defined\(__IMXRT1062__\).*?#endif\n','',s.split('class Commands {')[0],count=1,flags=re.S)+'} // namespace sticks\n')
def ino(s):
 s=s.replace("void setup(){", """
__attribute__((used,section(".progmem.profile_slot"))) extern const uint8_t baked[800]={'M','U','3','8','C','F','G','<'};
void setup(){""")
 s=s.replace("  engine.rampMode=sticks::loadRamp();","""  engine.rampMode=sticks::loadRamp();
  const volatile uint8_t* slot=baked;
  if(slot[8]=='P'&&slot[9]<=2){
    char line[790];for(unsigned i=0;i<789;i++)line[i]=char(slot[10+i]);line[789]=0;
    sticks::Config c={};
    sticks::Anti a{};
    if(sticks::parseConfig(line,c,&a)&&engine.configure(c)){engine.rampMode=slot[9];engine.anti=a;}
  }""")
 s='/* Standalone gamepad, stored player profile, no Studio communication. */\n'+s[s.index('#include <Arduino.h>'):]
 return re.sub(r'^.*(?:sticks::Commands|commands.poll|Serial.begin|studioStartRandom|const unsigned hostMask).*\n','',s,flags=re.M)
change('Mu68VgnStudio/Mu68VgnStudio.ino',ino)
def verify(s):
 s=s.split("assert 'crypto_aead_unlock'")[0].replace('secure420','gamepad420').replace('ef 02 01 40','00 00 00 40').replace(",'usb_serial_configure'",'').replace('==115 and buf[4]==3','==49 and buf[4]==1')
 s=s[:s.index('==[0,1,2]')]+'==[0]\n    assert len(blocks)==5\n    assert [b[2] for b in blocks if b[1]==5]==[132,4]\n'+s[s.index('    assert blocks[1]==bytes.fromhex'):]
 s=s[:s.index('    assert blocks[5]')]+s[s.index("    print(speed",s.index('    assert blocks[5]')):]
 return s+"""assert get('qualifier_descriptor')[4:7]==bytes(3)
assert not any(k.startswith(('usb_serial_', 'usb_seremu_', 'usb_cdc_')) for k in symbols)
assert b'MU37KEY<' not in ref
assert get('usb_string_manufacturer_name')[2:].decode('utf-16-le')=='Microsoft'
assert ref.count(b'MU38CFG<'+bytes(792))==1\nprint('pad',len(ref),hashlib.sha256(ref).hexdigest(),ref.find(b'MU38CFG<'))\nprint('Single interface, no CDC or IAD, no pairing key')
"""
change('verify.py',verify)
