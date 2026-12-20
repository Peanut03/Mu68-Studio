using System;

namespace Mu68Calibration
{
    // 输入仅为调用方提供的 RAWKEYBOARD 数据，不注册设备或读取系统状态。
    internal static class KeyboardSource
    {
        const int E0 = 2, E1 = 4;

        // Windows Scan 1 -> Pad.Sources，按实体位置匹配，不随输入法或 Num Lock 变化。
        // https://learn.microsoft.com/windows/win32/inputdev/about-keyboard-input#scan-codes
        // 0x2B 同时代表 HID 49 / 50，按 Mu68 的美式反斜杠处理。
        static readonly byte[] Plain = {
            //    0    1    2    3    4    5    6    7    8    9    A    B    C    D    E    F
            /*0*/ 0,  41,  30,  31,  32,  33,  34,  35,  36,  37,  38,  39,  45,  46,  42,  43,
            /*1*/20,  26,   8,  21,  23,  28,  24,  12,  18,  19,  47,  48,  40, 103,   4,  22,
            /*2*/ 7,   9,  10,  11,  13,  14,  15,  51,  52,  53, 104,  49,  29,  27,   6,  25,
            /*3*/ 5,  17,  16,  54,  55,  56, 108,  85, 105,  44,  57,  58,  59,  60,  61,  62,
            /*4*/63,  64,  65,  66,  67,  83,  71,  95,  96,  97,  86,  92,  93,  94,  87,  89,
            /*5*/90,  91,  98,  99,  70,   0, 100,  68,  69
        };

        // 有的设备将 Pause 的 E1 1D 45 拆成两份报告，第一份不是真实的 Ctrl。
        // 前缀仅在这一次前台测试内保留，下一份无关报告会使前缀失效。
        internal static int Decode(int scan, int flags, int vk, ref bool pausePrefix)
        {
            bool previous = pausePrefix;
            pausePrefix = (flags & (E0 | E1)) == E1 && scan == 0x1D;
            if (previous && (flags & (E0 | E1)) == 0 && scan == 0x45) return 72;
            return Decode(scan, flags, vk);
        }

        internal static int Decode(int scan, int flags, int vk)
        {
            if (scan < 0 || scan >= 0xFF || vk < 0 || vk >= 0xFF) return -1;
            scan &= 0x7F;
            bool extended = (flags & E0) != 0;
            if ((flags & E1) != 0)
                return !extended && (scan == 0x45 || vk == 0x13) ? 72 : -1;
            if (scan == 0)
            {
                if (extended && vk == 0x0D) return 88;
                if (extended && vk == 0x11) return 107;
                if (extended && vk == 0x12) return 109;
                if (vk == 0x03) return 72; // Break
                if (vk == 0x0C) return 93; // Clear
                int code = Pad.FromVK(vk);
                return code >= 4 && code < 128 ? code : -1;
            }
            // Shift + 小键盘有时生成带数字键扫描码的伪 Shift 事件。
            if ((vk == 0x10 || vk == 0xA0 || vk == 0xA1) && scan >= 0x47 && scan <= 0x53)
                return -1;
            if (extended)
            {
                switch (scan)
                {
                    case 0x1C: return 88;  // Keypad Enter
                    case 0x1D: return 107; // Right Ctrl
                    case 0x20: return 127; // Mute
                    case 0x35: return 84;  // Keypad /
                    case 0x37: return 70;  // Print Screen
                    case 0x38: return 109; // Right Alt
                    case 0x45: return 83;  // Num Lock
                    case 0x46: return 72;  // Ctrl + Pause
                    case 0x47: return 74;  // Home
                    case 0x48: return 82;  // Up
                    case 0x49: return 75;  // Page Up
                    case 0x4B: return 80;  // Left
                    case 0x4D: return 79;  // Right
                    case 0x4F: return 77;  // End
                    case 0x50: return 81;  // Down
                    case 0x51: return 78;  // Page Down
                    case 0x52: return 73;  // Insert
                    case 0x53: return 76;  // Delete
                    case 0x5B: return 106; // Left Win
                    case 0x5C: return 110; // Right Win
                    case 0x5D: return 101; // Application
                    case 0x5E: return 102; // Power
                    default: return -1;    // 包括 PrtSc 等组合产生的 E0 2A、E0 36
                }
            }
            if (scan == 0x45 && vk == 0x13) return 72;
            if (scan < Plain.Length && Plain[scan] != 0) return Plain[scan];
            // 固件把 103..110 留给左右修饰键，不能用小键盘等号或 F13..F19 冒充。
            if (scan >= 0x6B && scan <= 0x6E) return 111 + scan - 0x6B;
            if (scan == 0x76 && vk == 0x87) return 115; // F24 与日文 LANG5 共用扫描码
            return -1;
        }

        // 部分设备没有 Pause 松开报告，调用方可为它单独安排兜底松开。
        internal static bool IsPulse(int source) { return source == 72; }

        static void Check(int scan, int flags, int vk, int expected)
        {
            for (int edge = 0; edge <= 1; edge++)
                if (Decode(scan, flags | edge, vk) != expected)
                    throw new InvalidOperationException(String.Format(
                        "RAWKEYBOARD scan={0:X2} flags={1} vk={2:X2} expected={3}", scan, flags | edge, vk, expected));
        }

        internal static void Verify()
        {
            int[] letters = { 30,48,46,32,18,33,34,35,23,36,37,38,50,49,24,25,16,19,31,20,22,47,17,45,21,44 };
            for (int i = 0; i < 26; ++i) Check(letters[i], 0, 0x41 + i, 4 + i);
            Check(0x11, 0, 0x5A, 26); // AZERTY
            for (int i = 0; i < 10; ++i) Check(i + 2, 0, 0x30 + (i + 1) % 10, 30 + i);
            int[] keypad = { 0x52,0x4F,0x50,0x51,0x4B,0x4C,0x4D,0x47,0x48,0x49,0x53 };
            int[] navVk = { 0x2D,0x23,0x28,0x22,0x25,0x0C,0x27,0x24,0x26,0x21,0x2E };
            int[] navId = { 73,77,81,78,80,-1,79,74,82,75,76 };
            for (int i = 0; i < keypad.Length; ++i)
            {
                int source = i == 0 ? 98 : i == 10 ? 99 : 88 + i;
                Check(keypad[i], 0, i == 10 ? 0x6E : 0x60 + i, source);
                Check(keypad[i], 0, navVk[i], source);
                Check(keypad[i], E0, navVk[i], navId[i]);
                Check(keypad[i], 0, 0x10, -1);
            }
            Check(0x1C, 0, 0x0D, 40); Check(0x1C, E0, 0x0D, 88);
            Check(0x1D, 0, 0x11, 103); Check(0x1D, E0, 0x11, 107);
            Check(0x2A, 0, 0x10, 104); Check(0x36, 0, 0x10, 108);
            Check(0x38, 0, 0x12, 105); Check(0x38, E0, 0x12, 109);
            Check(0x5B, E0, 0x5B, 106); Check(0x5C, E0, 0x5C, 110);
            Check(0x2B, 0, 0xDC, 49); Check(0x56, 0, 0xE2, 100);
            Check(0x35, 0, 0xBF, 56); Check(0x35, E0, 0x6F, 84);
            Check(0x2A, E0, 0x10, -1); Check(0x36, E0, 0x10, -1);
            Check(0x37, 0, 0x6A, 85); Check(0x37, E0, 0x2C, 70);
            Check(0x54, 0, 0x2C, 70); Check(0x46, E0, 3, 72);
            Check(0x45, 0, 0x90, 83); Check(0x45, E0, 0x90, 83);
            Check(0x45, 0, 0x13, 72); Check(0x1D, E1, 0x11, -1);
            Check(0xFF, 0, 0x41, -1); Check(0x1E, 0, 0xFF, -1);
            Check(0x59, 0, 0xBB, -1); Check(0x64, 0, 0x7C, -1);
            Check(0x6B, 0, 0x83, 111); Check(0x76, 0, 0x87, 115);
            Check(0, E0, 0x0D, 88); Check(0, E0, 0x11, 107); Check(0, 0, 0xAD, 127);
            Check(0, 0, 0x01, -1); Check(0, 0, 0x57, 26);
            bool prefix = false;
            if (Decode(0x1D, E1, 0xFF, ref prefix) != -1 ||
                Decode(0x45, 0, 0x90, ref prefix) != 72 ||
                Decode(0x45, 0, 0x90, ref prefix) != 83 ||
                !IsPulse(72) || IsPulse(70) || IsPulse(83))
                throw new InvalidOperationException("Pause / Num Lock");
        }
    }
}
