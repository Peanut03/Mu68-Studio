from pathlib import Path as P
import subprocess,os,sys,concurrent.futures
legacy='--legacy' in sys.argv
if legacy: from core_legacy import configure
else: from core_target import configure
src=P(__file__).resolve().parent
work=src.parents[2]/'work'
os.chdir(work)
folder=P('secure420')/('legacy' if legacy else 'target')
core=folder/'teensy4'
configure(P('local/avr/cores/teensy4'),core)
lib=P('local/avr/libraries')
from host_target import configure_host
usb=folder/'USBHost_t36'
configure_host(lib/'USBHost_t36',usb)
inc=[src,core,usb,lib/'EEPROM',lib/'SdFat/src',lib/'SPI',lib/'SD/src']
binpath=next(P('local').rglob('arm-none-eabi-g++.exe')).parent
pre=str(binpath.resolve())+os.sep+'arm-none-eabi-'
def run(exe,opts):
    p=subprocess.run([pre+exe+'.exe']+[str(s) for s in opts],capture_output=True)
    if p.returncode: print(p.stderr.decode('utf8',errors='replace')[:2500],flush=True); raise Exception(opts[-3:])
    if p.stdout: print(p.stdout.decode('utf8',errors='replace')[:400],flush=True)
    if p.stderr: print(p.stderr.decode('utf8',errors='replace')[:500],flush=True)
cppflags='-std=gnu++17 -fno-exceptions -fpermissive -fno-rtti -fno-threadsafe-statics -felide-constructors -Wno-error=narrowing -Wno-psabi -Wno-maybe-uninitialized'.split()
cpu='-mthumb -mcpu=cortex-m7 -mfloat-abi=hard -mfpu=fpv5-d16'.split()
common='-O2 -g -Wall -ffunction-sections -fdata-sections -nostdlib -DMU68_XUSB -D__IMXRT1062__ -DTEENSYDUINO=160 -DARDUINO=10607 -DARDUINO_TEENSY41 -DF_CPU=600000000 -DLAYOUT_US_ENGLISH'.split()+cpu+['-I'+str(d) for d in inc]
sketch=src/'Mu68VgnStudio/Mu68VgnStudio.ino'
def sourcefiles(d):
    return sorted(x for x in d.iterdir() if x.suffix in ('.cpp','.c','.S'))
for mode in ['USB_SERIAL']:
 out=folder/'obj'
 out.mkdir(parents=True,exist_ok=True)
 def compilefile(src):
    obj=out/(src.parent.name+'__'+src.name+'.o')
    opts=['-c','-D'+mode]+common

    if src.suffix in ('.ino','.cpp'): run('g++',opts+cppflags+['-x','c++',src,'-o',obj])
    elif src.suffix=='.S':run('gcc',opts+['-x','assembler-with-cpp',src,'-o',obj])
    else:run('gcc',opts+[src,'-o',obj])
    return obj
 ino=compilefile(sketch)
 print(mode,'sketch OK',flush=True)
 with concurrent.futures.ThreadPoolExecutor(5) as ex:
    others=list(ex.map(compilefile,[src/'usb_gamepad.c',src/'monocypher.c']+sourcefiles(core)+sourcefiles(usb)+sourcefiles(lib/'EEPROM')+sourcefiles(lib/'SPI')))
 if (out/'lib.a').exists(): (out/'lib.a').unlink()
 run('gcc-ar',['rcs',out/'lib.a',*others])
 run('gcc',['-O2','-Wl,--gc-sections,--relax,--no-warn-rwx-segments','-T'+str(core/'imxrt1062_t41.ld'),*cpu,'-o',out/'test.elf',ino,out/'lib.a','-larm_cortexM7lfsp_math','-lm','-lstdc++'])
 run('size',[out/'test.elf'])
 run('objcopy',['-O','ihex','-R','.eeprom',out/'test.elf',out/'test.hex'])
 print('built',mode,flush=True)




