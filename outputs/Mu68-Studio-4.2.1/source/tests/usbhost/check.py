"""Offline regression of the real USBHost_t36 HID and keyboard processing.

python check.py                     # compare installed source to a candidate in memory
python check.py path/to/keyboard.cpp # compare installed source to the supplied build copy
No device access. Synthetic HID descriptors exercise both Array and Variable fields.
"""
from pathlib import Path
import argparse
import os
import re
import subprocess
import tempfile

here = Path(__file__).resolve().parent
lib = here.parents[4] / "work/local/avr/libraries/USBHost_t36"

def get_function(text, signature):
    match = re.search("^" + re.escape(signature), text, flags=re.M)
    if not match:
        raise ValueError("missing " + signature)
    tail = text[match.start():]
    end = re.search(r"^}\s*$",tail,flags=re.M)
    if not end:
        raise ValueError("unterminated " + signature)
    return tail[:end.end()] + "\n"

def once(text, old, new):
    if text.count(old)!=1:
        raise ValueError("expected one occurrence of " + old)
    return text.replace(old,new)

def propose(text):
    before = 'process_boot_keyboard_format(report_, false);'
    text = once(text,before,'const uint8_t saved_modifiers=modifiers_;\n'
                +before+'\nmodifiers_=saved_modifiers;')
    return once(text, 'keyboard_uses_boot_format_ = false;', '''keyboard_uses_boot_format_ = false;
        memset(report_,0,sizeof(report_));
        memset(prev_report_,0,sizeof(prev_report_));
        memset(key_states_,0,sizeof(key_states_));
        modifiers_=0;
        hid_input_begin_=false;
        hid_input_data_=false;
        topusage_index_=0;
        count_keys_down_=0;
        driver_[1]=driver_[2]=nullptr;''')

def generate(keyboard):
    header = (lib/'USBHost_t36.h').read_text(encoding='utf-8')
    hid = (lib/'hid.cpp').read_text(encoding='utf-8')
    a = header.index('void (*keyPressedFunction)(int unicode);')
    b = header.index('static bool s_forceHIDMode;',a)
    fields = header[a:b]
    methods = ''.join(get_function(keyboard, sig) for sig in [
        'static bool contains(', 'void KeyboardController::key_press(',
        'void KeyboardController::key_release(',
        'void KeyboardController::process_boot_keyboard_format(',
        'hidclaim_t KeyboardController::claim_collection(',
        'void KeyboardController::disconnect_collection(',
        'bool KeyboardController::hid_process_in_data(',
        'void KeyboardController::hid_input_begin(',
        'void KeyboardController::hid_input_data(',
        'bool KeyboardController::process_hid_keyboard_data(',
        'void KeyboardController::hid_input_end('])
    decoding = ''.join(get_function(hid,sig) for sig in [
        'static uint32_t bitfield(', 'static int32_t signext(',
        'static int32_t signedval(', 'void USBHIDParser::parse()',
        'void USBHIDParser::parse(uint16_t ', 'void USBHIDParser::in_data('])
    template=(here/'mock.cpp.in').read_text(encoding='utf-8')
    return (template.replace('// KEYBOARD_FIELDS',fields)
            .replace('// HOST_METHODS',methods+decoding))

def run(label,source,directory):
    cpp=directory/(label+'.cpp')
    exe=directory/(label+'.exe')
    cpp.write_text(generate(source),encoding='utf-8')
    env=dict(os.environ,TEMP=str(directory),TMP=str(directory),TMPDIR=str(directory))
    subprocess.run(['g++','-std=c++17','-O2','-Wall','-Wextra','-Wno-unused-parameter',
                    '-Wno-implicit-fallthrough','-Wno-missing-field-initializers',
                    str(cpp),'-o',str(exe)],check=True,cwd=directory,env=env)
    print('=== '+label+' ===',flush=True)
    subprocess.run([str(exe),label],check=True,cwd=directory,env=env)

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('candidate',nargs='?',type=Path)
    p.add_argument('--lib',type=Path,default=lib,help='unmodified USBHost_t36 library')
    args=p.parse_args()
    lib=args.lib.resolve()
    original=(lib/'keyboard.cpp').read_text(encoding='utf-8')
    candidate=args.candidate.read_text(encoding='utf-8') if args.candidate else propose(original)
    with tempfile.TemporaryDirectory(dir=here) as temp:
        run('original',original,Path(temp))
        run('candidate',candidate,Path(temp))
