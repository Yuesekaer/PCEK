<p align="center">
  <img src="./assets/app-icon-1024.png" width="100" height="100" alt="PCEK">
</p>

<h1 align="center">PCEK · PC Emergency Keyboard</h1>

<p align="center"><strong>把 Android 手机变成 Windows 电脑的应急键盘。</strong></p>
<p align="center">
  <a href="#下载">下载</a> ·
  <a href="#界面演示">界面演示</a> ·
  <a href="#连接方法">连接方法</a> ·
  <a href="#键盘怎么用">键盘怎么用</a>
</p>

当你在学校的机房上课的时候，但你发现你心仪的位置就就剩下了一个孤零零的鼠标，或者键盘已经严重损毁，

怎么办？你问老师，大概率让你换位置，可那是你心仪的位置，你的好朋友都在这里，你走了就真的流放岭南发配宁古塔就此成为孤家寡人了∑(ﾟДﾟノ)ノ，

但没键盘，怎么上课？你干坐着容易被老师扬了，会被被同学当joker，你的学分也要变成滚木飞走了，

这该如何是好？

你可能会想能不能拿手机当键盘，用蓝牙连接一下（当然，本软件包含此功能），很多拿手机当键盘的软件都是以蓝牙方式链接——拜托，连键盘都能不翼而飞的机房电脑，它真的支持蓝牙吗？

难道...难道就没有办法了吗？

你就只能耻辱的拿着输入法的软键盘拿鼠标打字吗？

可这效率太捉急了，还是容易被老师谈笑间你灰飞烟灭，被同学当joker，学分变成滚木一去不回来...

难道，就没有办法了吗？55555我还是什么都做不到（密码正确）

诶呀算啦~~把你仅存的鼠标和输入法的软键盘用在更适合的地方——————当做你下载本工具的垫脚石吧（此处删除魔法少女变身;其实也可以把PC接收器的压缩包提前放手机上连上电脑直接把手机当U盘用直接一气呵成）~

PCEK 堂堂登场！

键盘临时用不了时，用手机接着操作电脑。PCEK 提供 87 键和 61 键两种横屏布局，支持单指组合键、符号层和明暗主题。

## 下载

在本仓库的 [**Releases**](https://github.com/Yuesekaer/PCEK/releases/latest) 中打开最新版本。手机需要 Android 9 或更高版本，电脑端适用于 Windows 10 / 11，使用 .NET Framework 4.8。

| 下载文件 | 用途 |
| --- | --- |
| `PCEK-2.0.3.apk` | 在 Android 手机上安装。只用蓝牙时下载这个文件即可。 |
| `PCEK-2.0.3-Windows.zip` | 局域网或 USB 连接使用。已包含 ADB，完整解压后运行 `PCEK.exe`。 |

**从 2.0.2 升级**　Android 版更换了包名，安装后会与旧版共存，设置需重新填写。使用局域网或 USB 时，请同步更新 Windows 接收器。

## 界面演示

**87 键 · 白日模式**　方向键、导航键和 F1–F12 都能直接点按。

<p align="center">
  <a href="./assets/screenshots/keyboard-87.png"><img src="./assets/screenshots/keyboard-87.png" width="100%" alt="白日模式下的 87 键横屏键盘，右侧为导航键和独立方向键"></a>
</p>

**61 键 · 黑夜模式**　按键更宽，按住 <kbd>Fn</kbd> 就能用键帽右上角标黄的功能。

<p align="center">
  <a href="./assets/screenshots/keyboard-61.png"><img src="./assets/screenshots/keyboard-61.png" width="100%" alt="黑夜模式下的 61 键横屏键盘，黄色标记为 Fn 层功能"></a>
</p>

\*演示中键盘顶部的那个黄的像一圈typec的在连接成功后会变成绿色哦~

**Android 首页与 Windows 接收器**

<p align="center">
  <a href="./assets/screenshots/android-home.png"><img src="./assets/screenshots/android-home.png" width="32%" alt="Android 首页的蓝牙 HID、ADB 转发、局域网和全屏输入法四个选项"></a>
  <a href="./assets/screenshots/windows-receiver.png"><img src="./assets/screenshots/windows-receiver.png" width="64%" alt="Windows 接收器在局域网模式下显示电脑地址、端口和配对令牌"></a>
</p>

图中的地址和令牌仅作示例。连接时请以自己电脑上显示的内容为准。

## 连接方法

| 前置条件 | 手机端选择 | 电脑端准备 |
| --- | --- | --- |
| 手机支持模拟蓝牙键盘，电脑有蓝牙 | 蓝牙 HID | 打开蓝牙设置 |
| 手机和电脑在同一个可信局域网 | 局域网 | 运行接收器 |
| 有一根能传数据的 USB 线 | ADB 转发 | 运行接收器，切换到「USB/ADB」 |
| 正在手机上使用远程控制工具 | 全屏输入法 | 由远程控制工具传递输入 |

### 蓝牙 HID

1. 在手机上选「蓝牙 HID」，点「开始键盘」。
2. 点键盘顶部的 **⋯ → 配对**，允许电脑发现手机。
3. 在 Windows 的蓝牙设置中添加设备，选择手机并确认配对。

用完后，点键盘顶部的 **⋯ → 停用键盘**，或在首页点 **蓝牙 HID → 停用蓝牙键盘**。手机蓝牙会保持开启，已配对的设备也会保留。下次在「蓝牙 HID」里点「启用蓝牙键盘」即可。

部分手机系统没有提供蓝牙 HID 功能。遇到这种情况，可以试试局域网。

### 局域网

1. 在电脑上打开接收器，找到窗口里的电脑地址、端口和 6 位配对令牌。
2. 手机上选「局域网」。如果没有自动发现电脑，手动填写地址和端口，默认端口为 `9090`。
3. 填入接收器显示的令牌，点「保存并开始」。点键盘顶部的 **⋯** 可以查看连接状态。

只在可信网络里运行接收器。使用结束后可在接收器中点「停止」，或从托盘菜单退出。

### USB 数据线

1. 完整解压 Windows 压缩包，保留 `PCEK.exe` 同目录下的 `platform-tools` 文件夹。接收器会自动查找其中的 ADB，无需另行下载。
2. 在手机上开启 USB 调试，通过数据线连接自己的电脑并确认授权。
3. 接收器切换到「USB/ADB」，手机选「ADB 转发」，点「开始键盘」。

### 全屏输入法

在手机上选「全屏输入法」，按提示启用并选择 PCEK。在远程控制应用的文本框中调出键盘即可输入。这个模式只提供手机输入法，电脑连接和快捷键支持取决于远程控制应用。

## 键盘怎么用

- **87 键**保留独立方向键、导航键和 F1–F12。编辑文档、切换窗口时可以直接点按。
- **61 键**给主键区留出更多空间。按住 <kbd>Fn</kbd> 后，<kbd>I</kbd>、<kbd>J</kbd>、<kbd>K</kbd>、<kbd>L</kbd> 分别对应 ↑、←、↓、→。
- 点顶部的 **⋯** 可以切换布局、打开符号层、翻转键盘或重连。如果电脑上的修饰键一直处于按下状态，点「释放」。

局域网和 ADB 模式需要 Windows 接收器正在运行，无法用于 BIOS / UEFI 或发送 <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Del</kbd>。

## 源码

[Android 端](./app/) 使用 Java，[Windows 接收器](./pc/EmergencyKeyReceiver/) 使用 C# 和 Windows Forms。

## 许可证

PCEK 采用 [MIT 许可证](./LICENSE)，版权归 Yuesekaer 所有。Windows 便携包中的 ADB 和相关组件按各自的许可证分发，详见 [第三方声明](./THIRD_PARTY_NOTICES.md)。
