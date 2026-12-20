#pragma once
#include <cstdint>
#include <cstdio>
#include <cassert>
#include <string>
#define ARDUINO_TEENSY41
#define LED_BUILTIN 13
#define OUTPUT 1
static unsigned t = 0;
uint32_t millis(){ return t; } uint32_t micros(){return uint32_t(t*1000u);}
void digitalWrite(int, int) {}
void noInterrupts() {}
void interrupts() {}
void pinMode(int, int) {}
struct SerialT {
 bool open = true; int incoming = -1; std::string buffer; int available(){return (incoming>=0)||buffer.size();} int read(){if(incoming>=0){int c=incoming;incoming=-1;return c;}if(buffer.empty())return -1;int c=buffer[0];buffer.erase(0,1);return c;}
 std::string out;
 int space=4096;
 int availableForWrite(){return space;}
 size_t write(const uint8_t *p,size_t n){assert(n<=96&&n<=unsigned(space));out.append(reinterpret_cast<const char*>(p),n);return n;}
 operator bool(){return open;}
 void begin(int s){assert(s==115200);}
 template<typename... T> void printf(const char* fmt,T...args){char c[256]; std::snprintf(c,256,fmt,args...);out+=c;}
 void print(const char *s){out+=s;}
} Serial;
#ifdef USB_SERIAL_HID
struct Joy {
 unsigned x,y,z,r,lt,rt;
 int angle;
 bool buttons[33]={};
 int count = 0;
 void useManualSend(bool v){assert(v);}
 void X(unsigned v){x=v>1023?1023:v;} void Y(unsigned v){y=v>1023?1023:v;}
 void Z(unsigned v){assert(v<=1023);z=v;} void Zrotate(unsigned v){assert(v<=1023);r=v;}
 void sliderLeft(unsigned v){lt=v;} void sliderRight(unsigned v){rt=v;}
 void button(unsigned i, bool v){assert(i>0 && i<=32);buttons[i]=v;}
 void hat(int v){angle=v;}
 void send_now(){++count;}
} Joystick;
#endif


