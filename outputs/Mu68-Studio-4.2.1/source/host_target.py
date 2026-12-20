"""Apply the USBHost_t36 changes to a private build copy only (Teensyduino 1.60)."""
from pathlib import Path
from shutil import copytree, ignore_patterns

def replace_one(text, before, after):
    if text.count(before) != 1:
        raise ValueError("Incompatible USBHost_t36: " + before)
    return text.replace(before,after)

def configure_host(original, dst):
    if original.resolve()==dst.resolve() or original.resolve() in dst.resolve().parents:
        raise ValueError('USBHost_t36 build folder must be separate')
    copytree(original,dst,dirs_exist_ok=True,ignore=ignore_patterns('examples','.git'))
    h=dst/'USBHost_t36.h'
    text=replace_one(h.read_text('utf-8'), 'Device_t *devicelist[MAXPORTS];',
        '''Device_t *devicelist[MAXPORTS];
    uint32_t studioStatus[MAXPORTS] = {};
    friend void studioUSBInfo(char *,size_t);''')
    h.write_text(text,'utf-8')
    hub=dst/'hub.cpp'
    text=replace_one(hub.read_text('utf-8'), 'numports = hub_desc[2];',
                     'numports = hub_desc[2] > MAXPORTS ? uint8_t(MAXPORTS) : hub_desc[2];')
    text=replace_one(text,'uint8_t &state = portstate[port-1];\n\tswitch (state)',
        'studioStatus[port-1] = status;\n\tuint8_t &state = portstate[port-1];\n\tswitch (state)')
    # Release only this hub's reset lock if unplugged mid reset/recovery.
    text=replace_one(text,'void USBHub::disconnect()\n{','''void USBHub::disconnect()
{
    if (port_doing_reset && port_doing_reset<=numports) {
        const unsigned s=portstate[port_doing_reset-1];
        if (s==PORT_RESET || s==PORT_RECOVERY) reset_busy=false;
    }
    memset(studioStatus,0,sizeof(studioStatus));''')
    hub.write_text(text,'utf-8')
    enum=dst/'enumeration.cpp'
    text=replace_one(enum.read_text('utf-8'),'println("disconnect_Device:");',
         '''println("disconnect_Device:");
    // Enumeration is serialized. Failed (25 errors) and configured devices no longer own the lock.
    if (dev->enum_state < 10 && dev->enum_error_count < 25) enumeration_busy = false;''')
    enum.write_text(text+'\n'+Path(__file__).with_name('host_diag.inc').read_text('utf-8'),'utf-8')
    # For descriptor-driven array reports, modifier usages have already been
    # handled. key_press/release overwrite modifiers_ with a synthetic byte 0.
    # Keep the actual HID state so releasing Shift still produces a raw key-up.
    kbd=dst/'keyboard.cpp'
    text=replace_one(kbd.read_text('utf-8'),'process_boot_keyboard_format(report_, false);',
        '''const uint8_t parsed_modifiers = modifiers_;
            process_boot_keyboard_format(report_, false);
            modifiers_ = parsed_modifiers;''')
    text=replace_one(text,'if (--collections_claimed_ == 0) {',
        '''if (--collections_claimed_ == 0) {
        modifiers_ = 0;
        memset(report_, 0, sizeof(report_));
        memset(prev_report_, 0, sizeof(prev_report_));
        memset(key_states_, 0, sizeof(key_states_));
        count_keys_down_ = 0;
        hid_input_begin_ = hid_input_data_ = false;
        driver_[1] = driver_[2] = NULL;''')
    kbd.write_text(text,'utf-8')

    # A HID parser returns to the free list on unplug. Cancelled transfers
    # never get out_data(), so a reused parser must not inherit busy slots,
    # previous endpoint sizes or old DMA buffers. Notify all consumers first.
    hid=dst/'hid.cpp'
    text=replace_one(hid.read_text('utf-8'),'out_pipe = NULL;\n\t\tin_size = size;',
        'out_pipe = NULL;\n\t\tout_size = 0;\n\t\tin_size = size;')
    text=replace_one(text,'\n}\n\n// Called when the HID device sends a report',
        '''
    _tx_state = 0;
    _tx_mask = 3;
    for (auto &slot : _tx) slot = nullptr;
    _rx1 = _rx2 = _rx3 = _rx4 = nullptr;
    _bigBufferEnd = _bigBuffer + sizeof(_bigBuffer);
    in_pipe = out_pipe = nullptr;
    in_size = out_size = descsize = 0;
    bInterfaceNumber = bInterfaceSubClass = bInterfaceProtocol = 0;
    use_report_id = hid_driver_claimed_control_ = false;
}

// Called when the HID device sends a report''')
    # Failed enqueues have no completion callback. Preserve other in-flight slots.
    text=replace_one(text,'bool fReturn = queue_Data_Transfer(out_pipe, p, cb, this);',
        '''bool fReturn = queue_Data_Transfer(out_pipe, p, cb, this);
    if (!fReturn) _tx_state &= ~mask;''')
    hid.write_text(text,'utf-8')

