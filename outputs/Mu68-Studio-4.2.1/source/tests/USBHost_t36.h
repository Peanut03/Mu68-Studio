#pragma once
struct USBHost {void begin(){} void Task(){}};
struct Device_t{uint16_t idVendor=0x0416,idProduct=0x7372;const char* name="Mu68";};
struct Transfer_t{uint8_t *buffer;unsigned length=64;struct{unsigned token=0;}qtd={};struct{unsigned word1=0;}setup={};};
enum hidclaim_t{CLAIM_NO,CLAIM_REPORT,CLAIM_INTERFACE};
struct USBHIDParser;
struct USBHIDInput {
 Device_t *mydevice=nullptr;
 const uint8_t *product(){return (const uint8_t*)mydevice->name;}
 virtual hidclaim_t claim_collection(USBHIDParser*,Device_t*,uint32_t){return CLAIM_NO;}
 virtual void disconnect_collection(Device_t*){}
 virtual bool hid_process_in_data(const Transfer_t*){return false;}
 virtual bool hid_process_out_data(const Transfer_t*){return false;}
 virtual bool hid_process_control(const Transfer_t*){return false;}

 bool connected=false;
 operator bool(){return connected;}
 int vid=0,pid=0; void plug(int v,int p){connected=true;vid=v;pid=p;} int idVendor(){return vid;}
 int idProduct(){return pid;}
};
struct USBHub:USBHIDInput {USBHub(USBHost&){}};
struct USBHIDParser {
 USBHIDParser(USBHost&){}
 Device_t *dev=nullptr;
 unsigned number=2,protocol=0,size=64,claims=0;
 virtual bool claim(Device_t *d,int type,const uint8_t *desc,uint32_t len){
   ++claims;
   if(!d||!desc||type!=1||len<25||desc[5]!=3)return false;
   dev=d;number=desc[2];protocol=desc[7];size=desc[22]|(desc[23]<<8);
   return true;
 }
 operator bool(){return dev!=nullptr;}
 unsigned idVendor(){return dev->idVendor;}unsigned idProduct(){return dev->idProduct;}
 unsigned outBytes=64,failures=0;
 unsigned inSize(){return size;}unsigned outSize(){return outBytes;}
 unsigned activeSendMask(){return 0;}
 unsigned interfaceNumber(){return number;}unsigned interfaceProtocol(){return protocol;}
 void setRXBuffers(uint8_t*,uint8_t*,uint8_t){}
 void setTXBuffers(uint8_t*,uint8_t*,uint8_t){}
 unsigned sent=0;
 bool sendPacket(const uint8_t *p,int n){assert(n==64 && p[0]==1 && p[1]==0x21 && p[6]==2);sent++;if(failures){--failures;return false;}return true;}
 bool sendControlPacket(int a,int b,int c,int d,int n,uint8_t*p){assert(a==0x21&&b==9&&c==0x201&&d==2);return sendPacket(p,n);}
 static void driver_ready_for_hid_collection(USBHIDInput*){}
};
struct KeyboardController:USBHIDInput {
 KeyboardController(USBHost&){}
 virtual void hid_input_data(uint32_t,int32_t){}
 void disconnect_collection(Device_t*) override {mydevice=nullptr;connected=false;}
 unsigned claims=0;
 hidclaim_t claim_collection(USBHIDParser*,Device_t*,uint32_t usage) override {
   ++claims;return usage==0x10006?CLAIM_REPORT:CLAIM_NO;
 }
 void (*down)(uint8_t); void (*up)(uint8_t);
 void attachRawPress(void (*f)(uint8_t)){down=f;}
 void attachRawRelease(void (*f)(uint8_t)){up=f;}
};
struct MouseController:USBHIDInput {
 MouseController(USBHost&){}
 virtual void hid_input_begin(uint32_t,uint32_t,int,int){}
 unsigned claimed=0;
 hidclaim_t claim_collection(USBHIDParser*,Device_t* d,uint32_t usage) override {
   if((usage!=0x10001&&usage!=0x10002)||(mydevice&&mydevice!=d))return CLAIM_NO;
   mydevice=d;plug(d->idVendor,d->idProduct);++claimed;return CLAIM_REPORT;
 }
 void disconnect_collection(Device_t *d) override {
   assert(claimed&&d==mydevice);
   if(!--claimed){mydevice=nullptr;connected=false;}
 }
 int x=0,y=0,w=0,buttons=0; bool avail=false;
 virtual void hid_input_data(uint32_t u,int32_t v){if(u==0x10030)x=v; if(u==0x10031)y=v;}
 virtual void hid_input_end(){avail=true;}
 void move(int a,int b,int c,int d){hid_input_data(0x10030,a);hid_input_data(0x10031,b);w=c;buttons=d;hid_input_end();}
 int getMouseX(){return x;} int getMouseY(){return y;} int getWheel(){return w;}
 uint8_t getButtons(){return buttons;}
 bool available(){return avail;}
 void mouseDataClear(){avail=false; buttons=x=y=w=0;}
};


