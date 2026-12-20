// Native mock only. Does not contain the user's key or connect to a board.
#include <Arduino.h>
#include <iostream>
#include <cstring>
#define STUDIO_LINK_TEST
#define XPAD_EP 1
#define bit(n) (1UL << (n))
void studioKey(uint8_t k[32]){for(int i=0;i<32;i++)k[i]=uint8_t(i+1);}
static uint8_t roundNo=1;
bool studioRandom(uint8_t b[32]){memset(b,roundNo++,32);return true;}
#include "../Mu68VgnStudio/Mu68VgnStudio.ino"
void studioUSBInfo(char *out,size_t cap){snprintf(out,cap,"STICKS3 USB 0 0\n");}
extern "C" void xpad_send(const uint8_t*){}
int main(){
 setup();
 std::string frame;
 while(std::getline(std::cin,frame)){
   Serial.out.clear();
   if(frame=="drop"){Serial.open=false;++t;loop();Serial.open=true;}
   else if(frame=="idle"){t+=45001;loop();}
   else if(frame=="mode"){std::cout<<(observer?"obs":"player")<<std::endl;continue;}
   else Serial.buffer+=frame+"\n";
   for(int i=0;i<96;i++){t++;loop();}
   if(Serial.out.empty())std::cout<<"silent"<<std::endl;
   else std::cout<<Serial.out<<std::flush;
 }
}
