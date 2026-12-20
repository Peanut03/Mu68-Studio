# Mu68 Studio

Mu68 Studio 将接在 Teensy 4.1 上的 USB 键盘和鼠标映射为 Windows 手柄输入。支持自定义按键、磁轴键盘行程校准、摇杆曲线与滤波，并可在手柄布局上实时检查输出。

当前版本为 **Studio 4.2.1**，配套固件为 **4.2.0**。

## 快速使用

1. 下载并解压项目，在 64 位 Windows 上运行 `outputs/Mu68-Studio-4.2.1/Mu68-Studio.exe`。
2. **本地预览或校准**时，把键鼠直连电脑。在「按键映射」和「双摇杆」中调整参数，再进入「输入测试」预览。
3. **实机测试**时，用 Micro-USB 数据线将 Teensy 接到电脑，把键盘和鼠标接收器插到板子的 USB Host 扩展坞。使用已配对的加密串口版固件连接 Studio，先临时应用，再通过「板端监测」检查输出，确认后保存。

详见[图文手册](outputs/Mu68-Studio-4.2.1/使用说明.md)。磁轴行程读取需要匹配的[键盘协议](outputs/Mu68-Studio-4.2.1/协议模板)。

## 源码

[Windows 客户端](outputs/Mu68-Studio-4.2.1/app-source) · [加密串口版固件和测试](outputs/Mu68-Studio-4.2.1/source) · [无串口版固件](outputs/Mu68-4.2.1-Gamepad)

重新编译需自行准备 .NET Framework 4.8、GCC、Python 和 Teensy 工具链。仓库不含个人配对密钥、配置备份或外部烧录工具。内置烧录功能会核对目标板号，请勿直接烧录 `app-source` 下的固件模板。
