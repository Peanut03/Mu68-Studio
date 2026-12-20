using System;
using System.IO;

namespace Mu68Calibration
{
    internal static class Diagnostics
    {
        static readonly int[] Wasd = { 26, 4, 22, 7 };
        static readonly string[] Fields = { "按钮掩码", "方向帽", "左扳机", "右扳机", "左杆 X", "左杆 Y" };
        static readonly string[] MouseFields = { "右杆 X", "右杆 Y" };

        // ARM 上的 sqrtf/powf 和桌面版浮点运算在舍入边界可能相差一格。
        // 按钮、方向帽和扳机始终精确比较，且所有轴都必须在 HID 量程内。
        static int Compare(string label, long[] actual, int[] expected, string[] names)
        {
            if (actual == null || actual.Length != names.Length || expected.Length != names.Length)
                throw new InvalidDataException(label + " 的返回项数不正确。");
            int difference = 0;
            for (int i=0; i<names.Length; i++)
            {
                long target = expected[i];
                if (names == Fields && i == 0) target = unchecked((uint)expected[i]);
                if (target == actual[i]) continue;
                if (i >= names.Length-2 && actual[i] >= 0 && actual[i] <= 1023 &&
                    Math.Abs(actual[i] - target) == 1)
                {
                    difference = 1;
                    continue;
                }
                throw new InvalidDataException(label + " 的" + names[i] + "不一致，预期 " +
                    target + "，板端返回 " + actual[i] + "。");
            }
            return difference;
        }

        sealed class Checks
        {
            readonly Device device;
            readonly Profile profile;
            public int Count, MaxDiff;

            public Checks(Device d, Profile p)
            {
                device = d;
                profile = p;
            }

            public void Input(bool watch, int key1, int key2, int mask, int[] raw, string label)
            {
                bool[] held = new bool[135];
                if (key1 != 0) held[key1] = true;
                if (key2 != 0) held[key2] = true;
                for (int i=0; i<5; i++) held[i+128] = (mask & (1<<i)) != 0;
                byte[] map = watch ? profile.Observer : profile.Player;
                int[] cfg = profile.V;
                if (raw == null)
                {
                    raw = new int[4];
                    if (!watch)
                        for (int i=0; i<4; i++) raw[i] = held[Wasd[i]] ? cfg[2+i] : 0;
                }
                // !TEST 为每个快照创建新的 Mapper。合并相同切换动作后只触发一次。
                var latches = new ButtonLatches();
                latches.Update(map, held, observer: watch, crouchSupported: device.CrouchSupported,adsCancel: device.AdsCancelSupported);
                int[] expected = Pad.Evaluate(cfg, map, held, raw, latches.Output(0), watch);
                long[] actual = device.Test(watch, key1, key2, mask, raw);
                MaxDiff = Math.Max(MaxDiff, Compare((watch ? "观战 · " : "玩家 · ") + label, actual, expected, Fields));
                Count++;
            }

            public void Motion(int x, int y, int us)
            {
                int[] expected = Pad.Mouse(profile.V, x, y, us, profile.Inverse?profile:null);
                long[] actual = device.Move(x, y, us);
                string label = "鼠标 (" + x + ", " + y + ") / " + us + " 微秒";
                MaxDiff = Math.Max(MaxDiff, Compare(label, actual, expected, MouseFields));
                Count++;
            }
        }

        // 仅读取当前配置并请求固件计算独立输入快照，不修改设备模式或活动锁存。
        public static string Run(Device d)
        {
            if (d == null) throw new InvalidOperationException("请先连接 Teensy。");
            Profile p = d.Read();
            if(d.RampSupported)RampTrace.Verify(p.Ramp,d.RampTest());
            if(p.SignedRc){
                var trace=d.RcTest();var input=new[]{0,2,2,2,2,4,4,2,-2,-2,0,0,0,0,0,0,0,0};
                var simulation=new MouseModel();
                for(int t=0;t<input.Length;t++)
                    if(Math.Abs(trace[t]-simulation.Step(p,input[t],0,1000)[0])>1)
                        throw new InvalidDataException("RC 板端响应与本地模拟不一致，帧 "+t);
            }
            var checks = new Checks(d, p);
            // 不发送数字键码，单独检查轴体从松开到按到底的 4 × 41 个读数。
            for (int i=0; i<4; i++) for (int n=0; n<=40; n++)
            {
                int[] depth = new int[4];
                depth[i] = n;
                checks.Input(false, 0, 0, 0, depth, "WASD"[i] + " 行程 " + n);
            }
            int[,] pairs = {
                {26,4}, {26,7}, {22,4}, {22,7}, {26,22}, {4,7},
                {26,104}, {26,44}, {26,103}, {104,44}, {103,44}, {6,44},
                {6,103}, {6,41}, {9,21}, {20,29}, {41,26}, {41,43}, {82,79}, {80,81}, {82,81}, {79,80}
            };
            int[,] mixed = {
                {26,1}, {26,2}, {4,3}, {7,3}, {20,4}, {41,2}, {44,8}, {103,16}
            };
            foreach (bool watch in new bool[]{ false, true })
            {
                // USB 用法 0 至 3 表示空位或错误状态。其余 124 个键逐一检查。
                for (int k=4; k<128; k++) checks.Input(watch, k, 0, 0, null, Pad.Sources[k]);
                // 包括全松开和五个按键的全部组合。!TEST 不传滚轮脉冲。
                for (int mask=0; mask<32; mask++)
                    checks.Input(watch, 0, 0, mask, null, "鼠标按键掩码 " + mask);
                for (int i=0; i<pairs.GetLength(0); i++)
                {
                    int a=pairs[i,0], b=pairs[i,1];
                    checks.Input(watch, a, b, 0, null, Pad.Sources[a] + " + " + Pad.Sources[b]);
                }
                for (int i=0; i<mixed.GetLength(0); i++)
                {
                    int k=mixed[i,0], mask=mixed[i,1];
                    checks.Input(watch, k, 0, mask, null, Pad.Sources[k] + " + 鼠标掩码 " + mask);
                }
            }
            // !MOVE 计算单段位移，不经过真实硬件的多帧平滑缓存。
            int beforeMotion = checks.Count;
            checks.Motion(0, 0, 1000);
            foreach (int us in new int[]{1000, 8000})
            foreach (int speed in new int[]{1, 5, 10, 25, 50, 100})
            {
                for (int x=-1; x<=1; x++) for (int y=-1; y<=1; y++)
                    if (x != 0 || y != 0) checks.Motion(x*speed, y*speed, us);
            }
            return checks.Count + " 项通过 · 行程 164 · 两套键鼠映射 " + (beforeMotion-164) +
                   " · 鼠标移动 " + (checks.Count-beforeMotion) + " · 轴值最大偏差 " + checks.MaxDiff + " 格 · 不含滚轮"+
                   (d.RampSupported?" · 左杆 32 帧过渡通过":"")+(p.SignedRc?" · RC 18 帧通过":"");
        }
    }
}
