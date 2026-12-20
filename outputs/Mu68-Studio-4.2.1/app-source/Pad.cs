using System;

namespace Mu68Calibration
{
    // 输入源和输出编号与固件一致。这里不读设备，也不向系统发送输入。
    public static class Pad
    {
        public static readonly string[] Sources = new string[135];
        public static readonly string[] Hints = new string[135];
        public static readonly string[] Targets = new string[47];
        private static readonly int[] VirtualKeys = new int[256];

        // 顺序同时定义了观战预设的通用 HID 按钮 1 到 25。
        private static readonly int[] ObserverKeys = {
            13, 14, 15, 18, 19, 24, 28, 89, 90, 91, 92, 93, 94,
            95, 96, 97, 84, 85, 86, 87, 99, 47, 48, 46, 73
        };
        private static readonly int[] ExtraKeys = {
            35, 36, 37, 38, 27, 23, 58, 59, 105, 53, 63, 65, 67, 69
        };
        private static readonly int[] HatAngles = { 315, 0, 45, 270, -1, 90, 225, 180, 135 };

        private static void Key(int source, int vk, string name)
        {
            Sources[source] = name;
            if (vk >= 0) VirtualKeys[vk] = source;
        }

        static Pad()
        {
            for (int i = 0; i < Hints.Length; ++i) Hints[i] = String.Empty;
            for (int i = 0; i < VirtualKeys.Length; ++i) VirtualKeys[i] = -1;
            for (int i = 0; i < 26; ++i) Key(4 + i, 0x41 + i, ((char)('A' + i)).ToString());
            for (int n = 0; n <= 9; ++n)
            {
                Key(n == 0 ? 39 : 29 + n, 0x30 + n, n.ToString());
                Key(n == 0 ? 98 : 88 + n, 0x60 + n, "小键盘 " + n);
            }
            Key(40, 0x0D, "Enter");
            Key(41, 0x1B, "Esc");
            Key(42, 0x08, "退格");
            Key(43, 0x09, "Tab");
            Key(44, 0x20, "空格");
            Key(45, 0xBD, "减号 -");
            Key(46, 0xBB, "等号 =");
            Key(47, 0xDB, "左方括号 [");
            Key(48, 0xDD, "右方括号 ]");
            Key(49, 0xDC, "反斜杠 \\");
            Key(50, -1, "非美式 #");
            Key(51, 0xBA, "分号 ;");
            Key(52, 0xDE, "单引号 '");
            Key(53, 0xC0, "反引号 `");
            Key(54, 0xBC, "逗号 ,");
            Key(55, 0xBE, "句号 .");
            Key(56, 0xBF, "斜杠 /");
            Key(57, 0x14, "Caps Lock");
            for (int n = 1; n <= 12; ++n) Key(57 + n, 0x6F + n, "F" + n);
            Key(70, 0x2C, "Print Screen");
            Key(71, 0x91, "Scroll Lock");
            Key(72, 0x13, "Pause");
            Key(73, 0x2D, "Insert");
            Key(74, 0x24, "Home");
            Key(75, 0x21, "Page Up");
            Key(76, 0x2E, "Delete");
            Key(77, 0x23, "End");
            Key(78, 0x22, "Page Down");
            Key(79, 0x27, "方向键 →");
            Key(80, 0x25, "方向键 ←");
            Key(81, 0x28, "方向键 ↓");
            Key(82, 0x26, "方向键 ↑");
            Key(83, 0x90, "Num Lock");
            Key(84, 0x6F, "小键盘 /");
            Key(85, 0x6A, "小键盘 *");
            Key(86, 0x6D, "小键盘 -");
            Key(87, 0x6B, "小键盘 +");
            Key(88, -1, "小键盘 Enter");
            Key(99, 0x6E, "小键盘 .");
            Key(100, 0xE2, "非美式反斜杠");
            Key(101, 0x5D, "应用菜单");
            Key(102, -1, "键盘电源");
            // USBHost_t36 将 E0 到 E7 映射到 103 到 110。这些位置不再映射 F13 到 F19。
            Key(103, 0xA2, "左 Ctrl");
            Key(104, 0xA0, "左 Shift");
            Key(105, 0xA4, "左 Alt");
            Key(106, 0x5B, "左 Win");
            Key(107, 0xA3, "右 Ctrl");
            Key(108, 0xA1, "右 Shift");
            Key(109, 0xA5, "右 Alt");
            Key(110, 0x5C, "右 Win");
            VirtualKeys[0x11] = 103;
            VirtualKeys[0x10] = 104;
            VirtualKeys[0x12] = 105;
            for (int n = 20; n <= 24; ++n) Key(91 + n, 0x6F + n, "F" + n);
            Key(116, 0x2B, "执行键");
            Key(117, 0x2F, "帮助键");
            Key(118, -1, "菜单键");
            Key(119, 0x29, "选择键");
            Key(120, -1, "停止键");
            Key(121, -1, "重做键");
            Key(122, -1, "撤销键");
            Key(123, -1, "剪切键");
            Key(124, -1, "复制键");
            Key(125, -1, "粘贴键");
            Key(126, -1, "查找键");
            Key(127, 0xAD, "静音键");
            Key(128, 0x01, "鼠标左键");
            Key(129, 0x02, "鼠标右键");
            Key(130, 0x04, "鼠标中键");
            Key(131, 0x05, "鼠标侧键 4");
            Key(132, 0x06, "鼠标侧键 5");
            Key(133, -1, "滚轮上滚");
            Key(134, -1, "滚轮下滚");

            // 本机 settings.cfg 的 73 条键鼠记录。5 和侧键 4 各自合并点按与长按。
            Hints[26] = "前进"; Hints[4] = "向左"; Hints[22] = "后退"; Hints[7] = "向右";
            Hints[104] = "冲刺"; Hints[44] = "跳跃";
            Hints[6] = "切换蹲伏"; Hints[103] = "按住蹲伏";
            Hints[128] = "攻击"; Hints[129] = "切换瞄准"; Hints[130] = "标记";
            Hints[131] = "选择投掷物，长按打开轮盘"; Hints[132] = "战术技能（副键）";
            Hints[133] = "前进（副键）"; Hints[134] = "跳跃（副键）";
            Hints[20] = "战术技能"; Hints[29] = "终极技能"; Hints[25] = "近战";
            Hints[9] = "交互 / 拾取"; Hints[21] = "换弹";
            Hints[30] = "选择第 1 槽"; Hints[31] = "选择第 2 槽"; Hints[32] = "收起";
            Hints[5] = "切换模式"; Hints[17] = "检视";
            Hints[34] = "使用治疗物品，长按打开轮盘"; Hints[11] = "额外角色动作";
            Hints[16] = "地图"; Hints[43] = "背包"; Hints[12] = "背包（副键）";
            Hints[41] = "游戏菜单"; Hints[40] = "队伍文字聊天";
            string[] extraHints = {
                "医疗箱", "小型护盾电池", "大型护盾电池", "凤凰治疗包",
                "备用交互", "按键说话", "交流轮盘", "脚本动作 7", "脚本动作 6",
                "控制台", "音频错误标记", "音频错误标记", "开发截图", "开发截图"
            };
            for (int i = 0; i < ExtraKeys.Length; ++i) Hints[ExtraKeys[i]] = extraHints[i];
            string[] observerHints = {
                "队员 1", "队员 2", "队员 3", "锁定镜头高度", "切换平滑镜头", "添加标注",
                "切换地图队名显示", "击杀王", "上一名玩家", "最近的敌人", "上一支队伍",
                "切换模式", "下一支队伍", "最后的攻击者", "下一名玩家", "最近的玩家",
                "切换玩家标签显示", "切换高亮显示", "拉远跟随镜头", "拉近跟随镜头",
                "切换界面显示", "切换自由镜头", "切换跟随镜头锁定", "切换安全区侦察显示", "切换击杀信息显示"
            };
            for (int i = 0; i < ObserverKeys.Length; ++i) Hints[ObserverKeys[i]] = "观战 · " + observerHints[i];

            Targets[0] = "无输出";
            string[] xbox = { "A", "B", "X", "Y", "LB", "RB", "View", "Menu", "LS 左杆按下", "RS 右杆按下" };
            for (int i = 1; i <= 32; ++i)
                Targets[i] = (i <= xbox.Length ? xbox[i - 1] + " · " : "扩展") + "按钮 " + i;
            Targets[33] = "LT · 按住左扳机"; Targets[34] = "RT · 按住右扳机";
            Targets[35] = "十字键 ↑"; Targets[36] = "十字键 →";
            Targets[37] = "十字键 ↓"; Targets[38] = "十字键 ←";
            Targets[39] = "LB + RB · 按钮 5 + 6";
            Targets[40] = "LT · 切换左扳机";
            Targets[41] = "B · 切换按钮 2";
            Targets[42] = "Menu · 按钮 8 并复位";
            Targets[43] = "左杆 ↑"; Targets[44] = "左杆 →";
            Targets[45] = "左杆 ↓"; Targets[46] = "左杆 ←";
        }

        public static int FromVK(int vk)
        {
            return vk >= 0 && vk < VirtualKeys.Length ? VirtualKeys[vk] : -1;
        }

        public static byte[] Defaults(bool observer)
        {
            byte[] map = new byte[135];
            if (observer)
            {
                for (int i = 0; i < ObserverKeys.Length; ++i) map[ObserverKeys[i]] = (byte)(i + 1);
                return map;
            }
            map[26] = 43; map[7] = 44; map[22] = 45; map[4] = 46;
            map[44] = 1; map[103] = 2; map[6] = ButtonModes.Encode(2, true);
            map[9] = map[21] = 3; map[30] = map[31] = 4; map[ButtonModes.Three]=ButtonModes.TimedY;
            map[20] = map[132] = 5; map[130] = 6; map[29] = 39;
            map[16] = map[40] = 7; map[43] = map[12] = 8; map[41] = 42;
            map[104] = 9; map[25] = 10;
            for (int i = 0; i < ExtraKeys.Length; ++i) map[ExtraKeys[i]] = (byte)(i + 11);
            map[129] = 40; map[128] = 34;
            map[34] = map[82] = 35; map[131] = map[79] = 36;
            map[11] = map[81] = 37; map[5] = map[17] = map[80] = 38;
            return map;
        }

        private static int TravelIndex(int source)
        {
            switch (source)
            {
                case 26: return 0; // W
                case 4: return 1;  // A
                case 22: return 2; // S
                case 7: return 3;  // D
                default: return -1;
            }
        }

        private static int Hid(float value)
        {
            if (value <= -1f) return 0;
            if (value >= 1f) return 1023;
            float offset = value * (value < 0 ? 512f : 511f);
            return 512 + (int)Math.Round(offset, MidpointRounding.AwayFromZero);
        }

        internal static double Compensate(double length,int value)
        {
            if (length<=0 || length>=1 || value==0) return length;
            return length + value*.001*(1-length);
        }
        internal static void Shape(int[] cfg, bool right, float x, float y, int[] output, int offset, Profile profile=null)
        {
            int p = right ? 9 : 6, sensitivity = right ? 18 : 17;
            float gain = cfg.Length > sensitivity ? cfg[sensitivity] * 0.01f : 1f;
            x *= gain;
            y *= gain;
            float r = (float)Math.Sqrt(x * x + y * y);
            float inner = cfg[p] * 0.01f, outer = cfg[p + 1] * 0.01f;
            if (r <= inner || r == 0f)
            {
                output[offset] = output[offset + 1] = 512;
                return;
            }
            float length = 1f;
            if (r < outer)
            {
                length = (r - inner) / (outer - inner);
                if (cfg[p + 2] != 100) length = (float)Math.Pow(length, cfg[p + 2] * 0.01f);
            }
            if (right && profile!=null) length=(float)MouseModel.Custom(profile,length);
            int index=right?20:19;
            if(cfg.Length>index) length=(float)Compensate(length,cfg[index]);
            float scale = length / r;
            output[offset] = Hid(x * scale);
            output[offset + 1] = Hid(y * scale);
        }

        // Preserve callers that supply only the two original STICKS3 latches.
        public static int[] Evaluate(int[] cfg, byte[] map, bool[] held, int[] travel, bool toggleLT, bool toggleB, bool observer=false)
        {
            ulong latched = (toggleLT ? ButtonModes.Bit(33) : 0) | (toggleB ? ButtonModes.Bit(2) : 0);
            return Evaluate(cfg, map, held, travel, latched, observer);
        }

        internal static int[] Evaluate(int[] cfg, byte[] map, bool[] held, int[] travel, ulong latched, bool observer=false, float[] previewDepth=null)
        {
            ulong actions = 0;
            bool reset = false;
            float[] dir = new float[4]; // 上、右、下、左，同方向取最大值
            for (int s = 4; s < Sources.Length; ++s)
            {
                int target = map[s];
                if (target == 0) continue;
                bool pressed = held[s];
                if (target >= 43 && target <= 46)
                {
                    int i = observer ? -1 : TravelIndex(s);
                    float value = pressed ? 1f : 0f;
                    if (i >= 0)
                    {
                        if (cfg[13 + i] == 65535 || travel == null || travel[i] <= 0 || cfg[2 + i] <= 0) continue;
                        value = previewDepth == null ? Math.Min(1f, (float)travel[i] / cfg[2 + i]) : previewDepth[i];
                    }
                    dir[target - 43] = Math.Max(dir[target - 43], value);
                    continue;
                }
                if (!pressed) continue;
                if (target <= 39) actions |= ButtonModes.Bit(target);
                else if (target == 42) { actions |= ButtonModes.Bit(8); reset = true; }
            }
            if (!reset) actions |= latched;
            int buttons = unchecked((int)actions);
            if ((actions & ButtonModes.Bit(39)) != 0) buttons |= (1 << 4) | (1 << 5);
            bool lt = (actions & ButtonModes.Bit(33)) != 0;
            bool rt = (actions & ButtonModes.Bit(34)) != 0;
            int hat = (int)(actions >> 34) & 15;
            int hx = ((hat >> 1) & 1) - ((hat >> 3) & 1);
            int hy = ((hat >> 2) & 1) - (hat & 1);
            int[] result = { buttons, HatAngles[4 + 3 * hy + hx], lt ? 1 : 0, rt ? 1 : 0, 512, 512 };
            if (!reset) Shape(cfg, false, dir[1] - dir[3], dir[2] - dir[0], result, 4);
            return result;
        }

        public static int[] Mouse(int[] cfg, int dx, int dy, int us){return Mouse(cfg,dx,dy,us,null);}
        internal static int[] Mouse(int[] cfg, int dx, int dy, int us, Profile profile)
        {
            int[] result = new int[2];
            MouseInto(cfg,dx,dy,us,result,profile);
            return result;
        }
        internal static void MouseInto(int[] cfg,int dx,int dy,int us,int[] result,Profile profile=null)
        {
            if (us <= 0 || cfg[0] <= 0 || cfg[1] <= 0) { result[0]=result[1]=512;return; }
            float ratio = 25400000f / ((float)cfg[0] * cfg[1] * us);
            Shape(cfg, true, dx * ratio, dy * ratio, result, 0,profile);
        }
    }
}
