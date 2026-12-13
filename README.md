# USB 安全锁 · usb-lock-key

把一块普通 U 盘变成电脑的钥匙：**插着就是普通电脑，拔掉立刻蓝屏，开机没插就假装硬盘坏了。**

一个 `UsbLock.exe`（约 38 KB），不联网、不上传、不加密你的任何文件。全部逻辑写在一个 C# 文件里，用系统自带的编译器就能构建。

> **只想用、不想看代码？** 去 [Releases](https://github.com/mingyu6666/usb-lock-key/releases) 下载压缩包，解压双击即可。完整步骤见 [下载与安装说明](docs/下载与安装说明.md)。
>
> **先看视频也行**：[演示录像 usb-lock-guide.mp4](https://github.com/mingyu6666/usb-lock-key/releases/download/v2.1/usb-lock-guide.mp4)（9 分 23 秒，19 MB，从安装到拔盘锁定全过程）。

![拔盘蓝屏](docs/img/lock-bsod.png)

## 它做什么

| 状态 | 电脑表现 |
| --- | --- |
| 插着钥匙 | 一切正常，看不出区别（托盘里有个小锁图标） |
| 用着用着拔掉 | 立刻全屏蓝屏：`:(` + "你的电脑遇到问题，需要重新启动" + `INACCESSIBLE_BOOT_DEVICE`；百分比缓慢爬到 4~5% 卡住，像真的在写 dump。插回去 2 秒内自动恢复 |
| 开机没插钥匙 | 黑屏 `Reboot and Select proper Boot device`，像硬盘坏了 |
| 忘记带盘 | 锁定画面上 `Ctrl+Alt+Shift+F12` 输密码，临时放行 15 分钟 |
| U 盘丢了 | 同一处输**恢复码**，解绑旧盘、换新盘 |

![开机伪装](docs/img/boot-error.png)

三条设计原则：

1. **不改引导、不锁账户、不删文件**。只是一个全屏置顶窗口 + 一条启动项，随时可逆。
2. **关掉保护必须插着钥匙**。停用、换钥匙、改密码、卸载四个操作都要求"当前钥匙 U 盘在电脑上"，光知道密码关不掉。
3. **永远留逃生口**。任务管理器能结束进程、安全模式不加载启动项、恢复码可解绑、开机画面还能定时自动放行。

## 构建

Windows 自带 .NET Framework 编译器即可，无需 Visual Studio：

```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe `
  /win32manifest:app.manifest /out:UsbLock.exe `
  /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll UsbLock.cs
```

源码是 UTF-8（带 BOM），用 UTF-8 保存再用 csc 编译，中文不会乱码。

运行环境：Windows 7 SP1 及以上，.NET Framework 4.0+（这几代系统自带）。

## 使用

1. 双击 `UsbLock.exe`。若提示"Windows 已保护你的电脑"，点"更多信息 → 仍要运行"（无签名程序）。
2. 向导三步：设密码 → 插上要当钥匙的 U 盘并选中它 → 勾选保护方式。
3. 点"完成设置并启用"，程序复制自身到 `%LOCALAPPDATA%\UsbLock\` 并写入 `HKCU\...\Run\UsbLockGuard`。
4. **最后弹出的恢复码 `XXXX-XXXX-XXXX` 必须存好**，只显示这一次。

![首次设置](docs/img/setup.png)

![恢复码](docs/img/recovery-code.png)

## U 盘丢了怎么办

1. **恢复码（推荐）**：锁定画面 `Ctrl+Alt+Shift+F12` → 输恢复码 → 回车 → 确认"解除旧钥匙绑定" → 面板里绑新盘。旧盘从此失效。
2. **只是忘带**：同处输密码，临时 15 分钟。
3. **盘和码都丢了**：重启进安全模式（不加载启动项）→ 删 `%LOCALAPPDATA%\UsbLock` → 注册表 `Run` 删 `UsbLockGuard`。等于卸载重装。
4. 随时可强退：`Ctrl+Alt+Del` → 任务管理器 → 结束 `UsbLock.exe`。

## 配置

`%LOCALAPPDATA%\UsbLock\config.ini`

```ini
passwordhash=<SHA256>
recoveryhash=<SHA256>
keyvolume=7CF3A94B      ; 钥匙 U 盘的卷序列号；留空 = 未绑钥匙（不锁屏）
keylabel=KINGSTON
enabled=1
bootscreen=1            ; 开机是否显示故障画面
lockonunplug=1          ; 拔盘是否立即锁定
bootstyle=bios          ; bios / bsod
lockstyle=bsod          ; bsod / lock
unlockminutes=15
autoexitseconds=600     ; 开机画面自动放行的秒数，0 = 不放行
pauseuntil=
```

钥匙靠 U 盘的**卷序列号**识别：换 USB 口、改盘符、改卷标都还认；格式化后序列号会变，需要重新绑定。

## 边界

- 只对**安装它的那个 Windows 账户**生效，同机其他账户登录看不到锁。
- 开机自启是登录后触发的，会先闪一下桌面（1~3 秒）才被盖住。要做到第一帧就报错得替换系统外壳，风险太大，没做。
- **只给电脑主人自己用。** 装到公司电脑、学校机房或别人的机器上，性质就是破坏而不是保护了；限制他人使用设备在很多地方是违规的。

## 文件

```
UsbLock.cs            全部源码（界面、托盘守护、蓝屏/BIOS 两种皮肤、恢复码）
app.manifest          DPI 声明，保证全屏铺满、中文不虚
docs/使用说明.md      完整说明
docs/使用说明.txt     纯文本版，随压缩包一起发
docs/img/*.png        实际运行截图
```

## License

MIT
