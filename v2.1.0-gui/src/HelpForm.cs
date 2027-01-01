// IP + WiFi 一键切换 — 帮助窗口
using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace IpWifiSwitcher
{
    internal sealed class HelpForm : Form
    {
        private readonly TextBox textBox;
        private readonly TextButton profileLink;
        private readonly TextButton repoLink;
        private readonly TextButton closeButton;

        public HelpForm()
        {
            UiKit.Initialize();
            Text = "使用帮助";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            Font = UiKit.FontBody;
            BackColor = ThemeManager.P.Back;
            KeyPreview = true;
            ClientSize = new Size(UiKit.S(620), UiKit.S(580));
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            try
            {
                Icon ic = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (ic != null) Icon = ic;
            }
            catch { }

            textBox = new TextBox();
            textBox.Multiline = true;
            textBox.ReadOnly = true;
            textBox.BorderStyle = BorderStyle.None;
            textBox.WordWrap = true;
            textBox.ScrollBars = ScrollBars.Vertical;
            textBox.TabStop = false;
            textBox.Font = UiKit.FontBody;
            textBox.BackColor = ThemeManager.P.Surface;
            textBox.ForeColor = ThemeManager.P.TextSecondary;
            textBox.Text = HelpText();
            textBox.HandleCreated += delegate { NativeTheme.ApplyScrollTheme(textBox.Handle, ThemeManager.IsDark); };
            Controls.Add(textBox);

            profileLink = new TextButton();
            profileLink.Kind = TextButtonStyle.Link;
            profileLink.Text = "作者 GitHub";
            profileLink.AccessibleName = "打开作者 GitHub";
            profileLink.Click += delegate { OpenUrl("https://github.com/zcrmain-beep"); };
            Controls.Add(profileLink);

            repoLink = new TextButton();
            repoLink.Kind = TextButtonStyle.Link;
            repoLink.Text = "开源项目";
            repoLink.AccessibleName = "打开项目仓库";
            repoLink.Click += delegate { OpenUrl("https://github.com/zcrmain-beep/ip-wifi-switcher"); };
            Controls.Add(repoLink);

            closeButton = new TextButton();
            closeButton.Kind = TextButtonStyle.Outline;
            closeButton.Text = "关闭";
            closeButton.Height = UiKit.S(32);
            closeButton.Click += delegate { Close(); };
            Controls.Add(closeButton);

            LayoutChildren();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            NativeTheme.ApplyTitleBar(Handle, ThemeManager.IsDark);
        }

        private void LayoutChildren()
        {
            int padX = UiKit.S(24);
            int btnH = UiKit.S(32);
            int btnY = ClientSize.Height - UiKit.S(20) - btnH;
            int cardTop = UiKit.S(80);
            int cardBottom = btnY - UiKit.S(16);
            int cardH = Math.Max(UiKit.S(120), cardBottom - cardTop);

            textBox.Bounds = new Rectangle(padX + UiKit.S(16), cardTop + UiKit.S(16),
                Math.Max(UiKit.S(100), ClientSize.Width - padX * 2 - UiKit.S(32)), Math.Max(UiKit.S(60), cardH - UiKit.S(32)));

            closeButton.Bounds = new Rectangle(ClientSize.Width - padX - UiKit.S(86), btnY, UiKit.S(86), btnH);
            int linkH = UiKit.S(28);
            int linkY = btnY + (btnH - linkH) / 2;
            int pw = profileLink.PreferredWidth();
            profileLink.Bounds = new Rectangle(padX + UiKit.S(4), linkY, pw, linkH);
            int rw = repoLink.PreferredWidth();
            repoLink.Bounds = new Rectangle(profileLink.Right + UiKit.S(6), linkY, rw, linkH);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            Palette p = ThemeManager.P;
            g.Clear(p.Back);
            int padX = UiKit.S(24);
            UiKit.Text(g, "使用帮助", UiKit.FontTitle, p.TextPrimary,
                new RectangleF(padX, UiKit.S(16), ClientSize.Width - padX * 2, UiKit.S(32)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            UiKit.Text(g, "IP + WiFi 切换 · " + UiKit.AppVersion + " · 快速上手与安全说明", UiKit.FontSubtitle, p.TextTertiary,
                new RectangleF(padX, UiKit.S(48), ClientSize.Width - padX * 2, UiKit.S(20)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

            int btnH = UiKit.S(32);
            int btnY = ClientSize.Height - UiKit.S(20) - btnH;
            int cardTop = UiKit.S(80);
            int cardH = Math.Max(UiKit.S(120), (btnY - UiKit.S(16)) - cardTop);
            RectangleF card = new RectangleF(UiKit.SF(24.5f), cardTop + UiKit.SF(0.5f),
                ClientSize.Width - UiKit.SF(49), cardH - UiKit.SF(1));
            using (var path = UiKit.RoundRect(card, UiKit.SF(16)))
            using (var brush = new SolidBrush(p.Surface))
                g.FillPath(brush, path);
            using (var path = UiKit.RoundRect(card, UiKit.SF(16)))
            using (var pen = new Pen(p.BorderCard, UiKit.SF(1)))
                g.DrawPath(pen, path);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!e.Handled && e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                Close();
            }
        }

        public void ApplyTheme()
        {
            Palette p = ThemeManager.P;
            BackColor = p.Back;
            textBox.BackColor = p.Surface;
            textBox.ForeColor = p.TextSecondary;
            if (textBox.IsHandleCreated) NativeTheme.ApplyScrollTheme(textBox.Handle, ThemeManager.IsDark);
            NativeTheme.ApplyTitleBar(IsHandleCreated ? Handle : IntPtr.Zero, ThemeManager.IsDark);
            Invalidate(true);
        }

        private static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { MessageBox.Show("无法打开浏览器，请手动访问：" + url, "IP + WiFi 切换", MessageBoxButtons.OK, MessageBoxIcon.Information); }
        }

        private static string HelpText()
        {
            return
                "【快速上手】\r\n" +
                "1. 双击 IP切换.exe（或 一键切换IP.bat），在 UAC 提示中点「是」。\r\n" +
                "2. 在「连接设置」里选择上网 WiFi、局域网 WiFi、目标网卡；选择后立即保存。\r\n" +
                "3. 点「上网模式」或「局域网模式」：\r\n" +
                "   · 上网模式：连接上网 WiFi，把目标网卡设为自动获取 IP 与 DNS。\r\n" +
                "   · 局域网模式：连接局域网 WiFi，按库中的 IP / 掩码设置静态地址，并做 ARP 冲突探测。\r\n" +
                "4. 点「管理 WiFi 库…」可新增 / 编辑 / 删除 WiFi、设置 ① / ② 绑定、导出备份或导入文件；IP 与掩码为四段输入，可连敲数字自动跳段，点「完成」一次保存；「清空日志」直接清空活动日志。\r\n" +
                "5. 状态卡「当前 WiFi」右侧的 + 按钮可采集当前 WiFi 入库：自动获取 IP 写入 [INTERNET]，手动静态 IP 写入 [LAN]（含 IP / 掩码）；同名覆盖并同步绑定。密码读不到时留空，手动 DNS 仅在日志提示、不写入库。\r\n" +
                "6. 颜色切换左侧的胶囊开关可开启悬浮窗模式：主窗口隐藏，桌面右下角任务栏上方只显示一个小型药丸开关，实心滑块在左=上网、在右=局域网；点击任意位置切换另一侧，切换中显示黄色、连上显示绿色、否则红色；左键长按可拖动药丸（限制在主显示器工作区内，拖动不触发切换，位置在本次会话内记住）；右键药丸直接退出悬浮模式并恢复主窗口（不弹窗，程序继续运行）。\r\n" +
                "7. 右上角切换 浅色 / 深色 / 跟随系统；ESC 关闭，F1 帮助，F5 刷新。\r\n\r\n" +
                "【配置文件（与 exe 同目录）】\r\n" +
                "首次运行会从 *.example.ini 脱敏模板自动生成正式 ini；正式 ini 含明文密码，已被 .gitignore 忽略，请勿提交或外发。\r\n" +
                "wifi-library.ini —— WiFi 库，由「管理 WiFi 库…」窗口维护，保持与原命令行版相同的纯数据格式：\r\n" +
                "  [INTERNET]  名字 | 密码                   可上网，统一使用 DHCP\r\n" +
                "  [LAN]       名字 | 密码 | IP | 子网掩码    每条各自独立的静态 IP / 掩码\r\n" +
                "  字段用 | 分隔；SSID 与密码都不能含 |；首尾空格会被去掉。\r\n" +
                "ip-config.ini —— 绑定与开关（界面会自动维护）：\r\n" +
                "  Adapter / Wifi1 / Wifi2 / ConflictCheck / Theme / Floating\r\n" +
                "两个 ini 都支持 UTF-8（带或不带 BOM）和系统 ANSI / GBK 读取；ip-config.ini 以 UTF-8 带 BOM 写回。\r\n" +
                "ip-config.ini 支持整行注释，以及写在值后面的行内注释（; 或 # 前要有空白）。\r\n\r\n" +
                "【安全与回滚】\r\n" +
                "· 切换失败会尝试恢复切换前的 IPv4 地址、DNS 来源与地址、默认网关以及原来的 WiFi，并等待 WiFi 重新连上。\r\n" +
                "· 若受限于原 WiFi 不在范围、系统位置权限、其他网络软件同时改动等，日志会显示「回滚不完整」及原因。\r\n" +
                "· 只处理 IPv4；IPv6、DNS 后缀、WINS、多默认网关与接口 metric 不会捕获。\r\n\r\n" +
                "【IP 冲突检测】\r\n" +
                "· 局域网模式在设置静态 IP 前做一次 ARP 探测，设置后再复检。当前网卡还没有目标网段地址时会跳过预检。\r\n" +
                "· ARP 探测受路由、AP 客户端隔离、代理 ARP 影响，无法保证发现所有冲突；设置前请核对 WiFi 库里的 IP。\r\n\r\n" +
                "【WiFi 连接说明】\r\n" +
                "· 需要管理员权限。Windows 11 24H2 及以上还需开启系统「位置服务」并允许桌面应用访问位置，否则读取不到当前 WiFi，工具会提示并拒绝切换。\r\n" +
                "· 优先使用系统已保存的 WiFi 配置。只有连接失败、库里密码与系统不同且能读到系统明文密钥时，才备份旧密码并用库密码重试；仍失败会恢复旧密码。企业版 802.1X 不修改。\r\n" +
                "· 系统里还没有该 WiFi 配置时，会用库里的密码创建一个 WPA2-Personal (AES) 配置；WPA3-only、企业 802.1X、隐藏 SSID 等请先在系统里正常连接一次。\r\n" +
                "· 上网 WiFi 连上后若 12 秒内还没拿到 IPv4 地址，会提示稍后刷新，不会因此回滚。\r\n\r\n" +
                "【注意】\r\n" +
                "· 局域网静态模式显示「无 Internet」属正常（没有网关/DNS），不影响直连同网段设备；回公司网络请点「上网模式」。\r\n" +
                "· 系统有时会因信号强弱自动重连其他 WiFi，被切走时重选一次即可。\r\n" +
                "· wifi-library.ini 里密码为明文保存，请勿外发。\r\n" +
                "· 支持 Windows 10 / 11（自带 .NET Framework 4.x）；Windows 7 / 8.1 需先安装 .NET Framework 4.0 以上。\r\n" +
                "· 命令行版 v1 需要 PowerShell 5.1 与 Windows 8 以上的 NetAdapter / NetTCPIP 模块。\r\n\r\n" +
                "项目与作者：zcrmain-beep / ip-wifi-switcher（CC BY-NC-SA 4.0，禁止商用）";
        }
    }
}
