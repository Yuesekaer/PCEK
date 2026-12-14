# Windows 便携包的第三方组件

PCEK 本身采用 [MIT 许可证](./LICENSE)。接收器使用独立的 Android Debug Bridge（ADB）进程支持 USB 连接。下列第三方文件保留原有许可。

| 文件 | 来源 |
| --- | --- |
| `platform-tools/adb.exe` | [Android Open Source Project · ADB](https://android.googlesource.com/platform/packages/modules/adb/+/refs/heads/main/Android.bp) |
| `platform-tools/AdbWinApi.dll` | [Android Open Source Project · Windows USB API](https://android.googlesource.com/platform/development/+/master/host/windows/Android.bp) |
| `platform-tools/AdbWinUsbApi.dll` | [Android Open Source Project · Windows USB API](https://android.googlesource.com/platform/development/+/master/host/windows/Android.bp) |

三个文件均取自 [Google Android SDK Platform-Tools 37.0.1 for Windows](https://developer.android.com/tools/releases/platform-tools)，构建号 15733141，未经修改。

ADB 主模块和上述 Windows USB 接口模块的上游许可为 [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0)。ADB 的其他依赖分别适用各自的条款。[Android SDK 许可协议](https://developer.android.com/studio/terms) 第 3.4、3.5 条区分 SDK 和开源组件的使用及分发条件。

Windows ZIP 内的 `platform-tools/NOTICE.txt` 是 Google 随该版工具提供的完整原文，包含 Apache License 2.0 全文、`/bin/adb` 的版权声明及其他组件的许可。该文件覆盖整套平台工具，其中部分组件未随 PCEK 分发。
