#pragma once
#include <cstring>
struct Persist {
 unsigned char bytes[4284];
 unsigned writes=0;
 Persist(){memset(bytes,0xff,sizeof(bytes));}
 unsigned length(){return sizeof(bytes);}
 template<typename T> void get(int off,T &v){memcpy(&v,bytes+off,sizeof(T));}
 template<typename T> void put(int off,const T &v){memcpy(bytes+off,&v,sizeof(T));writes++;}
} EEPROM;
