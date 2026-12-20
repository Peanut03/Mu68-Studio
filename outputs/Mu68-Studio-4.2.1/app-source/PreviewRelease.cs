using System;
using System.Runtime.InteropServices;

namespace Mu68Calibration {
 // Mu68 only reports *changes*. A quiet sensor can be a deliberately held
 // shallow press. Only arm recovery after a real digital down/up pair.
 sealed class PreviewRelease {
  internal const int GraceMs=48;
  readonly long[] due=new long[4];
  readonly bool[] falling=new bool[4];
  readonly int[] vks=new int[128];
  readonly long[] firstUp=new long[128];

  public void Clear(){
   Array.Clear(vks,0,vks.Length);
   Array.Clear(firstUp,0,firstUp.Length);
   CancelDepths();
  }
  public void CancelDepths(){
   Array.Clear(due,0,due.Length);
   Array.Clear(falling,0,falling.Length);
  }
  internal void Pressed(int i){
   due[i]=0;falling[i]=false;
  }
  internal void Released(int i,long now){
   due[i]=now+GraceMs;falling[i]=false;
  }
  // A queued, older report may arrive after the key-up message. Let a whole
  // batch drain before deciding whether a partial return to zero got lost.
  internal void Sample(int i,int before,int value,long now){
   if(due[i]==0)return;
   if(value==0 || (value>before && (falling[i]||now>due[i]-GraceMs+12))){
    Pressed(i);return;
   }
   if(value<before)falling[i]=true;
   if(value!=before)due[i]=now+GraceMs;
  }
  internal bool Recover(int i,bool held,int value,long now){
   if(held){Pressed(i);return false;}
   if(due[i]==0||now<due[i])return false;
   Pressed(i);
   return value!=0;
  }

  // Reconcile only keys that have already reported down in the active test.
  // Ignore mouse, lock/pulse keys and ambiguous keyboard usages.
  internal void Track(int source,int vk,bool down){
   firstUp[source]=0;
   if(!down){vks[source]=0;return;}
   if(source>=103&&source<=110)vk=ModifierVK[source-103];
   if(source==40||source==88||source==70||source==71||source==72||source==57||source==83
       ||(source>=89&&source<=99)||vk<=6||vk>=255||vk==229)vk=0;
   vks[source]=vk;
  }
  static readonly int[] ModifierVK={0xA2,0xA0,0xA4,0x5B,0xA3,0xA1,0xA5,0x5C};
  internal int Tracked(int source){return vks[source];}
  internal bool ConfirmUp(int source,bool down,long now){
   if(down||vks[source]==0){firstUp[source]=0;return false;}
   if(firstUp[source]==0){firstUp[source]=now+1;return false;}
   return now+1-firstUp[source]>=15;
  }
 }

 sealed partial class Studio {
  [DllImport("user32.dll")]static extern short GetAsyncKeyState(int vk);
  readonly PreviewRelease releases=new PreviewRelease();
  bool protectRelease=true;
  System.Windows.Controls.Button clearPreview;
  System.Windows.Controls.CheckBox releaseOption;

  void ResetPreview(){
   if(!testing)return;
   // Reopen the local telemetry handle to discard already queued old packets.
   bool wasAnalog=mu!=null;
   if(wasAnalog){
    StopLocal();StartPreview(true);
   }else{
    ClearTest();RefreshTest();System.Windows.Input.Keyboard.Focus(scroller);
   }
   if(testing)Note("已清空本次预览的按键、行程和切换状态，校准值与板上配置保持不变。");
  }
  void ReconcileKeys(long now){
   if(!testing||!IsActive)return;
   for(int id=4;id<128;id++){
    if(!held[id])continue;
    int vk=releases.Tracked(id);
    if(vk!=0&&releases.ConfirmUp(id,GetAsyncKeyState(vk)<0,now)){
     releases.Track(id,0,false);
     Press(id,false);
    }
   }
  }
  void RecoverTravel(long now){
   if(!protectRelease)return;
   for(int i=0;i<4;i++){
    if(!releases.Recover(i,held[MovementKeys[i]],raw[i],now))continue;
    int previous=raw[i];raw[i]=0;
    Note(names[i]+" 已松开，最后一帧行程为 "+previous+"，预览已自动归零。");
   }
  }
 }
}
