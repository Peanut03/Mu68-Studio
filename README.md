# Mu68 Studio

Mu68 Studio 将接在 Teensy 4.1 上的 USB 键盘和鼠标映射为 Windows 手柄输入。支持自定义按键、磁轴键盘行程校准、摇杆曲线与滤波，并可在手柄布局上实时检查输出。

当前版本为 **Studio 4.2.1**，配套固件为 **4.2.0**。

## 快速使用

1. 下载并解压项目，在 64 位 Windows 上运行 `outputs/Mu68-Studio-4.2.1/Mu68-Studio.exe`。
2. **本地预览或校准**时，把键鼠直连电脑。在「按键映射」和「双摇杆」中调整参数，再进入「输入测试」预览。
3. **实机测试**时，用 Micro-USB 数据线将 Teensy 接到电脑，把键盘和鼠标接收器插到板子的 USB Host 扩展坞。使用已配对的加密串口版固件连接 Studio，先临时应用，再通过「板端监测」检查输出，确认后保存。

完整接线步骤、校准方法和界面说明见[图文手册](outputs/Mu68-Studio-4.2.1/使用说明.md)。

## 项目目录

[`outputs/`](outputs) 下有两个版本目录。需要用 Studio 连接板子时，选加密串口版。无串口版只输出手柄信号，无法通过串口连接 Studio。

### [Mu68-Studio-4.2.1/](outputs/Mu68-Studio-4.2.1) · Windows 客户端与加密串口版

| 文件或目录 | 用途 |
| --- | --- |
| [`Mu68-Studio.exe`](outputs/Mu68-Studio-4.2.1/Mu68-Studio.exe) | Windows 客户端，下载解压后直接运行。 |
| [`使用说明.md`](outputs/Mu68-Studio-4.2.1/使用说明.md)、[`使用说明.html`](outputs/Mu68-Studio-4.2.1/使用说明.html)、[`插图/`](outputs/Mu68-Studio-4.2.1/插图) | 在线阅读 Markdown 手册，离线用浏览器打开 HTML。插图目录存放操作截图。 |
| [`协议模板/`](outputs/Mu68-Studio-4.2.1/协议模板) | 磁轴键盘行程协议示例，含单键上报和四键整帧两种格式。适配新键盘先读[导入说明](outputs/Mu68-Studio-4.2.1/协议模板/导入说明.md)。 |
| [`app-source/`](outputs/Mu68-Studio-4.2.1/app-source) | C# 客户端源码和内嵌资源。程序入口为 `Studio.cs`，编译脚本为 `compile.ps1`。 |
| [`source/Mu68VgnStudio/`](outputs/Mu68-Studio-4.2.1/source/Mu68VgnStudio) | Teensy 固件主程序。按键映射见 `PadMapping.h`，摇杆算法见 `StickEngine.h`，加密通信见 `SecureLine.h`。 |
| [`source/`](outputs/Mu68-Studio-4.2.1/source) | USB 输入与手柄输出代码、固件构建脚本 `build.py` 和产物校验脚本 `verify.py`。 |
| [`source/tests/`](outputs/Mu68-Studio-4.2.1/source/tests)、[`LinkTest.cs`](outputs/Mu68-Studio-4.2.1/LinkTest.cs) | 前者测试行程、按键、滤波和设备重连等功能，后者配合模拟设备测试加密通信。 |

### [Mu68-4.2.1-Gamepad/](outputs/Mu68-4.2.1-Gamepad) · 无串口版

| 文件或目录 | 用途 |
| --- | --- |
| [`prepare.py`](outputs/Mu68-4.2.1-Gamepad/prepare.py) | 从同级 Studio 版本目录同步共用代码，生成无串口版源码。重新运行前请备份手动修改。 |
| [`source/`](outputs/Mu68-4.2.1-Gamepad/source) | 无串口版固件源码及对应的 `build.py`、`verify.py`。 |

## 构建与烧录

客户端编译需要 .NET Framework 4.8 和 GCC。固件构建需要 Python 和 Teensy 工具链，脚本默认从仓库根目录的 `work/local/` 读取工具链。

仓库不含个人配对密钥、配置备份或外部烧录工具。内置烧录功能会核对目标板号，**请勿直接烧录 `app-source` 下的固件模板**。
