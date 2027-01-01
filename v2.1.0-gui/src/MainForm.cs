// IP + WiFi 一键切换 — 主窗口（DSH NEXT 风格界面）
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Windows.Forms;
using Microsoft.Win32;

namespace IpWifiSwitcher
{
    internal sealed class MainForm : Form
    {
        private readonly string ConfigPath;
        private readonly string WifiLibPath;
        private Settings settings = new Settings();
        private bool loading = true;
        private bool busy = false;
        private bool cfgOk = false;
        private string lastLoadError = null;
        private DateTime lastRefreshUtc = DateTime.MinValue;

        private StatusCard statusCard;
        private ModeCard internetCard;
        private ModeCard lanCard;
        private SettingsCard settingsCard;
        private SelectBox internetBox;
        private SelectBox lanBox;
        private SelectBox adapterBox;
        private TextButton refreshButton;
        private ToggleRow conflictRow;
        private LogCard logCard;
        private ThemeSegmented themeSeg;
        private FloatingToggle floatingToggle;
        private FloatingSwitch floating;
        private bool floatingEnabled;
        private Point? floatingPos;
        private Timer floatingStatusTimer;
        private HelpForm activeHelp;
        private Icon appIcon;

        public MainForm()
        {
            string dir = Application.StartupPath;
            ConfigPath = Path.Combine(dir, "ip-config.ini");
            WifiLibPath = Path.Combine(dir, "wifi-library.ini");
            ConfigStore.EnsureConfigs(ConfigPath, WifiLibPath);

            UiKit.Initialize();
            ThemeManager.Apply(ConfigStore.ReadThemePreference(ConfigPath));

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            Font = UiKit.FontBody;
            BackColor = ThemeManager.P.Back;
            Text = "IP + WiFi 切换";
            ClientSize = new Size(UiKit.S(840), UiKit.S(640));
            StartPosition = FormStartPosition.CenterScreen;
            try { MinimumSize = SizeFromClientSize(new Size(UiKit.S(780), UiKit.S(580))); } catch { }
            KeyPreview = true;
            try
            {
                appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (appIcon != null) Icon = appIcon;
            }
            catch { }

            BuildUi();

            Shown += MainForm_Shown;
            Activated += MainForm_Activated;
            SystemEvents.UserPreferenceChanged += UserPreferenceChanged;
        }

        // ---------- 构建界面 ----------

        private void BuildUi()
        {
            themeSeg = new ThemeSegmented();
            themeSeg.SelectionChanged += OnThemeSelectionChanged;
            themeSeg.TabIndex = 1;
            Controls.Add(themeSeg);

            floatingToggle = new FloatingToggle();
            floatingToggle.TabIndex = 0;
            floatingToggle.Click += FloatingToggle_Click;
            floatingToggle.SetToolTip(new ToolTip(), "悬浮窗模式（右键药丸退出）");
            Controls.Add(floatingToggle);

            floatingStatusTimer = new Timer();
            floatingStatusTimer.Interval = 5000;
            floatingStatusTimer.Tick += FloatingStatusTimer_Tick;

            statusCard = new StatusCard();
            statusCard.CaptureButton.Click += CaptureWifi_Click;
            statusCard.CaptureButton.SetToolTip(new ToolTip(), "将当前 WiFi 写入库");
            Controls.Add(statusCard);

            internetCard = new ModeCard();
            internetCard.IsInternet = true;
            internetCard.Text = "上网模式";
            internetCard.TabIndex = 1;
            internetCard.Click += BtnInternet_Click;
            Controls.Add(internetCard);

            lanCard = new ModeCard();
            lanCard.IsInternet = false;
            lanCard.Text = "局域网模式";
            lanCard.TabIndex = 2;
            lanCard.Click += BtnLan_Click;
            Controls.Add(lanCard);

            settingsCard = new SettingsCard();

            internetBox = new SelectBox();
            internetBox.OnCard = true;
            internetBox.Placeholder = "未绑定";
            internetBox.TabIndex = 3;
            internetBox.AccessibleName = "上网 WiFi";
            internetBox.SelectedIndexChanged += InternetBox_SelectedIndexChanged;

            lanBox = new SelectBox();
            lanBox.OnCard = true;
            lanBox.Placeholder = "未绑定";
            lanBox.TabIndex = 4;
            lanBox.AccessibleName = "局域网 WiFi";
            lanBox.SelectedIndexChanged += LanBox_SelectedIndexChanged;

            adapterBox = new SelectBox();
            adapterBox.OnCard = true;
            adapterBox.Placeholder = "选择网卡";
            adapterBox.TabIndex = 5;
            adapterBox.AccessibleName = "目标网卡";
            adapterBox.SelectedIndexChanged += AdapterBox_SelectedIndexChanged;

            refreshButton = new TextButton();
            refreshButton.OnCard = true;
            refreshButton.Kind = TextButtonStyle.Link;
            refreshButton.Text = "刷新";
            refreshButton.AccessibleName = "刷新网卡与状态";
            refreshButton.TabIndex = 6;
            refreshButton.Click += Refresh_Click;

            conflictRow = new ToggleRow();
            conflictRow.OnCard = true;
            conflictRow.Text = "IP 冲突检测";
            conflictRow.Description = "连接后 ARP 预检，设静态 IP 后复检";
            conflictRow.AccessibleName = "IP 冲突检测";
            conflictRow.TabIndex = 7;
            conflictRow.CheckedChanged += ConflictRow_CheckedChanged;

            settingsCard.InternetBox = internetBox;
            settingsCard.LanBox = lanBox;
            settingsCard.AdapterBox = adapterBox;
            settingsCard.RefreshButton = refreshButton;
            settingsCard.ConflictRow = conflictRow;
            settingsCard.Controls.Add(internetBox);
            settingsCard.Controls.Add(lanBox);
            settingsCard.Controls.Add(adapterBox);
            settingsCard.Controls.Add(refreshButton);
            settingsCard.Controls.Add(conflictRow);
            Controls.Add(settingsCard);

            logCard = new LogCard();
            logCard.ClearButton.TabIndex = 8;
            logCard.EditButton.TabIndex = 9;
            logCard.HelpButton.TabIndex = 10;
            logCard.ClearButton.Click += ClearLog_Click;
            logCard.EditButton.Click += EditLib_Click;
            logCard.HelpButton.Click += Help_Click;
            Controls.Add(logCard);

            LayoutChildren();
        }

        private void LayoutChildren()
        {
            if (statusCard == null) return;
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            int padX = UiKit.S(24);
            int contentW = w - padX * 2;
            int top = UiKit.S(16);
            int headerH = UiKit.S(54);

            int segW = UiKit.S(196), segH = UiKit.S(30);
            themeSeg.Bounds = new Rectangle(padX + contentW - segW, top + UiKit.S(10), segW, segH);
            int fGap = UiKit.S(8), fW = UiKit.S(52);
            floatingToggle.Bounds = new Rectangle(themeSeg.Left - fGap - fW, top + UiKit.S(10), fW, segH);

            int y = top + headerH;
            statusCard.Bounds = new Rectangle(padX, y, contentW, UiKit.S(86));
            y += UiKit.S(86) + UiKit.S(12);

            int gap = UiKit.S(16);
            int cardW = (contentW - gap) / 2;
            internetCard.Bounds = new Rectangle(padX, y, cardW, UiKit.S(118));
            lanCard.Bounds = new Rectangle(padX + cardW + gap, y, contentW - cardW - gap, UiKit.S(118));
            y += UiKit.S(118) + UiKit.S(14);

            settingsCard.Bounds = new Rectangle(padX, y, contentW, UiKit.S(148));
            y += UiKit.S(148) + UiKit.S(12);

            int footerH = UiKit.S(18);
            int bottomPad = UiKit.S(12);
            int footerGap = UiKit.S(6);
            int logBottom = h - bottomPad - footerH - footerGap;
            int logH = Math.Max(UiKit.S(70), logBottom - y);
            logCard.Bounds = new Rectangle(padX, y, contentW, logH);

            Invalidate();
        }

        // ---------- 绘制窗口背景、标题和底部提示 ----------

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            NativeTheme.ApplyTitleBar(Handle, ThemeManager.IsDark);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Palette p = ThemeManager.P;
            g.Clear(p.Back);

            int padX = UiKit.S(24), top = UiKit.S(16);
            RectangleF tile = new RectangleF(padX, top + UiKit.S(2), UiKit.S(34), UiKit.S(34));
            UiKit.FillRound(g, tile, UiKit.SF(10), p.AccentSoft);
            UiKit.DrawSwapMark(g, tile, p.Accent, UiKit.SF(1.8f));

            int textX = padX + UiKit.S(34) + UiKit.S(12);
            int rightLimit = (floatingToggle != null ? floatingToggle.Left : ClientSize.Width - padX) - UiKit.S(12);
            int textW = Math.Max(0, rightLimit - textX);
            UiKit.Text(g, "IP + WiFi 切换", UiKit.FontTitle, p.TextPrimary,
                new RectangleF(textX, top - UiKit.S(3), textW, UiKit.S(28)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            UiKit.Text(g, "按网络环境一键切换 IP / DNS 与 WiFi", UiKit.FontSubtitle, p.TextTertiary,
                new RectangleF(textX, top + UiKit.S(25), textW, UiKit.S(20)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

            int footerTop = ClientSize.Height - UiKit.S(12) - UiKit.S(18);
            string ver = UiKit.AppVersion;
            float verW = UiKit.TextWidth(ver, UiKit.FontSmall);
            int contentW = ClientSize.Width - padX * 2;
            UiKit.Text(g, ver, UiKit.FontSmall, p.TextCaption,
                new RectangleF(padX + contentW - verW, footerTop, verW, UiKit.S(18)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            UiKit.Text(g, "ESC 关闭  ·  F1 帮助  ·  F5 刷新  ·  在「管理 WiFi 库…」中编辑条目与绑定",
                UiKit.FontSmall, p.TextCaption,
                new RectangleF(padX, footerTop, Math.Max(0, contentW - verW - UiKit.S(16)), UiKit.S(18)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (themeSeg != null) LayoutChildren();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled) return;
            if (e.KeyCode == Keys.F1)
            {
                e.Handled = true; e.SuppressKeyPress = true;
                if (!busy) ShowHelp();
            }
            else if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true; e.SuppressKeyPress = true;
                if (!busy) Close();
            }
            else if (e.KeyCode == Keys.F5)
            {
                e.Handled = true; e.SuppressKeyPress = true;
                if (!busy) RefreshNow();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (busy && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Log("正在切换网络，完成后才能关闭窗口。");
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            try { SystemEvents.UserPreferenceChanged -= UserPreferenceChanged; } catch { }
            try { if (appIcon != null) appIcon.Dispose(); } catch { }
            try { if (floatingStatusTimer != null) floatingStatusTimer.Dispose(); } catch { }
            try { if (floating != null && !floating.IsDisposed) floating.Close(); } catch { }
        }

        // ---------- 外观 ----------

        private void ApplyThemeToUi()
        {
            Palette p = ThemeManager.P;
            BackColor = p.Back;
            NativeTheme.ApplyTitleBar(IsHandleCreated ? Handle : IntPtr.Zero, ThemeManager.IsDark);
            if (logCard != null) logCard.ApplyTheme();
            foreach (Control c in Controls) c.Invalidate(true);
            Invalidate();
            if (activeHelp != null && !activeHelp.IsDisposed) activeHelp.ApplyTheme();
            if (floating != null && !floating.IsDisposed) floating.ApplyTheme();
        }

        private void SetTheme(string pref, bool persist)
        {
            pref = ConfigStore.NormalizeTheme(pref);
            ThemeManager.Apply(pref);
            settings.Theme = pref;
            if (persist)
            {
                try { ConfigStore.SaveTheme(ConfigPath, pref); }
                catch (Exception ex) { Log("保存外观设置失败：" + ex.Message); }
            }
            ApplyThemeToUi();
        }

        private void OnThemeSelectionChanged(string pref) { SetTheme(pref, true); }

        private void UserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (ThemeManager.Preference != "system" || IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (IsDisposed) return;
                    ThemeManager.Apply("system");
                    ApplyThemeToUi();
                }));
            }
            catch { }
        }

        // ---------- 加载与状态刷新 ----------

        private void MainForm_Shown(object sender, EventArgs e)
        {
            FitWindowToScreen();
            bool ok = LoadSettingsAndRefresh(false);
            if (ok) Log("就绪。选择「上网模式」或「局域网模式」。");
            else Log("请修正配置文件后点击「刷新」。");
            try
            {
                if (ConfigStore.ReadConfigOnly(ConfigPath).Floating) SetFloatingMode(true, false);
            }
            catch { }
        }

        private void FitWindowToScreen()
        {
            try
            {
                Rectangle wa = Screen.FromControl(this).WorkingArea;
                int margin = UiKit.S(12);
                int maxW = Math.Max(UiKit.S(300), wa.Width - margin * 2);
                int maxH = Math.Max(UiKit.S(300), wa.Height - margin * 2);
                int nw = Math.Min(Width, maxW), nh = Math.Min(Height, maxH);
                if (nh < MinimumSize.Height) nh = MinimumSize.Height;
                if (nw < MinimumSize.Width) nw = MinimumSize.Width;
                if (nw != Width || nh != Height) Size = new Size(nw, nh);
                Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);
            }
            catch { }
        }

        private bool LoadSettingsAndRefresh(bool quiet)
        {
            loading = true;
            try
            {
                Settings fresh = ConfigStore.Read(ConfigPath, WifiLibPath);
                settings = fresh;
                if (!string.Equals(settings.Theme, ThemeManager.Preference, StringComparison.OrdinalIgnoreCase))
                {
                    ThemeManager.Apply(settings.Theme);
                    ApplyThemeToUi();
                }
                ResolveAdapter(quiet);
                RefreshUi();
                RefreshStatus();
                cfgOk = true;
                lastLoadError = null;
                return true;
            }
            catch (Exception ex)
            {
                cfgOk = false;
                if (!quiet || ex.Message != lastLoadError) Log("配置错误：" + ex.Message);
                lastLoadError = ex.Message;
                return false;
            }
            finally
            {
                loading = false;
                lastRefreshUtc = DateTime.UtcNow;
                ApplyInteractiveState();
            }
        }

        private string ResolveAdapter(bool quiet)
        {
            if (NetOps.GetAdapter(settings.Adapter) != null) return settings.Adapter;
            NetworkInterface wifi = null;
            foreach (NetworkInterface ni in NetOps.GetAdapters())
            {
                if (ni.OperationalStatus == OperationalStatus.Up && ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) { wifi = ni; break; }
            }
            if (wifi != null)
            {
                if (!quiet) Log("未找到网卡「" + settings.Adapter + "」，临时改用无线网卡「" + wifi.Name + "」。");
                settings.Adapter = wifi.Name;
            }
            return settings.Adapter;
        }

        private void RefreshUi()
        {
            WifiEntry e1 = settings.GetEntry("上网", settings.Wifi1);
            WifiEntry e2 = settings.GetEntry("局域网", settings.Wifi2);

            internetCard.Subtitle = e1 != null ? e1.Ssid : "未绑定 WiFi";
            internetCard.Detail = e1 != null ? "自动获取 IP 与 DNS（DHCP）" : "在下方「上网 WiFi」中选择";
            internetCard.AccessibleName = "上网模式：" + (e1 != null ? e1.Ssid : "未绑定") + "，自动获取 IP 与 DNS";
            internetCard.Invalidate();

            lanCard.Subtitle = e2 != null ? e2.Ssid : "未绑定 WiFi";
            lanCard.Detail = e2 != null
                ? (string.IsNullOrEmpty(e2.Ip) || string.IsNullOrEmpty(e2.Mask) ? "尚未设置 IP / 掩码" : e2.Ip + " / " + e2.Mask)
                : "在下方「局域网 WiFi」中选择";
            lanCard.AccessibleName = "局域网模式：" + (e2 != null ? e2.Ssid : "未绑定") + "，静态 IP";
            lanCard.Invalidate();

            internetBox.ClearItems();
            internetBox.AddItem("未绑定", "");
            int sel1 = 0;
            foreach (WifiEntry e in settings.Internet.Values)
            {
                internetBox.AddItem(e.Ssid, e.Ssid);
                if (string.Equals(e.Ssid, settings.Wifi1, StringComparison.OrdinalIgnoreCase)) sel1 = internetBox.ItemCount - 1;
            }
            internetBox.SelectedIndex = sel1;

            lanBox.ClearItems();
            lanBox.AddItem("未绑定", "");
            int sel2 = 0;
            foreach (WifiEntry e in settings.Lan.Values)
            {
                string text = e.Ssid;
                if (!string.IsNullOrEmpty(e.Ip) || !string.IsNullOrEmpty(e.Mask)) text += "  ·  " + e.Ip + " / " + e.Mask;
                lanBox.AddItem(text, e.Ssid);
                if (string.Equals(e.Ssid, settings.Wifi2, StringComparison.OrdinalIgnoreCase)) sel2 = lanBox.ItemCount - 1;
            }
            lanBox.SelectedIndex = sel2;

            adapterBox.ClearItems();
            int selA = -1;
            var adapters = NetOps.GetAdapters();
            foreach (NetworkInterface ni in adapters)
            {
                var ips = NetOps.GetIPv4List(ni);
                string text = ni.Name + "  ·  " + AdapterTypeText(ni) + "  ·  " + AdapterStatusText(ni.OperationalStatus);
                if (ips.Count > 0) text += "  ·  " + string.Join(", ", ips.ToArray());
                adapterBox.AddItem(text, ni.Name);
                if (string.Equals(ni.Name, settings.Adapter, StringComparison.OrdinalIgnoreCase)) selA = adapterBox.ItemCount - 1;
            }
            adapterBox.Placeholder = adapters.Count == 0 ? "没有可用网卡" : "未找到已配置的网卡";
            adapterBox.SelectedIndex = selA;

            conflictRow.Text = "IP 冲突检测";
            conflictRow.Description = "连接后 ARP 预检，设静态 IP 后复检";
            conflictRow.Checked = settings.ConflictCheck;
        }

        private void RefreshStatus()
        {
            WifiProbeResult probe = NetOps.ProbeWifi(settings.Adapter);
            string ssid = probe.Ok ? probe.Ssid : "";
            NetworkInterface a = NetOps.GetAdapter(settings.Adapter);
            StatusInfo info = new StatusInfo();

            if (a == null)
            {
                info.AdapterValue = settings.Adapter;
                info.AdapterSub = "未找到该网卡";
                info.AdapterMissing = true;
                info.WifiValue = probe.Ok ? (ssid.Length > 0 ? ssid : "—") : "—";
                info.WifiSub = probe.Ok ? (ssid.Length > 0 ? "已连接" : "未连接") : "无法读取";
                info.ModeKnown = false;
                info.IpValue = "—";
            }
            else
            {
                info.AdapterValue = a.Name;
                info.AdapterSub = AdapterTypeText(a) + " · " + AdapterStatusText(a.OperationalStatus);
                if (!probe.Ok)
                {
                    info.WifiValue = "无法读取";
                    info.WifiSub = ShortWifiHint(probe.Error);
                }
                else if (ssid.Length > 0) { info.WifiValue = ssid; info.WifiSub = "已连接"; }
                else { info.WifiValue = "—"; info.WifiSub = "未连接"; }

                bool dhcp = NetOps.IsDhcp(a);
                info.ModeKnown = true;
                info.ModeIsDhcp = dhcp;
                info.ModeValue = dhcp ? "自动 (DHCP)" : "手动静态";

                var ips = NetOps.GetIPv4List(a);
                var dns = NetOps.GetDnsList(a);
                info.IpValue = ips.Count > 0 ? string.Join(", ", ips.ToArray()) : "—";
                if (dns.Count > 0) info.IpSub = "DNS " + string.Join(", ", dns.ToArray());
                else info.IpSub = dhcp ? "DNS 自动" : "DNS 未设置";
            }
            statusCard.SetInfo(info);
            statusCard.AccessibleName = "目标网卡 " + info.AdapterValue + "，当前 WiFi " + info.WifiValue +
                "，IPv4 " + info.IpValue;

            WifiEntry e1 = settings.GetEntry("上网", settings.Wifi1);
            WifiEntry e2 = settings.GetEntry("局域网", settings.Wifi2);
            internetCard.IsCurrent = probe.Ok && e1 != null && ssid == e1.Ssid && NetOps.IsAlreadyDhcp(settings.Adapter);
            lanCard.IsCurrent = probe.Ok && e2 != null && ssid == e2.Ssid && NetOps.IsAlreadyStatic(settings.Adapter, e2.Ip, e2.Mask);
            SyncFloatingState();
        }

        private static string ShortWifiHint(string raw)
        {
            string lower = (raw ?? "").ToLowerInvariant();
            if (lower.IndexOf("location") >= 0 || (raw ?? "").IndexOf("位置") >= 0) return "请开启位置权限";
            if (lower.IndexOf("elevation") >= 0 || lower.IndexOf("error 5") >= 0 || (raw ?? "").IndexOf("管理员") >= 0) return "需要管理员权限";
            return "请检查 WLAN 服务与位置权限";
        }

        private static string AdapterTypeText(NetworkInterface ni)
        {
            NetworkInterfaceType t = ni.NetworkInterfaceType;
            if (t == NetworkInterfaceType.Wireless80211) return "无线";
            if (t == NetworkInterfaceType.Ethernet || t == NetworkInterfaceType.GigabitEthernet ||
                t == NetworkInterfaceType.FastEthernetT || t == NetworkInterfaceType.FastEthernetFx) return "以太网";
            if (t == NetworkInterfaceType.Ppp) return "拨号";
            if (t == NetworkInterfaceType.Loopback) return "回环";
            if (t == NetworkInterfaceType.Tunnel) return "隧道";
            return "其他";
        }

        private static string AdapterStatusText(OperationalStatus s)
        {
            switch (s)
            {
                case OperationalStatus.Up: return "已连接";
                case OperationalStatus.Down: return "已断开";
                case OperationalStatus.Dormant: return "休眠";
                case OperationalStatus.NotPresent: return "未插入";
                case OperationalStatus.LowerLayerDown: return "下层断开";
                case OperationalStatus.Testing: return "测试中";
                default: return "未知";
            }
        }

        // ---------- 交互状态 ----------

        private void ApplyInteractiveState()
        {
            if (internetCard == null) return;
            bool net = !busy && cfgOk;
            internetCard.Enabled = net;
            lanCard.Enabled = net;
            internetBox.Enabled = net;
            lanBox.Enabled = net;
            adapterBox.Enabled = net;
            conflictRow.Enabled = net;
            refreshButton.Enabled = !busy;
            logCard.EditButton.Enabled = !busy;
            logCard.HelpButton.Enabled = !busy;
            logCard.ClearButton.Enabled = !busy;
            themeSeg.Enabled = !busy;
            floatingToggle.Enabled = !busy;
            statusCard.CaptureButton.Enabled = !busy && cfgOk && !string.IsNullOrEmpty(statusCard.Info.WifiValue)
                && statusCard.Info.WifiValue != "无法读取";
        }

        private void SetBusy(bool value)
        {
            busy = value;
            ApplyInteractiveState();
            Application.DoEvents();
        }

        private void Log(string msg)
        {
            if (logCard == null) return;
            logCard.Append(DateTime.Now.ToString("HH:mm:ss") + "  " + msg + "\r\n");
            Application.DoEvents();
        }

        // ---------- 绑定 / 网卡 / 开关 / 刷新 ----------

        private void SaveAndReload(string message)
        {
            try { ConfigStore.Save(ConfigPath, settings); }
            catch (Exception ex) { Log("保存配置失败：" + ex.Message); return; }
            if (!string.IsNullOrEmpty(message)) Log(message);
            LoadSettingsAndRefresh(true);
        }

        private void InternetBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (loading || busy) return;
            string ssid = internetBox.SelectedValue ?? "";
            if (string.Equals(ssid, settings.Wifi1, StringComparison.OrdinalIgnoreCase)) return;
            settings.Wifi1 = ssid;
            SaveAndReload(ssid.Length > 0 ? "已绑定上网 WiFi：「" + ssid + "」" : "已解除上网 WiFi 绑定");
        }

        private void LanBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (loading || busy) return;
            string ssid = lanBox.SelectedValue ?? "";
            if (string.Equals(ssid, settings.Wifi2, StringComparison.OrdinalIgnoreCase)) return;
            settings.Wifi2 = ssid;
            SaveAndReload(ssid.Length > 0 ? "已绑定局域网 WiFi：「" + ssid + "」" : "已解除局域网 WiFi 绑定");
        }

        private void AdapterBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (loading || busy) return;
            string name = adapterBox.SelectedValue ?? "";
            if (name.Length == 0 || string.Equals(name, settings.Adapter, StringComparison.OrdinalIgnoreCase)) return;
            settings.Adapter = name;
            SaveAndReload("已选择目标网卡：「" + name + "」");
        }

        private void ConflictRow_CheckedChanged(object sender, EventArgs e)
        {
            if (loading || busy) return;
            settings.ConflictCheck = conflictRow.Checked;
            SaveAndReload("IP 冲突检测已" + (settings.ConflictCheck ? "开启" : "关闭"));
        }

        private void Refresh_Click(object sender, EventArgs e) { RefreshNow(); }

        private void RefreshNow()
        {
            if (busy) return;
            bool ok = LoadSettingsAndRefresh(false);
            Log(ok ? "已刷新网卡、WiFi 与状态。" : "刷新失败，请查看上面的配置错误。");
        }

        // ---------- 模式切换 ----------

        private void FloatingToggle_Click(object sender, EventArgs e)
        {
            if (!busy) SetFloatingMode(!floatingEnabled);
        }

        private void SetFloatingMode(bool on, bool save = true)
        {
            floatingEnabled = on;
            if (floatingToggle != null) floatingToggle.On = on;
            if (on)
            {
                if (floating == null || floating.IsDisposed)
                    floating = new FloatingSwitch(FloatingRequest, ExitFloatingMode, floatingPos);
                floating.ApplyTheme();
                SyncFloatingState(false);
                floating.Reposition(floatingPos);
                floating.Show();
                floatingStatusTimer.Start();
                Hide();
            }
            else
            {
                floatingStatusTimer.Stop();
                if (floating != null && !floating.IsDisposed)
                {
                    floatingPos = floating.Location;
                    floating.Hide();
                }
                Show();
                Activate();
            }
            if (save)
            {
                try { ConfigStore.SaveFloating(ConfigPath, on); }
                catch (Exception ex) { Log("保存悬浮窗设置失败：" + ex.Message); }
            }
        }

        private void ExitFloatingMode()
        {
            try { BeginInvoke(new Action(delegate { if (!IsDisposed) SetFloatingMode(false); })); }
            catch { if (!IsDisposed) SetFloatingMode(false); }
        }

        private void SyncFloatingState(bool animate = true)
        {
            if (floating == null || floating.IsDisposed || !floatingEnabled) return;
            bool ok1 = internetCard != null && internetCard.IsCurrent;
            bool ok2 = lanCard != null && lanCard.IsCurrent;
            bool isLan = ok2 ? true : (!ok1 && statusCard != null && statusCard.Info.ModeKnown && !statusCard.Info.ModeIsDhcp);
            floating.UpdateState(isLan, (isLan ? ok2 : ok1) ? PillStatus.Ok : PillStatus.Failed, animate);
        }

        private void FloatingRequest(bool isLan)
        {
            if (busy || !floatingEnabled) return;
            // 点击后先滑到目标侧并显示黄色（切换中），切换完成后再按实际状态刷新绿/红
            if (floating != null && !floating.IsDisposed) floating.UpdateState(isLan, PillStatus.Switching, true);
            Application.DoEvents();
            if (isLan) BtnLan_Click(null, EventArgs.Empty);
            else BtnInternet_Click(null, EventArgs.Empty);
            SyncFloatingState();
        }

        private void FloatingStatusTimer_Tick(object sender, EventArgs e)
        {
            if (busy || loading || !floatingEnabled || !IsHandleCreated) return;
            try { RefreshStatus(); } catch { }
        }

        private void BtnInternet_Click(object sender, EventArgs e)
        {
            if (busy) return;
            if (!EnsureReadyForSwitch()) return;
            WifiEntry entry = settings.GetEntry("上网", settings.Wifi1);
            if (entry == null) { Log("尚未绑定上网 WiFi，请在下方「上网 WiFi」中选择。"); return; }
            string adapter = settings.Adapter;
            WifiProbeResult probe = NetOps.ProbeWifi(adapter);
            if (!probe.Ok) { Log(NetOps.WifiHint(probe.Error)); RefreshStatus(); return; }

            Log("==== 切换到上网模式：" + entry.Ssid + " ====");
            SetBusy(true);
            NetState st = null;
            try
            {
                st = NetOps.CaptureNetState(adapter);
                NetOps.SetDhcp(adapter);
                Log("已设为自动获取 IP 和 DNS (DHCP)");
                NetOps.ConnectWifi(entry, adapter, Log);
                if (WaitForDhcpAddress(adapter, 12)) Log("完成。");
                else Log("WiFi 已连接；IPv4 地址尚未就绪，请稍后点「刷新」查看。");
            }
            catch (Exception ex)
            {
                Log("失败：" + ex.Message);
                Rollback(st);
            }
            finally
            {
                SetBusy(false);
                LoadSettingsAndRefresh(true);
            }
        }

        private void BtnLan_Click(object sender, EventArgs e)
        {
            if (busy) return;
            if (!EnsureReadyForSwitch()) return;
            WifiEntry entry = settings.GetEntry("局域网", settings.Wifi2);
            if (entry == null) { Log("尚未绑定局域网 WiFi，请在下方「局域网 WiFi」中选择。"); return; }
            try { NetOps.ValidateStaticAddress(entry.Ip, entry.Mask); }
            catch (Exception ex) { Log("WiFi 库中的局域网配置不合法：" + ex.Message); return; }
            string adapter = settings.Adapter;
            WifiProbeResult probe = NetOps.ProbeWifi(adapter);
            if (!probe.Ok) { Log(NetOps.WifiHint(probe.Error)); RefreshStatus(); return; }

            Log("==== 切换到局域网模式：" + entry.Ssid + " (" + entry.Ip + " / " + entry.Mask + ") ====");
            SetBusy(true);
            NetState st = null;
            try
            {
                st = NetOps.CaptureNetState(adapter);
                NetOps.ConnectWifi(entry, adapter, Log);
                ThreadSleepWithPump(1500);
                if (settings.ConflictCheck)
                {
                    if (NetOps.IsOnSubnet(adapter, entry.Ip, entry.Mask))
                    {
                        string conflict = NetOps.TestIpConflict(entry.Ip, entry.Mask, adapter);
                        if (conflict != null)
                            throw new Exception("IP 冲突！" + entry.Ip + " 已被局域网内设备占用（MAC：" + conflict + "），请在 WiFi 库换一个 IP");
                        Log("IP 冲突预检：未发现占用响应（ARP 探测受路由/AP 隔离影响，设置后将复检）");
                    }
                    else Log("当前网卡还不在目标网段，跳过 ARP 预检；设置静态 IP 后将立即复检。");
                }
                else Log("IP 冲突检测：已关闭");

                NetOps.SetStatic(adapter, entry.Ip, entry.Mask, "");
                Log("已设为静态 IP：" + entry.Ip + " / " + entry.Mask);
                ThreadSleepWithPump(1500);

                if (settings.ConflictCheck)
                {
                    string conflict2 = NetOps.TestIpConflict(entry.Ip, entry.Mask, adapter);
                    if (conflict2 != null)
                        throw new Exception("IP 冲突！" + entry.Ip + " 在设置后被占用（MAC：" + conflict2 + "），请在 WiFi 库换一个 IP");
                    Log("IP 冲突复检：未发现占用响应");
                }
                Log("局域网自检：同网段发现 " + NetOps.CountLanNeighbors(entry.Ip, entry.Mask) + " 个 ARP 邻居（不含本机）");
                Log("完成。");
            }
            catch (Exception ex)
            {
                Log("失败：" + ex.Message);
                Rollback(st);
            }
            finally
            {
                SetBusy(false);
                LoadSettingsAndRefresh(true);
            }
        }

        private bool EnsureReadyForSwitch()
        {
            if (!cfgOk) { Log("配置无效，请先修正配置文件后点「刷新」。"); return false; }
            string adapter = settings.Adapter;
            if (NetOps.GetAdapter(adapter) == null) { Log("找不到网卡「" + adapter + "」，请重新选择目标网卡。"); return false; }
            if (!NetOps.IsWirelessAdapter(adapter))
            {
                Log("目标网卡「" + adapter + "」不是无线网卡；上网 / 局域网模式的 WiFi 切换需要选择无线网卡。");
                return false;
            }
            return true;
        }

        private bool WaitForDhcpAddress(string adapter, int seconds)
        {
            DateTime start = DateTime.Now;
            while ((DateTime.Now - start).TotalSeconds < seconds)
            {
                NetworkInterface ni = NetOps.GetAdapter(adapter);
                if (ni != null && NetOps.GetIPv4List(ni).Count > 0) return true;
                ThreadSleepWithPump(600);
            }
            return false;
        }

        private void ThreadSleepWithPump(int ms)
        {
            DateTime end = DateTime.Now.AddMilliseconds(ms);
            while (DateTime.Now < end)
            {
                Application.DoEvents();
                int remain = (int)(end - DateTime.Now).TotalMilliseconds;
                if (remain <= 0) break;
                System.Threading.Thread.Sleep(Math.Min(80, remain));
            }
        }

        private void Rollback(NetState st)
        {
            if (st == null) { Log("未能捕获切换前的状态，无法自动回滚。"); return; }
            try
            {
                NetOps.Restore(st);
                Log("已自动回滚到切换前的网络设置。");
            }
            catch (Exception ex)
            {
                Log("回滚不完整：" + ex.Message);
            }
        }

        // ---------- WiFi 库编辑与帮助 ----------

        private void CaptureWifi_Click(object sender, EventArgs e)
        {
            if (busy || !cfgOk) return;
            try
            {
                CaptureResult cap = NetOps.CaptureCurrentWifi(settings.Adapter);
                Settings fresh = ConfigStore.Read(ConfigPath, WifiLibPath);
                var table = cap.IsLan ? fresh.Lan : fresh.Internet;
                var other = cap.IsLan ? fresh.Internet : fresh.Lan;
                bool replaced = table.ContainsKey(cap.Entry.Ssid);
                bool moved = other.Remove(cap.Entry.Ssid);
                ConfigStore.ValidateEntry(cap.Entry);
                table[cap.Entry.Ssid] = cap.Entry;
                if (cap.IsLan) fresh.Wifi2 = cap.Entry.Ssid;
                else fresh.Wifi1 = cap.Entry.Ssid;
                ConfigStore.SaveLibrary(WifiLibPath, fresh.Internet.Values.ToList(), fresh.Lan.Values.ToList());
                ConfigStore.Save(ConfigPath, fresh);
                LoadSettingsAndRefresh(true);
                string slot = cap.IsLan ? "② 局域网" : "① 上网";
                Log((replaced ? "已更新" : (moved ? "已移动" : "已采集")) + "「" + cap.Entry.Ssid + "」→ " + slot +
                    (cap.IsLan ? " (" + cap.Entry.Ip + " / " + cap.Entry.Mask + ")" : "") + "，绑定已同步。");
                if (!string.IsNullOrEmpty(cap.PasswordNote)) Log(cap.PasswordNote);
                if (!string.IsNullOrEmpty(cap.DnsNote)) Log(cap.DnsNote);
            }
            catch (Exception ex) { Log("采集当前 WiFi 失败：" + ex.Message); }
        }

        private void ClearLog_Click(object sender, EventArgs e)
        {
            if (busy) return;
            logCard.Box.Clear();
        }

        private void EditLib_Click(object sender, EventArgs e)
        {
            if (busy) return;
            try
            {
                Settings snapshot = ConfigStore.Read(ConfigPath, WifiLibPath);
                using (var dlg = new WifiLibraryForm(snapshot, ConfigPath, WifiLibPath))
                {
                    dlg.ShowDialog(this);
                    if (dlg.Saved)
                    {
                        bool ok = LoadSettingsAndRefresh(true);
                        Log(ok ? "WiFi 库已保存并刷新。" : "WiFi 库已保存，但刷新配置失败，请点「刷新」。");
                    }
                }
            }
            catch (Exception ex) { Log("打开 WiFi 库管理失败：" + ex.Message); }
        }

        private void Help_Click(object sender, EventArgs e) { if (!busy) ShowHelp(); }

        private void ShowHelp()
        {
            if (activeHelp != null && !activeHelp.IsDisposed) { activeHelp.Activate(); return; }
            using (var h = new HelpForm())
            {
                activeHelp = h;
                try { h.ShowDialog(this); }
                finally { activeHelp = null; }
            }
        }

        private void MainForm_Activated(object sender, EventArgs e)
        {
            if (busy || loading || !IsHandleCreated || !Visible) return;
            if ((DateTime.UtcNow - lastRefreshUtc).TotalMilliseconds < 600) return;
            LoadSettingsAndRefresh(true);
        }
    }
}
