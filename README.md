# IP + WiFi 一键切换

Windows 下按「上网 / 局域网」两类预设一键切换 **IP 地址、DNS 和对应 WiFi** 的轻量工具。
典型用途：在公司 WiFi（自动获取 IP / DNS）与设备局域网 WiFi（固定 IP 直连 PLC 等设备）之间快速切换。

| 版本 | 目录 | 形态 | 运行要求 |
|---|---|---|---|
| **v2.2.2（推荐）** | `v2.1.0-gui/` | C# WinForms 单文件 exe（约 160 KB，无常驻进程） | Windows 10 / 11（自带 .NET Framework 4.x）；Windows 7 / 8.1 需先安装 .NET Framework 4.0 或更高版本 |
| **v1.0.0（命令行版）** | `v1.0.0-cli/` | PowerShell 控制台菜单 | Windows 8 / 8.1 / 10 / 11 + PowerShell 5.1（依赖 NetAdapter / NetTCPIP 模块） |

两版共用同一套 `ip-config.ini` 与 `wifi-library.ini`。正式 ini 含明文 WiFi 密码，已被 `.gitignore` 忽略；首次运行时自动从同目录的 `*.example.ini` 脱敏模板复制生成。仓库只保留本 README、内置 F1 帮助与审计报告 `docs/AUDIT.md`，不附带分散的 txt 说明。
界面视觉参照 DeepSeek Harness（DSH）的浅色 / 深色设计 token 重做：中性分层、细描边、统一圆角、系统字体与纯色状态标签；没有引入任何 UI 框架或第三方库，仍然是单文件 exe。

## 下载

- **推荐（v2.2.2 压缩包）**：[ip-wifi-switcher-v2.2.2.zip](https://github.com/zcrmain-beep/ip-wifi-switcher/releases/download/v2.2.2/ip-wifi-switcher-v2.2.2.zip) —— 内含 `IP切换.exe`、`ip-config.example.ini`、`wifi-library.example.ini`、`一键切换IP.bat` 与本文件，解压后双击 `IP切换.exe` 即可（首次运行自动从模板生成正式 ini）。
- 所有版本：[GitHub Releases](https://github.com/zcrmain-beep/ip-wifi-switcher/releases)
- 许可：自 v2.2.2 起为 [CC BY-NC-SA 4.0](LICENSE)（署名 / 禁止商用 / 相同方式共享，Copyright © 2026 zcrmain-beep）；v2.2.1 及更早版本曾以 MIT 发布，已发布副本仍按 MIT 有效。

## 界面（v2.2.2）

![深色界面](docs/screenshots/main-dark.png)

- **浅色 / 深色 / 跟随系统** 三档外观，右上角切换，保存到 `ip-config.ini` 的 `Theme`。
- 顶部状态卡：目标网卡、当前 WiFi、IPv4 模式、IPv4 地址 / DNS。
- **悬浮窗模式**：颜色切换左侧的胶囊开关。开启后主窗口隐藏，桌面右下角（任务栏上方）只留一个小型药丸形悬浮开关（分层窗口逐像素 Alpha 抗锯齿，圆角与圆形边缘平滑）：实心圆形滑块在左为上网、在右为局域网，垂直严格居中；**点击药丸任意位置切到另一侧**，**切换过程中显示黄色**，已连上对应模式显示绿色，否则红色。**左键长按（或拖动超过 4px）可拖动药丸**，限制在主显示器工作区（任务栏上方）内，拖动不会触发切换；拖动位置在本次会话内记住（退出悬浮再打开仍在该处，重启恢复默认右下角）。**右键药丸直接退出悬浮模式并恢复主窗口**（不弹窗、进程继续运行）。开关状态保存到 `ip-config.ini` 的 `Floating`，重启后保持；悬浮期间每 5 秒自动刷新状态颜色。
- **采集当前 WiFi 入库**：状态卡「当前 WiFi」右侧的 `+` 图标按钮，把当前已连接的 WiFi 按实际网络状态写入库：
  - 自动获取 IP（DHCP）→ `[INTERNET] 名字 | 密码`；手动静态 IP → `[LAN] 名字 | 密码 | IP | 子网掩码`。
  - 同名条目自动覆盖，并同步更新 ① / ② 绑定；密码优先读取系统明文配置，企业版 / 开放网络 / 加密密钥不可读时留空并日志提示。
  - DNS 不写入库（库格式无 DNS 字段）；检测到手动 DNS 时仅在日志提示。
- **上网模式 / 局域网模式** 两张卡片点一下即切换；已经处于的状态会标「当前」。
- **连接设置**：上网 WiFi、局域网 WiFi、目标网卡在下拉里选择即保存；IP 冲突检测为开关。
- 活动日志显示过程、失败原因与回滚结果；点「**管理 WiFi 库…**」打开内置管理窗口，不再需要外部记事本。
- 「清空日志」按钮位于「管理 WiFi 库…」左侧，直接清空日志文本，无二次确认。
- **内置 WiFi 库管理**：分组列出所有上网 / 局域网 WiFi，支持新增、编辑、删除、密码掩码与显示切换、设置 ① / ② 绑定、导出备份、从文件导入；每行带「复制 / 清空」按钮，IP 与掩码为四段独立输入框（只读 `.` 分隔，支持连续输入 `19216800063` 或粘贴自动拆分、按 `.`/`Tab` 提前跳段、每段 0–255 校验），新增局域网默认 `192.168.0.64 / 255.255.255.0`。点「完成」时原子写回 `wifi-library.ini` 与 `ip-config.ini` 并刷新主窗口；全库重复局域网 IP 会拦截保存，文件在打开期间被外部修改会提示覆盖或重新加载。
- 管理窗口预览：[深色](docs/screenshots/library-dark.png) · [浅色](docs/screenshots/library-light.png)
- 快捷键：`Enter` / `Space` 触发，方向键切换外观与下拉，`Esc` 关闭，`F1` 帮助，`F5` 刷新。
- 浅色预览见 [docs/screenshots/main-light.png](docs/screenshots/main-light.png)。

## 功能与安全行为

- `[INTERNET]` 上网 WiFi：统一 DHCP + 自动 DNS；`[LAN]` 局域网 WiFi：每条各自独立的静态 IP / 掩码。
- 目标网卡必须是无线网卡；无法读取 WiFi（权限 / 位置服务）时明确提示并拒绝切换，不会拿着“未知状态”继续改网络。
- ARP 冲突探测：连上局域网 WiFi 后先尝试预检，设置静态 IP 后再复检；当前网卡还没有目标网段地址时会跳过预检（不写成“通过”），设置后仍复检。可关闭。
- 失败自动回滚：恢复切换前的 IPv4 地址（支持多个地址）、DNS 来源与地址（区分 DHCP / 静态）、默认网关和原 WiFi，并等待原 WiFi 重新连上；不完整时日志明确写「回滚不完整」。
- WiFi 密码：优先使用系统已保存的配置；只有连接失败、库密码不同且能读到系统明文密钥时，才备份旧密码并用库密码重试；仍失败会恢复旧密码。企业版 802.1X 不修改。
- 上网模式在 WiFi 连上后最多等 12 秒获取 IPv4 地址；超时只提示稍后刷新，不因此回滚。
- 配置编码：读取支持 UTF-8（带 / 不带 BOM）与系统 ANSI / GBK；`ip-config.ini` 用 UTF-8 带 BOM 原子写回，并保留未知键与注释。
- 切换期间禁止关闭窗口，Esc / F1 / F5 被忽略，避免中途退出留下半改状态。

## 运行要求与权限（重要）

- 需要管理员权限，程序启动时自动请求 UAC。
- **Windows 11 24H2 及以上**：读取当前 WiFi 还要求系统开启「位置服务」并允许桌面应用访问位置（`netsh wlan show interfaces` 的系统限制）；否则工具会拒绝切换并指出原因。该限制无法由管理员权限绕过。
- 仅处理 IPv4。IPv6、DNS 后缀、WINS、多个默认网关、接口 metric 不捕获。
- 系统里还没有该 WiFi 配置时，会按 `wifi-library.ini` 创建 WPA2-Personal (AES) 配置（64 位十六进制密钥按 `networkKey` 写入）。WPA3-only、企业 802.1X、隐藏 SSID 等请先在 Windows 中正常连接一次，让系统保存 profile。
- 命令行版为 legacy：需要 PowerShell 5.1 + Windows 8 以上；不再自动改写系统 WiFi 密码（避免无效密码覆盖可用凭据）；netsh 进程超时、逐接口 WiFi 切换等防护只在 GUI 版实现。

## 配置文件

两个 ini 文件放在 exe / ps1 同目录。仓库里的 `*.example.ini` 均为脱敏占位模板，首次运行会自动复制成正式 ini；正式 ini 被 `.gitignore` 忽略，不会随提交上传。

```ini
;; ip-config.ini —— 绑定与开关（GUI 会自动维护）
Adapter=WLAN
Wifi1=Your-Office-WiFi      ; [INTERNET] 中的名字
Wifi2=Your-Device-WiFi      ; [LAN] 中的名字
ConflictCheck=1             ; 1=开启冲突探测，0=关闭
Theme=system                ; light / dark / system
Floating=0                  ; 1=启动时进入悬浮窗模式，0=常规主窗口
```

```ini
;; wifi-library.ini —— WiFi 库（纯数据，无注释）
[INTERNET]
Your-Office-WiFi | your-wifi-password

[LAN]
Your-Device-WiFi | your-device-password | 192.168.0.64 | 255.255.255.0
```

- `ip-config.ini` 支持整行注释和行内注释（`;` 或 `#` 前必须有空白）；`wifi-library.ini` 不支持注释，因为 `;` `#` 可以是密码的一部分。GUI 用户无需手改这两个文件，直接在「管理 WiFi 库…」中操作即可。
- 字段用 `|` 分隔；密码和 SSID 都不能包含 `|`；首尾空白会被去掉（不要把有意义的空格放在 SSID / 密码两端）。
- 两个 ini 都能读取 UTF-8（带 / 不带 BOM）和系统 ANSI / GBK；写入 `ip-config.ini` 时使用 UTF-8 BOM。
- **注意：配置文件明文保存 WiFi 密码，请勿提交真实的 `wifi-library.ini`，也不要外发。**

## 使用

- **GUI 版**：双击 `v2.1.0-gui\IP切换.exe` 或 `一键切换IP.bat`，UAC 点「是」；在「连接设置」里选好 WiFi / 网卡，然后点「上网模式」或「局域网模式」卡片。按 `F1` 查看内置帮助（含权限、回滚与限制说明）。
- **CLI 版**：双击 `v1.0.0-cli\一键切换IP.bat`，按菜单 1–6 操作；TAB 刷新，Esc 退出。

## 从源码编译 GUI

在 `v2.1.0-gui` 目录里执行（无需 SDK / NuGet）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

或手动调用：

```bat
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /out:IP切换.exe /optimize+ /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Xml.dll /win32icon:app.ico /recurse:src\*.cs
```

`/target` 与 `/out` 必须写在 `/recurse` 之前。生成的 exe 是 .NET Framework 4.x 单文件，无第三方依赖（`app.ico` 与 `System.Xml.dll` 引用用于图标和 WLAN profile XML 读取）。

## 已知限制

- ARP 探测受路由、客户端隔离、代理 ARP 影响；`SendARP` 无响应不等于证明 IP 空闲。它只能作为辅助，设置前请核对库中的 IP。
- 回滚依赖当时 WiFi 在范围内、位置权限可用、没有其他网络软件同时改动；只能恢复本工具捕获的 IPv4 状态，不恢复 IPv6、DNS 后缀、WINS、多默认网关与接口 metric。
- 自动导入的 profile 固定为 WPA2-PSK / AES（64 位十六进制密钥除外）；见上文「运行要求」。
- 命令行版 v1 仍保留部分限制：默认按第一个无线接口判断当前 SSID、没有 netsh 进程超时、没有逐接口 WiFi 操作；多无线网卡或 Windows 11 24H2+ 请优先用 GUI 版。
- 不会验证目标设备是否真的可达（例如 PLC 是否在线）。

## 审计

重构前做了独立的缺陷与 BUG 审计（基线 v2.0.1 / `9c0c682`），详见 [docs/AUDIT.md](docs/AUDIT.md)。高优先级问题已在 GUI 修复，CLI 的已修项与保留项也在该文档列出。

## 作者

[zcrmain-beep](https://github.com/zcrmain-beep) · [CC BY-NC-SA 4.0](LICENSE)（禁止商用；v2.2.1 及更早版本仍按 MIT 授权）
