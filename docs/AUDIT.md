# 缺陷与 BUG 审计报告

- **基线**：`9c0c682`（v2.0.1，2026-12-31）。本次重构前的 GUI 与 CLI 代码。
- **范围**：`v1.0.0-cli/ip-switch.ps1`、原 `v2.0.0-gui/src/IpWifiSwitcher.cs`、配置示例、README 与使用说明。
- **方法**：逐行审阅 + 独立子代理审计 + 只读行为验证（netsh 编码/权限、`IPAddress.TryParse`、`SendARP`、系统 MUI 资源、进程/管道行为）+ 重构后的反射单测、UI 离屏截图与内存对比。
- **环境**：Windows 11（build 26300），系统 UI `zh-CN`，ACP/OEMCP 936；只读验证时会话非管理员且系统 Location 关闭。
- **状态说明**：表中“已修复 / 已缓解 / 部分修复 / 未修”指 **v2.1.0 开发分支**相对旧基线的处置结果，不是对更早版本的追溯修改。

## 摘要

旧版未发现 Critical 级的远程代码执行、自动提权或永久不可恢复损毁，但存在 **9 项 High、14 项 Medium** 及若干 Low/Info。最值得优先处理的是：

1. GUI 对 netsh 输出按错误编码解码，中文 SSID 会被读成乱码；
2. Windows 11 24H2+ 关闭 Location 时读取不到 WiFi 状态，却被当成“未连接”继续流程；
3. ① 在初始 DHCP 时失败不回原 WiFi；② 失败会把 DHCP DNS 改成静态 DNS；
4. WiFi 密码同步可能用错误密码覆盖系统原本可用的凭据；
5. ARP 预检在没有目标网段路由时必然“假通过”；
6. 运行中关闭窗口/按 ESC 可绕过回滚保护。

## High

| 编号 | 问题（旧版） | v2.1.0 处理 |
|---|---|---|
| H1 | GUI（winexe）里 `GetConsoleOutputCP()` 返回 0，后被处理成 ACP 936，而重定向的 netsh 输出实际是 UTF-8；中文 SSID、`Key Content` 等全部乱码或失配。 | **已修复（GUI）**：直接读取子进程 stdout/stderr 字节，严格 UTF-8 优先，失败回退 OEM / ANSI；并发读流避免死锁。CLI 原本在 UTF-8 控制台下工作，保持。 |
| H2 | Win11 24H2+ 需要位置权限才能读 WiFi；代码不检查失败，空 SSID 被当作未连接，最终 25 秒超时或错误回滚。 | **已缓解**：`ProbeWifi` 检查退出码并在状态卡提示；读不到 WiFi 时拒绝 ①②；超时循环中也会中止；帮助与 README 说明 Location 要求。系统限制无法绕过。 |
| H3 | ① 失败且原状态为 DHCP 时只重设 DHCP/DNS，不重连原 WiFi。 | **已修复**：①/② 失败统一调用 `Restore`/`Restore-State`，恢复原 WiFi 并等待重连（最多 12 秒，失败会报告）。 |
| H4 | 回滚把捕获到的 DNS 列表一律设成静态 DNS，原为 DHCP 自动获取时尤甚。 | **已修复**：通过注册表 `NameServer` 判断 DNS 是否静态，按原来源恢复；GUI 与 CLI 都做了。 |
| H5 | GUI 只恢复第一个 IPv4（且网关只记第一个）；CLI 丢失默认网关与接口 metric。 | **部分修复**：GUI 恢复全部 IPv4 地址与首个网关；CLI 恢复 IPv4 地址、捕获到的默认路由与接口 metric。仍未捕获 IPv6、DNS 后缀、WINS、GUI 的多默认网关/接口 metric。 |
| H6 | 密码同步发生在连接验证之前，且不备份旧 key，可能用错误库密码破坏系统可用 profile。 | **已修复**：GUI 先用系统现有 profile 连接；仅失败且库密码不同、能读到明文旧 key 时才备份并重试，失败恢复旧 key；企业 802.1X / 开放网络不写入。CLI **已取消**自动覆盖，只用系统已有配置；不再宣称自动同步密码。 |
| H7 | ARP 预检不绑定接口、无路由时 `SendARP` 失败被当作“无冲突”，却打印“通过”；3 次重试在空闲 IP 上耗时约 10 秒。 | **已缓解**：只有当前网卡已在目标网段才预检；`SrcIP` 使用该网卡同网段地址；单次探测；文字改为“未发现占用响应”。AP 隔离、代理 ARP、ARP 不响应的固有局限仍在，设置后复检保留。 |
| H8 | 操作进行中按 ESC/关窗会释放窗口，后续 Log/Refresh 可能抛异常跳过回滚。 | **已修复（GUI）**：`FormClosing` 在 busy 时取消；ESC/F1/F5 在 busy 时被吞掉；定时器、激活刷新、下拉与主题事件都避开 busy/loading。仍使用 `DoEvents` 泵进度消息，但重入路径已加保护，非彻底异步化。CLI 直接关控制台仍无法阻止。 |
| H9 | 非规范 IP/掩码可触发未捕获异常；`CaptureNetState` 在 try/finally 之外；无全局异常处理，异常后按钮可永久禁用。 | **已修复**：严格四段 IPv4 解析、掩码连续性与地址合法性校验；切换全程 try/catch/finally；`Application.ThreadException` 兜底；CLI 同样采用严格 IP 解析并在菜单层捕获错误。 |

## Medium

| 编号 | 问题（旧版） | v2.1.0 处理 |
|---|---|---|
| M1 | “已是目标状态”只看 SSID + IP 是否 DHCP/静态，忽略 DNS 来源、网关、多余地址。 | **已修复（GUI）**：取消提前返回，每次都幂等重放 DHCP/静态与 DNS 设置；只跳过真正无变化的子步骤。 |
| M2 | 多无线网卡时当前 SSID 可能取错接口，`wlan connect/disconnect` 缺 `interface=`；也可能给有线网卡改 IP 却切换 WiFi。 | **部分修复**：GUI 要求目标网卡为无线网卡；`wlan connect/disconnect` 带 `interface=`；按接口块解析 SSID；`WlanGetProfile` 使用目标适配器 GUID。CLI 默认仍按第一个无线接口/SSID，未全面改造。 |
| M3 | 自动导入的 profile 固定 WPA2PSK/AES，不支持隐藏 SSID、WPA3、企业 802.1X、64 位十六进制密钥。 | **部分修复**：64 位十六进制密钥按 `networkKey` 写入；文档明确只有系统里没有 profile 时才自动创建 WPA2-Personal (AES)。WPA3-only / 802.1X / 隐藏网络请先让 Windows 正常连接一次。 |
| M4 | 依赖英文 netsh 标签（`Key Content`、`Enterprise`）；中文输出无法正确比较/判断。 | **已修复（GUI）**：用原生 `WlanGetProfile(... PLAINTEXT_KEY)` 得到结构化 XML 判断认证/企业/密钥；仅在原生 API 不可用时回退文本解析。CLI 不再改写密钥，避开该路径。 |
| M5 | INI 只按 UTF-8 读取；ANSI/GBK 文件静默变乱码；写回无 BOM，Win7 记事本可能再次误会。 | **已修复（两版）**：读取时 BOM 感知 + 严格 UTF-8，失败回退系统 ANSI；写入带 UTF-8 BOM（GUI 与 CLI 的 `ip-config.ini`）。 |
| M6 | v1 宣称 Win7 支持，但所用 `Get-NetAdapter` 等 cmdlet 为 Win8+，且 Win7 不自带 PS5.1。 | **文档已修正**：CLI 要求 Windows 8+ 与 PowerShell 5.1；GUI 注明 Win7/8.1 需安装 .NET 4.x。实现上未为 Win7 重写 CLI。 |
| M7 | `Run()` 顺序读 stdout 再读 stderr，可能死锁；netsh 无超时。 | **已修复（GUI）**：并行读取两路字节流，20 秒超时后 kill；CLI **未修**。 |
| M8 | GUI 只在首次保存后刷新一次；不保存时定时器永久运行；加载失败仍打印“已刷新”。 | **已移除该机制（GUI）**：改为内置「管理 WiFi 库…」窗口，点「完成」原子写回并立即刷新主窗口，不再打开记事本、不再需要 mtime 轮询定时器；文件被外部修改时会提示覆盖或重新加载。CLI 仍为首次保存即停止。 |
| M9 | 下拉刷新用旧索引/显示文本重选，适配器下拉刷新后必跳到第一项。 | **已修复（GUI）**：自绘下拉按稳定 Value（SSID / 网卡名）重选。 |
| M10 | `IPAddress.TryParse` 接受 `255.255.255`、十六进制等；随后拆分数组会抛异常；/0、网络/广播地址等未拦。 | **已修复（两版）**：四段十进制、无前导零与越界；掩码连续性；拒绝 0/127/组播/link-local 与 /0；GUI 额外拒绝网络/广播地址。 |
| M11 | `Q()` 只转义引号、不处理反斜杠，末尾反斜杠的密码参数错误；v1 直接拼接带引号。 | **GUI 已修复**：按 `CommandLineToArgvW` 规则转义。CLI **未修**（仍为字符串直接插值）。 |
| M12 | ① 在 WiFi 关联后只等 1–2 秒就宣告完成，DHCP 可能尚未拿到地址。 | **已缓解（GUI）**：最多等 12 秒获取 IPv4；超时只提示稍后刷新，不回滚。CLI 未改。 |
| M13 | 配置加载失败仍保留旧设置可用，并继续打印“已就绪/已刷新”。 | **已修复（GUI）**：加载返回 bool；失败时 `cfgOk=false` 禁用所有网络控件（保留刷新/编辑/主题/帮助）；不打印成功提示；重复错误去重。CLI 仍以错误+退出处理配置错误。 |
| M14 | 回滚不校验命令结果就打印“已自动回滚”；原 WiFi 重连也只看命令已发出。 | **已修复**：GUI 在回滚失败时抛出 `回滚不完整`，并等待原 WiFi 重新关联；CLI 检查静态 IP 是否恢复并等待原 WiFi，失败明确提示。 |

## Low / Info

- **L1 凭据暴露**：GUI 导入 profile 的临时 XML 已在 `finally` 清理；配置解析错误不再回显含密码的整行；CLI 也改为行号错误信息与 `finally` 清理。`wifi-library.ini` 仍按设计明文存储（README/帮助已警示）。剩余：`netsh set profileparameter keyMaterial=` 仍会把密码放进命令行；Windows 命令行在进程存活时可被同机进程看到（GUI 仅在确认需要同步密码重试时才会走到）。
- **L2 签名/版本**：新增程序集版本 `2.1.0.0`、文件版本与图标（`app.ico` 多尺寸）；**仍未做 Authenticode 代码签名**，UAC 仍显示未知发布者。CLI 提权参数已去掉 `-NoExit`。
- **L3 CLI 交互**：名称输入放宽到任意非控制字符；名称匹配改为 `IndexOf` 子串，不再把 `* ? [` 当通配符。仍有：D3 打开记事本后不会检测编辑器退出（最多等 15 分钟或手动 ESC/TAB），输入仍按行编辑而非 PowerShell ReadLine。
- **L4 配置边界**：GUI/CLI 支持 `ip-config.ini` 行内注释、重复 SSID 检测、UTF-8 BOM 原子写回（先临时文件再 `File.Replace`）；GUI 的 `Save` 已修正末尾空行累积；`wifi-library.ini` 由内置管理窗口校验并原子写回（禁止 SSID/密码含 `|`、同类别重复 SSID、非法 IP/掩码），打开期间若检测到外部修改会提示覆盖或重新加载；仍不支持 SSID/密码首尾空格与多实例写互斥。`wifi-library.ini` 内不剥离 `;` / `#`，这是刻意的（密码可包含它们）。
- **L5 适配器**：适配器名比较改为大小写不敏感；适配器缺失时状态卡重新生成而不是保留旧标签；仍保留“找不到配置的网卡时临时改用 Up 的无线网卡”的便利行为，并在非静默加载时记录日志。IPv4-only 已在文档明确。
- **L6 文档**：README、GUI 使用说明、CLI 说明、帮助窗口与 v2.1.0 行为对齐；版本/目录名更新为 `v2.1.0-gui`；旧承诺（“绝不会挂上冲突 IP”“任一步失败必然完全回滚”“自动同步密码”）改为更准确的描述；Win11 Location 前置条件已写明。

## 验证记录

- **C# 核心反射测试**：54/54 通过。覆盖严格 IPv4/掩码/静态地址校验、Windows 参数引用规则、GBK/UTF-8/BOM 配置读取、未知键与 Theme 保留、重复 SSID 拒绝、错误信息不泄露密码、Location/管理员提示、主题切换。
- **CLI 函数测试**（Windows PowerShell 5.1）：26/26 通过。覆盖脚本语法解析、GBK 配置/库读取、行内注释、重复 SSID、错误不泄露密码、BOM 与未知键保留、名称匹配、严格 IP/掩码校验。
- **UI 验证**：离屏渲染主窗口浅色/深色、帮助窗口浅色/深色、自绘下拉弹层浅色/深色并人工检查（2× DPI）。编译产物 `IP切换.exe` 约 113 KB，FileVersion `2.1.0.0`。
- **环境行为**：在系统 Location=Deny 的非管理员会话里 `netsh wlan show interfaces` 退出码 1；GUI 的 WiFi 探测判定为失败并给出位置服务提示，没有把空 SSID 当成未连接。`SendARP` 对自身地址返回本机 MAC、对无响应地址耗时约 3 秒。
- **资源对比**（同一探针进程，取稳定后数值）：

  | 场景 | 旧 GUI v2.0.1 | 新 GUI v2.1.0 |
  |---|---|---|
  | 96 DPI 虚拟化：客户区 | 484×541 | 840×640 |
  | 96 DPI 虚拟化：WorkingSet | 41.83 MB | 49.44 MB |
  | 96 DPI 虚拟化：私有内存 | 25.63 MB | 28.88 MB |
  | 96 DPI 虚拟化：GDI / USER | 45 / 55 | 83 / 40 |
  | 200% DPI：客户区 | 474×509 | 1680×1280 |
  | 200% DPI：WorkingSet | 42.56 MB | 48.70 MB |

  新版窗口明显更大、在 200% DPI 下按物理像素清晰渲染，私有内存增加约 3 MB、工作集增加约 6–7 MB，GDI 对象增加但 USER 窗口句柄减少；未新增后台线程/常驻定时器（空闲时）。
- **构建**：`csc.exe` (.NET Framework 4.x) 编译通过；`build.ps1` 一键重建（需 `-ExecutionPolicy Bypass`）。

## 未覆盖 / 待实测

- 真实网络下的 ①/② 切换、DHCP 重新租约、原 WiFi 重连、回滚成功/失败的全链路（需要管理员权限并改动真实网络，本次未执行）。
- Windows 7/8.1 实机运行；本机仅 Windows 11。
- 双无线网卡、WPA3-only、企业 802.1X、隐藏 SSID、客户端隔离/代理 ARP 的实机行为。
- 提升为管理员且 Location 开启时 `netsh wlan show interfaces` 与 `WlanGetProfile` 的实际输出（只做了逻辑与失败路径验证）。
- CLI 中 netsh 超时、进程级多接口处理、SSID/密码含引号或反斜杠时的参数传递。
- 自动化点击/键盘交互测试：UI 仅做离屏渲染与代码检查，未做实际鼠标键盘操作。

## 后续建议

1. 在真实无线网卡上跑一轮切换矩阵：DHCP 自动 DNS、静态 + 网关、多 IPv4、原 WiFi 不在范围、错误密码、AP 隔离；并记录回滚结果。
2. CLI 若要继续维护：补进程超时、逐接口操作、引号/反斜杠转义；否则在 README 中明确仅推荐 GUI。
3. 长期把 GUI 的长时间网络操作移到后台线程（现在用 `DoEvents` + busy 守卫，功能已受保护但结构上不够干净）。
4. 为 Windows 发布增加代码签名；为 `wifi-library.ini` 提供不进入版本库的本地方案。
