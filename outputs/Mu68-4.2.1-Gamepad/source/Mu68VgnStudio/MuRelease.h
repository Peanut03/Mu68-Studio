#pragma once
#include <stdint.h>

// One tracker per physical Mu68 direction. Called in the host ISR, or with
// interrupts masked. A quiet sensor alone says nothing about whether a key is up.
class MuRelease {
  bool held=false,waiting=false,falling=false,tail=false;
  uint32_t lastChange=0,returnedAt=0;
  void noteReturn(uint32_t now){tail=true;returnedAt=now;}
  void expire(uint32_t now){
    if(tail && int32_t(now-returnedAt)>=int32_t(tailMs))tail=false;
  }
public:
  static constexpr uint32_t graceMs=48;
  static constexpr uint32_t tailMs=120;
  void reset(bool keepDown=false){
    if(!keepDown)held=false;
    waiting=falling=tail=false;lastChange=returnedAt=0;
  }
  void digital(bool down,uint8_t depth,uint32_t now){
    if(held==down)return;
    held=down;
    if(down)tail=false;
    else noteReturn(now);
    waiting=!down && depth!=0;
    falling=false;
    lastChange=now;
  }
  void sample(uint8_t before,uint8_t value,uint32_t now){
    if(held)return;
    expire(now);
    if(!value){
      // A subsequent stale one can arrive even after the real zero. An
      // isolated shallow tap (0,1,0) must not arm this guard by itself.
      if(waiting || before>1)noteReturn(now);
      waiting=falling=false;
      return;
    }
    if(value==before)return; // duplicates cannot defer a pending release
    if(value==1 && (before>1 || tail)){
      if(before>1)noteReturn(now);
      waiting=falling=true;lastChange=now;
      return;
    }
    // A fresh rise to two or more counts belongs to an intentional new press.
    if(value>before && value>=2){
      tail=false;
      if(before<=1 || falling || uint32_t(now-lastChange)>12u){
        waiting=falling=false;
        return;
      }
    }
    if(!waiting)return;
    if(value<before)falling=true;
    lastChange=now;
  }
  bool pending()const{return waiting;}
  bool recover(uint32_t now){
    expire(now);
    if(!waiting || int32_t(now-lastChange)<int32_t(graceMs))return false;
    waiting=falling=false;
    noteReturn(now);
    return true;
  }
};
