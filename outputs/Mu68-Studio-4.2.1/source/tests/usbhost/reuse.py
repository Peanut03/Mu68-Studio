"""Exercise USBHost_t36 HID reconnects offline. Only temp copies are patched.

From source: python -B tests/usbhost/reuse.py [--lib path/to/USBHost_t36]
Requires Python and native g++. No USB devices or Teensy toolchain needed.
"""
import argparse
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile

here = Path(__file__).resolve().parent
source = here.parents[1]
sys.dont_write_bytecode = True
sys.path.insert(0, str(source))
from host_target import configure_host

def generate(lib):
    header = (lib/'USBHost_t36.h').read_text('utf-8')
    hid = (lib/'hid.cpp').read_text('utf-8')
    start = header.index('Pipe_t *in_pipe;', header.index('class USBHIDParser : public USBDriver'))
    end = header.index('\n};', start)
    methods = []
    for name in ('claim', 'control', 'disconnect', 'setRXBuffers', 'setTXBuffers',
                 'sendPacket', 'out_data'):
        definition = re.search(r'^(?:void|bool) USBHIDParser::'+name+r'\(.*?^}', hid, re.M|re.S)
        if not definition:
            raise ValueError('Missing USBHIDParser::'+name)
        methods.append(definition.group())
    return (here/'reuse.cpp.in').read_text('utf-8').replace(
        '// PARSER_FIELDS',header[start:end]).replace('// PARSER_METHODS','\n'.join(methods))

def run(label, lib, temp):
    cpp = temp/(label+'.cpp')
    exe = temp/(label+'.exe')
    cpp.write_text(generate(lib),'utf-8')
    env = dict(os.environ, TEMP=str(temp), TMP=str(temp), TMPDIR=str(temp))
    subprocess.run(['g++','-std=c++17','-O2','-Wall','-Wextra','-Werror',
                    '-Wno-unused-parameter',str(cpp),'-o',str(exe)],
                   check=True,env=env,cwd=temp)
    subprocess.run([str(exe),label],check=True,env=env,cwd=temp)

if __name__=='__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--lib',type=Path,default=source.parents[2]/'work/local/avr/libraries/USBHost_t36')
    original = parser.parse_args().lib.resolve()
    with tempfile.TemporaryDirectory() as tmp:
        temp = Path(tmp)
        patched = temp/'USBHost_t36'
        configure_host(original,patched)
        run('original',original,temp)
        run('patched',patched,temp)
