# IP + WiFi 一键切换

Windows 下按「上网 / 局域网」两类预设一键切换 **IP 地址、DNS 和对应 WiFi** 的小工具。
典型用途：在公司 WiFi（自动获取 IP，可上网）与设备局域网 WiFi（固定 IP，直连 PLC 等设备）之间快速切换。

仓库里有两个版本，均基于 MIT 协议开源：

| 版本 | 目录 / Release | 形态 | 运行要求 |
|---|---|---|---|
| **v2.0.0（推荐）** | `v2.0.0-gui/` · Release v2.0.0 | C# WinForms 单文件 exe（30–36 KB，无常驻进程，带帮助界面） | Windows 7/10/11，自带 .NET Framework 4.0+ |
| **v1.0.0（命令行版）** | `v1.0.0-cli/` · Release v1.0.0 | PowerShell 控制台菜单 | Windows 7/10/11，自带 PowerShell 5.1 |

两个版本**共用同一套配置文件格式**，可直接互换。

## 功能

- 两类 WiFi 预设：
  - `[INTERNET]` 可上网的 WiFi：统一自动获取 IP 和 DNS（DHCP）
  - `[LAN]` 局域网 WiFi：每条各自独立的静态 IP 与子网掩码
- 选项 1 / 2 通过名字绑定到对应类别的一条 WiFi；可在界面/菜单里按名称或编号切换
- 列出系统所有网卡，可选择要修改 IP 的目标网卡
- **IP 冲突预检 + 复检**：连上目标 WiFi 后用 ARP 探测预设 IP 是否已被别的设备占用，避免两台设备同 IP；可开关
- **失败自动回滚**：改 IP / 连 WiFi / 冲突检测任一步失败，自动恢复切换前的网络设置
- 库密码与 Windows 已保存的 WiFi 配置不同时自动同步（企业版 802.1X WiFi 不覆盖）
- 局域网 ARP 邻居自检、连接进度提示、WiFi 库保存后自动刷新

## 配置文件

两个 ini 文件放在 exe / ps1 同目录：

```ini
;; ip-config.ini —— 绑定与开关
Adapter=WLAN
Wifi1=Your-Office-WiFi      ; [INTERNET] 中的名字
Wifi2=Your-Device-WiFi      ; [LAN] 中的名字
ConflictCheck=1             ; 1=开启冲突预检+复检，0=关闭
```

```ini
;; wifi-library.ini —— WiFi 库（纯数据，无注释无示例）
[INTERNET]
Your-Office-WiFi | your-wifi-password

[LAN]
Your-Device-WiFi | your-device-password | 192.168.0.64 | 255.255.255.0
```

字段用 `|` 分隔，密码里不要出现 `|`。密码可留空（系统已保存该 WiFi 配置时直接连接，不覆盖）。
**注意：配置文件明文保存 WiFi 密码，请勿外发。** 仓库与 Release 中的配置均为脱敏示例。

## 使用

- **GUI 版**：双击 `IP切换.exe`（或 `一键切换IP.bat`），UAC 点「是」；点 ① 上网模式 / ② 局域网模式；F1 打开内置帮助；ESC 或关窗退出。
- **CLI 版**：双击 `一键切换IP.bat`，按菜单 1–6 操作；TAB 刷新，ESC 退出。

## 从源码编译 GUI 版

```bat
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /optimize+ /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /out:IP切换.exe src\IpWifiSwitcher.cs
```

无需 NuGet 或第三方库。

## 注意事项

- 局域网静态模式显示「无 Internet」属正常（无网关/DNS），不影响直连同网段的 PLC 等设备；回公司网络切回 ① 即可。
- ARP 冲突检测依赖设备响应 ARP；若 AP 开启客户端隔离可能无法发现冲突，设置前仍请核对库中的 IP。
- Windows 有时会因信号强弱自动重连其他 WiFi，被切走时重选一次即可。

## 作者

[zcrmain-beep](https://github.com/zcrmain-beep) · MIT License
