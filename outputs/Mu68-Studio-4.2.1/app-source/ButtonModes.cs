using System;

namespace Mu68Calibration
{
    // Legacy STICKS3 profiles use 40 for latched LT and 41 for latched B.
    // Reserve their +64 aliases so every mapping has one canonical byte.
    internal static class ButtonModes
    {
        public const int Three=32, Y=4, MinTenths=1, MaxTenths=150;
        public const byte LegacyTimedY=47, TimedY=111;
        public static int Tenths(int action)
        {
            if(action==LegacyTimedY)return 15;
            return action>=104&&action<=253&&action!=118?action-103:0;
        }
        public static bool IsTimed(int action){return Tenths(action)!=0;}
        public static byte TimedCode(int tenths){
            if(tenths<MinTenths||tenths>MaxTenths)throw new ArgumentOutOfRangeException("tenths");
            return tenths==15?LegacyTimedY:(byte)(103+tenths);
        }
        public static string Seconds(int action){
            return (Tenths(action)/10m).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture);
        }
        public static string TimedName(int action){return "长按 "+Seconds(action)+" 秒";}
        public static bool SupportsTimedY(bool observer,int slot,int action)
        {
            return !observer && slot==Three && Target(action)==Y;
        }
        public static bool Extended(int action)
        {
            return action >= 65 && action <= 103 && action != 66 && action != 97;
        }

        public static bool Valid(int action)
        {
            return (action >= 0 && action <= 46) || IsTimed(action) || Extended(action);
        }

        public static int Target(int action)
        {
            if (action == 40) return 33;
            if (action == 41) return 2;
            if (IsTimed(action)) return Y;
            if (Extended(action)) return action - 64;
            return action >= 0 && action <= 46 ? action : 0;
        }

        public static bool IsToggle(int action)
        {
            return action == 40 || action == 41 || Extended(action);
        }

        public static bool CanToggle(int action)
        {
            int target = Target(action);
            return target >= 1 && target <= 39;
        }

        public static byte Encode(int baseAction, bool toggle)
        {
            if (!Valid(baseAction)) throw new ArgumentOutOfRangeException("baseAction");
            int target = Target(baseAction);
            if (!toggle || !CanToggle(target)) return (byte)target;
            return (byte)(target == 33 ? 40 : target == 2 ? 41 : target + 64);
        }

        public static string Label(int action)
        {
            if (IsTimed(action)) return "Y · "+TimedName(action);
            if (!Valid(action)) return "无效映射";
            string label = Pad.Targets[Target(action)];
            if (!CanToggle(action)) return label;
            int sep = label.IndexOf(" · ", StringComparison.Ordinal);
            if (sep >= 0) label = label.Substring(0, sep);
            return label + (IsToggle(action) ? " · 切换" : " · 按住");
        }

        // One bit per logical action. Actions 1–32 match the HID button mask.
        internal static ulong Bit(int target) { return 1UL << (target - 1); }
    }

    // All toggle sources for a target share a rising edge. A crouch handoff
    // clears only C's latch. Pad.Evaluate combines independent holds afterward.
    internal sealed class ButtonLatches
    {
        ulong previous;
        readonly bool[] previousBreak=new bool[135];
        internal static bool BreaksAds(int i,int code){
            int a=ButtonModes.Target(code);
            return (a>=3&&a<=5)||a==7||a==8||a==10||(a>=35&&a<=39)
                ||(i>=35&&i<=38&&a==i-24);
        }
        bool previousShift;long bridge;
        bool previousThree, previousSpace, crouchFromC;
        long untilY;
        internal ulong Active { get; private set; }
        internal bool Reset { get; private set; }

        internal void Clear()
        {
            Array.Clear(previousBreak,0,previousBreak.Length);previous = Active = 0;
            Reset = previousThree = previousSpace = crouchFromC = false;
            untilY = bridge = 0;previousShift=false;
        }
        internal ulong Output(long now)
        {
            return Active | (now<bridge?2UL:0UL) | (now<untilY?ButtonModes.Bit(ButtonModes.Y):0UL);
        }

        internal void Update(byte[] map, bool[] held, bool cancel = false, long now = 0,
                             bool observer = false, bool crouchSupported = true,bool adsCancel=true)
        {
            bool releaseAds=false;
            ulong down = 0;
            Reset = false;
            for (int i = 4; i < held.Length; ++i)
            {
                bool breaks=adsCancel&&!observer&&held[i]&&BreaksAds(i,map[i]);
                if(breaks&&!previousBreak[i])releaseAds=true;
                previousBreak[i]=breaks;
                if (!held[i]) continue;
                int action = map[i];
                if (action == 42) Reset = true;
                else if (ButtonModes.IsToggle(action))
                    down |= ButtonModes.Bit(ButtonModes.Target(action));
            }
            ulong rising = down & ~previous;
            Active = Reset || cancel ? 0 : Active ^ rising;
            if(releaseAds)Active &= ~ButtonModes.Bit(33);

            // Ctrl takes ownership while held. Space cancels only on a new
            // press so C can still toggle after a jump has started.
            const int c = 6, space = 44, leftCtrl = 103;
            ulong b = ButtonModes.Bit(2);
            if (observer || !crouchSupported || (Active & b) == 0) crouchFromC = false;
            else if ((rising & b) != 0) crouchFromC = held[c] && map[c] == 41;
            bool ctrl=held[leftCtrl]&&map[leftCtrl]==2;
            bool shift=held[104]&&map[104]==9;
            bool sprint=shift&&!previousShift;
            previousShift=shift;
            bool jump=held[space]&&map[space]==1;
            if(Reset||cancel||observer||ctrl||!jump||sprint||(rising&b)!=0)bridge=0;
            if(crouchFromC&&jump&&!previousSpace&&!ctrl&&!sprint&&(rising&b)==0)bridge=now+32;
            if(crouchFromC&&(ctrl||sprint||(jump&&!previousSpace)))
            {
                Active &= ~b;
                crouchFromC = false;
            }
            previousSpace = held[space];

            bool three=held[ButtonModes.Three];
            int tenths=ButtonModes.Tenths(map[ButtonModes.Three]);
            if(Reset||cancel||tenths==0)untilY=0;
            else if(three&&!previousThree)untilY=now+tenths*100;
            previousThree=three;
            // A toggle held through reset must be released before rearming.
            previous = down;
        }
    }
}
