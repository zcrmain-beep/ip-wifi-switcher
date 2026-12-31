// IP + WiFi 一键切换 — 单文件 WinForms 版（.NET Framework 4.0+，无第三方依赖）
// 编译：csc /target:winexe /optimize+ /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /out:IP切换.exe src\IpWifiSwitcher.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace IpWifiSwitcher
{
    internal class WifiEntry
    {
        public string Ssid;
        public string Password;
        public string Ip;
        public string Mask;
        public string Category; // "上网" / "局域网"
        public string Slot { get { return Category == "上网" ? "Wifi1" : "Wifi2"; } }
    }

    internal class Settings
    {
        public string Adapter = "WLAN";
        public string Wifi1 = "";
        public string Wifi2 = "";
        public bool ConflictCheck = true;
        public Dictionary<string, WifiEntry> Internet = new Dictionary<string, WifiEntry>(StringComparer.Ordinal);
        public Dictionary<string, WifiEntry> Lan = new Dictionary<string, WifiEntry>(StringComparer.Ordinal);

        public WifiEntry GetEntry(string category, string name)
        {
            var table = category == "上网" ? Internet : Lan;
            if (string.IsNullOrEmpty(name)) return null;
            if (table.ContainsKey(name)) return table[name];
            foreach (var kv in table)
                if (string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase)) return kv.Value;
            return null;
        }

        public List<WifiEntry> AllEntries()
        {
            var list = new List<WifiEntry>();
            list.AddRange(Internet.Values);
            list.AddRange(Lan.Values);
            return list;
        }
    }

    internal class CmdResult
    {
        public int Code;
        public string Output;
    }

    internal class NetState
    {
        public string AdapterName;
        public bool Dhcp;
        public List<string[]> Addresses = new List<string[]>(); // {ip, mask, gateway}
        public List<string> Dns = new List<string>();
        public string Ssid;
    }

    internal class MainForm : Form
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private static string ConfigPath;
        private static string WifiLibPath;

        [DllImport("iphlpapi.dll", ExactSpelling = true)]
        private static extern int SendARP(int DestIP, int SrcIP, byte[] pMacAddr, ref int PhyAddrLen);

        [DllImport("kernel32.dll")]
        private static extern int GetConsoleOutputCP();

        private bool loading = true;
        private bool busy = false;
        private Settings settings = new Settings();
        private System.Windows.Forms.Timer libTimer;
        private DateTime libMtime;

        private Label lblTitle, lblSub, lblHint;
        private Label lAdapter, lWifi, lMode, lIp;
        private Button btnInternet, btnLan, btnApplyWifi, btnApplyAdapter, btnEditLib, btnRefresh, btnHelp;
        private ComboBox cmbWifi, cmbAdapter;
        private CheckBox chkConflict;
        private TextBox txtLog;
        private Panel pnlHeader, pnlStatus;

        public MainForm()
        {
            string dir = Application.StartupPath;
            ConfigPath = Path.Combine(dir, "ip-config.ini");
            WifiLibPath = Path.Combine(dir, "wifi-library.ini");
            BuildUi();
            libTimer = new System.Windows.Forms.Timer();
            libTimer.Interval = 800;
            libTimer.Tick += LibTimer_Tick;
            this.KeyPreview = true;
            this.KeyDown += MainForm_KeyDown;
            this.Shown += MainForm_Shown;
        }

        private void BuildUi()
        {
            this.Text = "IP + WiFi 一键切换";
            this.Size = new Size(500, 580);
            this.MinimumSize = new Size(460, 520);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Color.FromArgb(244, 247, 250);
            this.Font = new Font("Microsoft YaHei UI", 9F);

            pnlHeader = new Panel { Dock = DockStyle.Top, Height = 62, BackColor = Color.FromArgb(15, 76, 92) };
            lblTitle = new Label { Text = "IP + WiFi 一键切换", ForeColor = Color.White, Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Bold), Location = new Point(18, 8), AutoSize = true };
            lblSub = new Label { Text = "DHCP 上网 / 局域网静态 IP + 对应 WiFi，带冲突预检与失败回滚", ForeColor = Color.FromArgb(190, 225, 232), Location = new Point(18, 38), AutoSize = true };
            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSub);
            this.Controls.Add(pnlHeader);

            pnlStatus = new Panel { Location = new Point(14, 74), Size = new Size(456, 102), BackColor = Color.White };
            pnlStatus.Paint += delegate(object s, PaintEventArgs e) {
                using (var p = new Pen(Color.FromArgb(210, 220, 228))) e.Graphics.DrawRectangle(p, 0, 0, pnlStatus.Width - 1, pnlStatus.Height - 1);
            };
            lAdapter = AddStatusLine(pnlStatus, 0, "目标网卡");
            lWifi = AddStatusLine(pnlStatus, 25, "当前 WiFi");
            lMode = AddStatusLine(pnlStatus, 50, "IPv4 模式");
            lIp = AddStatusLine(pnlStatus, 75, "IPv4 地址");
            this.Controls.Add(pnlStatus);

            btnInternet = new Button { Location = new Point(14, 188), Size = new Size(222, 58), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(34, 139, 102), ForeColor = Color.White, Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold), Cursor = Cursors.Hand };
            btnInternet.FlatAppearance.BorderSize = 0;
            btnInternet.Click += BtnInternet_Click;
            btnLan = new Button { Location = new Point(248, 188), Size = new Size(222, 58), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(37, 99, 170), ForeColor = Color.White, Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold), Cursor = Cursors.Hand };
            btnLan.FlatAppearance.BorderSize = 0;
            btnLan.Click += BtnLan_Click;
            this.Controls.Add(btnInternet);
            this.Controls.Add(btnLan);

            Label sec1 = new Label { Text = "预设与网卡", Location = new Point(14, 258), Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold), ForeColor = Color.FromArgb(40, 60, 75), AutoSize = true };
            this.Controls.Add(sec1);

            Label l1 = new Label { Text = "WiFi 绑定（选一个自动设到 ① 或 ②）", Location = new Point(14, 282), AutoSize = true, ForeColor = Color.FromArgb(70, 85, 95) };
            this.Controls.Add(l1);
            cmbWifi = new ComboBox { Location = new Point(14, 302), Size = new Size(330, 26), DropDownStyle = ComboBoxStyle.DropDownList };
            this.Controls.Add(cmbWifi);
            btnApplyWifi = new Button { Text = "应用绑定", Location = new Point(354, 301), Size = new Size(116, 27), FlatStyle = FlatStyle.Flat };
            btnApplyWifi.Click += BtnApplyWifi_Click;
            this.Controls.Add(btnApplyWifi);

            Label l2 = new Label { Text = "目标网卡（改 IP 的网卡）", Location = new Point(14, 336), AutoSize = true, ForeColor = Color.FromArgb(70, 85, 95) };
            this.Controls.Add(l2);
            cmbAdapter = new ComboBox { Location = new Point(14, 356), Size = new Size(330, 26), DropDownStyle = ComboBoxStyle.DropDownList };
            this.Controls.Add(cmbAdapter);
            btnApplyAdapter = new Button { Text = "应用网卡", Location = new Point(354, 355), Size = new Size(116, 27), FlatStyle = FlatStyle.Flat };
            btnApplyAdapter.Click += BtnApplyAdapter_Click;
            this.Controls.Add(btnApplyAdapter);

            chkConflict = new CheckBox { Text = "启用 IP 冲突检测（连上 WiFi 后预检 + 设 IP 后复检）", Location = new Point(14, 392), Size = new Size(456, 24), AutoSize = false };
            chkConflict.CheckedChanged += ChkConflict_CheckedChanged;
            this.Controls.Add(chkConflict);

            btnEditLib = new Button { Text = "编辑 WiFi 库", Location = new Point(14, 422), Size = new Size(116, 28), FlatStyle = FlatStyle.Flat };
            btnEditLib.Click += BtnEditLib_Click;
            btnRefresh = new Button { Text = "刷新", Location = new Point(138, 422), Size = new Size(76, 28), FlatStyle = FlatStyle.Flat };
            btnRefresh.Click += delegate(object s, EventArgs e) { LoadSettingsAndRefresh(); };
            btnHelp = new Button { Text = "帮助 / F1", Location = new Point(222, 422), Size = new Size(96, 28), FlatStyle = FlatStyle.Flat };
            btnHelp.Click += delegate(object s, EventArgs e) { using (var h = new HelpForm()) h.ShowDialog(this); };
            this.Controls.Add(btnEditLib);
            this.Controls.Add(btnRefresh);
            this.Controls.Add(btnHelp);

            txtLog = new TextBox { Location = new Point(14, 458), Size = new Size(456, 78), Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Color.FromArgb(28, 32, 36), ForeColor = Color.FromArgb(220, 230, 235), Font = new Font("Consolas", 8.5F), BorderStyle = BorderStyle.FixedSingle };
            this.Controls.Add(txtLog);

            lblHint = new Label { Text = "ESC 关闭窗口 · F1 帮助 · 修改 wifi-library.ini 保存后自动刷新", Location = new Point(14, 541), AutoSize = true, ForeColor = Color.FromArgb(120, 135, 145) };
            this.Controls.Add(lblHint);
        }

        private Label AddStatusLine(Panel p, int y, string caption)
        {
            Label c = new Label { Text = caption, Location = new Point(12, y + 3), Size = new Size(66, 20), ForeColor = Color.FromArgb(100, 115, 125) };
            Label v = new Label { Location = new Point(80, y + 3), Size = new Size(362, 20), ForeColor = Color.FromArgb(25, 45, 60), Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold) };
            p.Controls.Add(c);
            p.Controls.Add(v);
            return v;
        }

        private void MainForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) this.Close();
            else if (e.KeyCode == Keys.F1) { using (var h = new HelpForm()) h.ShowDialog(this); }
        }

        private void MainForm_Shown(object sender, EventArgs e)
        {
            LoadSettingsAndRefresh();
            Log("就绪。选择 ① 上网模式 或 ② 局域网模式。");
        }

        private void Log(string msg)
        {
            txtLog.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + msg + Environment.NewLine);
            txtLog.SelectionStart = txtLog.TextLength;
            txtLog.ScrollToCaret();
            Application.DoEvents();
        }

        private void SetBusy(bool value)
        {
            busy = value;
            btnInternet.Enabled = !value;
            btnLan.Enabled = !value;
            btnApplyWifi.Enabled = !value;
            btnApplyAdapter.Enabled = !value;
            btnEditLib.Enabled = !value;
            btnRefresh.Enabled = !value;
            btnHelp.Enabled = !value;
            cmbWifi.Enabled = !value;
            cmbAdapter.Enabled = !value;
            chkConflict.Enabled = !value;
            Application.DoEvents();
        }

        // ---------- 配置读写 ----------
        private Settings ReadSettings()
        {
            var s = new Settings();
            if (File.Exists(ConfigPath))
            {
                foreach (string raw in File.ReadAllLines(ConfigPath, Encoding.UTF8))
                {
                    string t = raw.Trim();
                    if (t.Length == 0 || t[0] == ';' || t[0] == '#') continue;
                    int p = t.IndexOf('=');
                    if (p <= 0) continue;
                    string k = t.Substring(0, p).Trim();
                    string v = t.Substring(p + 1).Trim();
                    if (k == "Adapter") s.Adapter = v;
                    else if (k == "Wifi1") s.Wifi1 = v;
                    else if (k == "Wifi2") s.Wifi2 = v;
                    else if (k == "ConflictCheck") s.ConflictCheck = v != "0";
                }
            }
            if (!File.Exists(WifiLibPath)) throw new Exception("找不到 WiFi 库：" + WifiLibPath);
            string section = "";
            foreach (string raw in File.ReadAllLines(WifiLibPath, Encoding.UTF8))
            {
                string t = raw.Trim();
                if (t.Length == 0 || t[0] == ';' || t[0] == '#') continue;
                if (t.StartsWith("[") && t.EndsWith("]"))
                {
                    section = t.Substring(1, t.Length - 2).Trim().ToUpperInvariant();
                    continue;
                }
                if (section == "INTERNET")
                {
                    string[] p = t.Split(new char[] { '|' }, 2);
                    if (p.Length < 2) throw new Exception("上网 WiFi 格式应为「名字 | 密码」：" + t);
                    string name = p[0].Trim();
                    if (name.Length == 0) throw new Exception("上网 WiFi 名字为空：" + t);
                    s.Internet[name] = new WifiEntry { Ssid = name, Password = p[1].Trim(), Category = "上网" };
                }
                else if (section == "LAN")
                {
                    string[] p = t.Split(new char[] { '|' }, 4);
                    if (p.Length < 4) throw new Exception("局域网 WiFi 格式应为「名字 | 密码 | IP | 子网掩码」：" + t);
                    string name = p[0].Trim();
                    if (name.Length == 0) throw new Exception("局域网 WiFi 名字为空：" + t);
                    s.Lan[name] = new WifiEntry { Ssid = name, Password = p[1].Trim(), Ip = p[2].Trim(), Mask = p[3].Trim(), Category = "局域网" };
                }
            }
            return s;
        }

        private static void SaveConfig(Settings s)
        {
            string text = string.Format("Adapter={0}\r\nWifi1={1}\r\nWifi2={2}\r\nConflictCheck={3}\r\n",
                s.Adapter, s.Wifi1, s.Wifi2, s.ConflictCheck ? "1" : "0");
            File.WriteAllText(ConfigPath, text, Utf8NoBom);
        }

        private void LoadSettingsAndRefresh()
        {
            loading = true;
            try
            {
                settings = ReadSettings();
                ResolveAdapter();
                RefreshStatus();
                RefreshUi();
            }
            catch (Exception ex)
            {
                Log("配置错误：" + ex.Message);
            }
            finally { loading = false; }
        }

        private string ResolveAdapter()
        {
            var all = GetAdapters();
            if (all.Any(n => n.Name == settings.Adapter)) return settings.Adapter;
            var wifi = all.FirstOrDefault(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211);
            if (wifi != null)
            {
                Log("未找到网卡「" + settings.Adapter + "」，自动改用无线网卡「" + wifi.Name + "」");
                settings.Adapter = wifi.Name;
            }
            return settings.Adapter;
        }

        private void RefreshUi()
        {
            var e1 = settings.GetEntry("上网", settings.Wifi1);
            var e2 = settings.GetEntry("局域网", settings.Wifi2);
            btnInternet.Text = e1 != null
                ? string.Format("① 上网模式\r\nDHCP + {0}", e1.Ssid)
                : "① 上网模式\r\n未绑定（在下方选）";
            btnLan.Text = e2 != null
                ? string.Format("② 局域网模式\r\n{0}/{1} + {2}", e2.Ip, e2.Mask, e2.Ssid)
                : "② 局域网模式\r\n未绑定（在下方选）";

            string selWifi = null;
            int selIdx = cmbWifi.SelectedIndex;
            var wifiListOld = settings.AllEntries();
            if (selIdx >= 0 && selIdx < wifiListOld.Count) selWifi = wifiListOld[selIdx].Ssid;
            cmbWifi.Items.Clear();
            var wifiList = settings.AllEntries();
            for (int i = 0; i < wifiList.Count; i++)
            {
                var e = wifiList[i];
                string label = string.Format("[{0}] {1}", e.Category, e.Ssid);
                if (e.Category == "局域网") label += string.Format("  ({0}/{1})", e.Ip, e.Mask);
                if (e.Ssid == settings.Wifi1 || e.Ssid == settings.Wifi2) label += "  *当前*";
                cmbWifi.Items.Add(label);
            }
            if (cmbWifi.Items.Count > 0)
            {
                int idx = -1;
                if (selWifi != null) for (int i = 0; i < wifiList.Count; i++) if (wifiList[i].Ssid == selWifi) { idx = i; break; }
                cmbWifi.SelectedIndex = idx >= 0 ? idx : 0;
            }

            string selAdapter = cmbAdapter.SelectedItem != null ? cmbAdapter.SelectedItem.ToString() : null;
            cmbAdapter.Items.Clear();
            var adapters = GetAdapters();
            foreach (var a in adapters)
            {
                var ips = GetIPv4List(a);
                string type = a.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "无线" : "其他";
                cmbAdapter.Items.Add(string.Format("{0}  [{1}] {2}  {3}{4}",
                    a.Name, a.OperationalStatus, type, string.Join(", ", ips.ToArray()),
                    a.Name == settings.Adapter ? "  *当前*" : ""));
            }
            if (cmbAdapter.Items.Count > 0)
            {
                int idx = -1;
                if (selAdapter != null) for (int i = 0; i < adapters.Count; i++) if (adapters[i].Name == selAdapter) { idx = i; break; }
                cmbAdapter.SelectedIndex = idx >= 0 ? idx : 0;
            }
            chkConflict.Checked = settings.ConflictCheck;
        }

        private void RefreshStatus()
        {
            var a = GetAdapters().FirstOrDefault(n => n.Name == settings.Adapter);
            if (a == null) { lAdapter.Text = "未找到：" + settings.Adapter; return; }
            var ips = GetIPv4List(a);
            var dns = GetDnsList(a);
            string mode = IsDhcp(a) ? "自动获取 (DHCP)" : "手动静态";
            lAdapter.Text = string.Format("{0}  [{1}]", a.Name, a.OperationalStatus);
            lWifi.Text = GetCurrentSsid();
            lMode.Text = mode;
            lIp.Text = ips.Count > 0 ? string.Join(", ", ips.ToArray()) : "(无)";
            if (dns.Count > 0) lIp.Text += "   DNS: " + string.Join(", ", dns.ToArray());
        }

        // ---------- 系统查询辅助 ----------
        private static List<NetworkInterface> GetAdapters()
        {
            return NetworkInterface.GetAllNetworkInterfaces().OrderBy(n => n.Name).ToList();
        }

        private static List<string> GetIPv4List(NetworkInterface ni)
        {
            var list = new List<string>();
            try
            {
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !ua.Address.ToString().StartsWith("169.254."))
                        list.Add(ua.Address.ToString());
                }
            }
            catch { }
            return list;
        }

        private static List<string> GetDnsList(NetworkInterface ni)
        {
            var list = new List<string>();
            try
            {
                foreach (var d in ni.GetIPProperties().DnsAddresses)
                    if (d.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) list.Add(d.ToString());
            }
            catch { }
            return list;
        }

        private static bool IsDhcp(NetworkInterface ni)
        {
            try { return ni.GetIPProperties().GetIPv4Properties().IsDhcpEnabled; }
            catch { return false; }
        }

        private static string Q(string s) { return "\"" + (s ?? "").Replace("\"", "\\\"") + "\""; }

        private static CmdResult Run(string file, string args)
        {
            var psi = new ProcessStartInfo(file, args)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            try
            {
                Encoding enc = Encoding.GetEncoding(GetConsoleOutputCP());
                psi.StandardOutputEncoding = enc;
                psi.StandardErrorEncoding = enc;
            }
            catch { psi.StandardOutputEncoding = Encoding.Default; psi.StandardErrorEncoding = Encoding.Default; }
            using (var p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd();
                string e = p.StandardError.ReadToEnd();
                p.WaitForExit();
                return new CmdResult { Code = p.ExitCode, Output = o + e };
            }
        }

        private static CmdResult Netsh(string args) { return Run("netsh.exe", args); }

        private static string GetCurrentSsid()
        {
            var r = Netsh("wlan show interfaces");
            var m = Regex.Match(r.Output, @"(?m)^\s*SSID\s*:\s*(.+?)\s*$");
            return m.Success ? m.Groups[1].Value.Trim() : "";
        }

        // ---------- IP 配置 ----------
        private static bool IsAlreadyDhcp(string adapter)
        {
            var a = GetAdapters().FirstOrDefault(n => n.Name == adapter);
            return a != null && IsDhcp(a);
        }

        private static bool IsAlreadyStatic(string adapter, string ip, string mask)
        {
            var a = GetAdapters().FirstOrDefault(n => n.Name == adapter);
            if (a == null || IsDhcp(a)) return false;
            try
            {
                foreach (var ua in a.GetIPProperties().UnicastAddresses)
                    if (ua.Address.ToString() == ip && ua.IPv4Mask != null && ua.IPv4Mask.ToString() == mask) return true;
            }
            catch { }
            return false;
        }

        private static void SetDhcp(string adapter)
        {
            if (!IsAlreadyDhcp(adapter))
            {
                var r1 = Netsh("interface ipv4 set address name=" + Q(adapter) + " source=dhcp");
                if (r1.Code != 0 && !IsAlreadyDhcp(adapter))
                    throw new Exception("设置 DHCP IP 失败：" + r1.Output.Trim());
            }
            Netsh("interface ipv4 set dnsservers name=" + Q(adapter) + " source=dhcp");
        }

        private static void SetStatic(string adapter, string ip, string mask, string gateway)
        {
            if (!IsAlreadyStatic(adapter, ip, mask))
            {
                string gw = string.IsNullOrEmpty(gateway) ? "none" : gateway;
                var r1 = Netsh(string.Format("interface ipv4 set address name={0} source=static address={1} mask={2} gateway={3}", Q(adapter), ip, mask, gw));
                if (r1.Code != 0 && !IsAlreadyStatic(adapter, ip, mask))
                    throw new Exception("设置静态 IP 失败：" + r1.Output.Trim());
            }
            Netsh("interface ipv4 set dnsservers name=" + Q(adapter) + " source=dhcp");
        }

        private static NetState CaptureNetState(string adapter)
        {
            var a = GetAdapters().FirstOrDefault(n => n.Name == adapter);
            if (a == null) throw new Exception("找不到网卡：" + adapter);
            var st = new NetState { AdapterName = adapter, Dhcp = IsDhcp(a), Ssid = GetCurrentSsid(), Dns = GetDnsList(a) };
            try
            {
                foreach (var ua in a.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork || ua.Address.ToString().StartsWith("169.254.")) continue;
                    st.Addresses.Add(new string[] { ua.Address.ToString(), ua.IPv4Mask.ToString(), "" });
                }
                foreach (var g in a.GetIPProperties().GatewayAddresses)
                    if (g.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && st.Addresses.Count > 0)
                        st.Addresses[0][2] = g.Address.ToString();
            }
            catch { }
            return st;
        }

        private static void Restore(NetState st)
        {
            if (st.Dhcp) SetDhcp(st.AdapterName);
            else if (st.Addresses.Count > 0) SetStatic(st.AdapterName, st.Addresses[0][0], st.Addresses[0][1], st.Addresses[0][2]);
            else SetDhcp(st.AdapterName);
            if (st.Dns.Count > 0)
            {
                Netsh("interface ipv4 set dnsservers name=" + Q(st.AdapterName) + " source=static address=" + st.Dns[0] + " register=primary validate=no");
                for (int i = 1; i < st.Dns.Count; i++)
                    Netsh("interface ipv4 add dnsservers name=" + Q(st.AdapterName) + " address=" + st.Dns[i] + " validate=no");
            }
            else
                Netsh("interface ipv4 set dnsservers name=" + Q(st.AdapterName) + " source=dhcp");
            if (!string.IsNullOrEmpty(st.Ssid) && st.Ssid != GetCurrentSsid())
                Netsh("wlan connect name=" + Q(st.Ssid));
        }

        // ---------- WiFi 连接 ----------
        private static void SyncWifiPassword(WifiEntry e)
        {
            if (string.IsNullOrEmpty(e.Password)) return;
            var r = Netsh("wlan show profile name=" + Q(e.Ssid) + " key=clear");
            if (r.Code != 0) return;
            if (r.Output.IndexOf("Enterprise", StringComparison.OrdinalIgnoreCase) >= 0 || r.Output.Contains("802.1X")) return;
            var m = Regex.Match(r.Output, @"(?m)^\s*Key Content\s*:\s*(.+?)\s*$");
            if (m.Success && m.Groups[1].Value.Trim() == e.Password) return;
            var r2 = Netsh("wlan set profileparameter name=" + Q(e.Ssid) + " keyMaterial=" + Q(e.Password));
            if (r2.Code == 0) return; // 同步成功
        }

        private static void ConnectWifi(WifiEntry e, Action<string> log)
        {
            if (string.IsNullOrEmpty(e.Ssid)) throw new Exception("WiFi 名字为空");
            SyncWifiPassword(e);
            if (GetCurrentSsid() == e.Ssid) { log("已连 WiFi：" + e.Ssid); return; }
            if (Netsh("wlan show profile name=" + Q(e.Ssid)).Code != 0)
            {
                if (string.IsNullOrEmpty(e.Password)) throw new Exception("未找到已保存的 WiFi 配置「" + e.Ssid + "」，且库里没有密码");
                string s = System.Security.SecurityElement.Escape(e.Ssid), p = System.Security.SecurityElement.Escape(e.Password);
                string xml = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" +
                    "<WLANProfile xmlns=\"http://www.microsoft.com/networking/WLAN/profile/v1\">" +
                    "<name>" + s + "</name><SSIDConfig><SSID><name>" + s + "</name></SSID></SSIDConfig>" +
                    "<connectionType>ESS</connectionType><connectionMode>auto</connectionMode><MSM><security>" +
                    "<authEncryption><authentication>WPA2PSK</authentication><encryption>AES</encryption><useOneX>false</useOneX></authEncryption>" +
                    "<sharedKey><keyType>passPhrase</keyType><protected>false</protected><keyMaterial>" + p + "</keyMaterial></sharedKey>" +
                    "</security></MSM></WLANProfile>";
                string tmp = Path.Combine(Path.GetTempPath(), "ipswitch_wifi_" + Guid.NewGuid().ToString("N") + ".xml");
                File.WriteAllText(tmp, xml, new UTF8Encoding(true));
                var r = Netsh("wlan add profile filename=" + Q(tmp) + " user=all");
                try { File.Delete(tmp); } catch { }
                if (r.Code != 0) throw new Exception("导入 WiFi 配置「" + e.Ssid + "」失败：" + r.Output.Trim());
                log("已导入 WiFi 配置：" + e.Ssid);
            }
            Netsh("wlan disconnect");
            var c = Netsh("wlan connect name=" + Q(e.Ssid));
            if (c.Code != 0) throw new Exception("连接 WiFi「" + e.Ssid + "」失败：" + c.Output.Trim());
            log("正在连接 WiFi「" + e.Ssid + "」...");
            var start = DateTime.Now;
            while ((DateTime.Now - start).TotalSeconds < 25)
            {
                Thread.Sleep(2000);
                if (GetCurrentSsid() == e.Ssid) { log("已连接 WiFi：" + e.Ssid); return; }
                log(string.Format("正在连接「{0}」({1}/25 秒)...", e.Ssid, (int)(DateTime.Now - start).TotalSeconds));
            }
            throw new Exception("等待连接 WiFi「" + e.Ssid + "」超时（当前：" + GetCurrentSsid() + "）");
        }

        // ---------- IP 冲突检测 & 局域网自检 ----------
        private static string TestIpConflict(string ip, string adapter)
        {
            var a = GetAdapters().FirstOrDefault(n => n.Name == adapter);
            if (a == null) return null;
            string myMac = BitConverter.ToString(a.GetPhysicalAddress().GetAddressBytes()).Replace("-", "").ToUpperInvariant();
            int dest = BitConverter.ToInt32(IPAddress.Parse(ip).GetAddressBytes(), 0);
            for (int i = 0; i < 3; i++)
            {
                byte[] mac = new byte[6];
                int len = 6;
                int ret = SendARP(dest, 0, mac, ref len);
                if (ret == 0 && len >= 6)
                {
                    string reply = BitConverter.ToString(mac, 0, len).Replace("-", "").ToUpperInvariant();
                    if (reply != myMac) return reply;
                }
                Thread.Sleep(400);
            }
            return null;
        }

        private static int CountLanNeighbors(string ip, string mask)
        {
            string[] ipb = ip.Split('.'), mb = mask.Split('.');
            int[] o = new int[4], net = new int[4];
            for (int i = 0; i < 4; i++) { o[i] = int.Parse(mb[i]); net[i] = int.Parse(ipb[i]) & o[i]; }
            var r = Netsh("interface ipv4 show neighbors");
            int count = 0;
            foreach (string line in Regex.Split(r.Output, @"\r?\n"))
            {
                var m = Regex.Match(line, @"^\s*(\d+\.\d+\.\d+\.\d+)\s+([0-9a-fA-F-]{17})");
                if (!m.Success) continue;
                string a = m.Groups[1].Value;
                if (a == ip) continue;
                string[] ab = a.Split('.');
                bool same = true;
                for (int i = 0; i < 4; i++) if ((int.Parse(ab[i]) & o[i]) != net[i]) { same = false; break; }
                if (same) count++;
            }
            return count;
        }

        // ---------- 按钮动作 ----------
        private void BtnInternet_Click(object sender, EventArgs e)
        {
            var entry = settings.GetEntry("上网", settings.Wifi1);
            if (entry == null) { Log("尚未绑定上网 WiFi，请在下方选择一个上网类 WiFi 并点「应用绑定」"); return; }
            if (GetCurrentSsid() == entry.Ssid && IsAlreadyDhcp(settings.Adapter))
            {
                Log("当前已经是目标状态：" + entry.Ssid + " + 自动获取 IP/DNS，无需切换。");
                return;
            }
            SetBusy(true);
            var st = CaptureNetState(settings.Adapter);
            try
            {
                Log("==== 切换到上网模式：" + entry.Ssid + " ====");
                SetDhcp(settings.Adapter);
                Log("已设为自动获取 IP 和 DNS (DHCP)");
                ConnectWifi(entry, Log);
                Thread.Sleep(1000);
                LoadSettingsAndRefresh();
                Log("完成。");
            }
            catch (Exception ex)
            {
                Log("失败：" + ex.Message);
                try
                {
                    if (st.Dhcp) { SetDhcp(st.AdapterName); Log("已保持 DHCP + DNS 自动（未回滚到静态 IP）。"); }
                    else { Restore(st); Log("已自动回滚到切换前的网络设置。"); }
                }
                catch (Exception ex2) { Log("回滚失败：" + ex2.Message); }
            }
            finally { SetBusy(false); }
        }

        private void BtnLan_Click(object sender, EventArgs e)
        {
            var entry = settings.GetEntry("局域网", settings.Wifi2);
            if (entry == null) { Log("尚未绑定局域网 WiFi，请在下方选择一个局域网 WiFi 并点「应用绑定」"); return; }
            if (!IsValidIPv4(entry.Ip)) { Log("库里的 IP 不合法：" + entry.Ip); return; }
            if (MaskToPrefix(entry.Mask) < 0) { Log("库里的子网掩码不合法：" + entry.Mask); return; }
            if (GetCurrentSsid() == entry.Ssid && IsAlreadyStatic(settings.Adapter, entry.Ip, entry.Mask))
            {
                Log("当前已经是目标状态：" + entry.Ssid + " + " + entry.Ip + "/" + entry.Mask + "，无需切换。");
                return;
            }
            SetBusy(true);
            var st = CaptureNetState(settings.Adapter);
            try
            {
                Log("==== 切换到局域网模式：" + entry.Ssid + " (" + entry.Ip + "/" + entry.Mask + ") ====");
                ConnectWifi(entry, Log);
                Thread.Sleep(2000);
                if (settings.ConflictCheck)
                {
                    string conflict = TestIpConflict(entry.Ip, settings.Adapter);
                    if (conflict != null)
                        throw new Exception("IP 冲突！" + entry.Ip + " 已被局域网内设备占用（MAC：" + conflict + "），请编辑 WiFi 库换一个 IP");
                    Log("IP 冲突预检：通过");
                }
                else Log("IP 冲突检测：已关闭（勾选下方复选框可开启）");
                SetStatic(settings.Adapter, entry.Ip, entry.Mask, "");
                Log("已设为静态 IP：" + entry.Ip + " / " + entry.Mask);
                Thread.Sleep(2000);
                if (settings.ConflictCheck)
                {
                    string conflict2 = TestIpConflict(entry.Ip, settings.Adapter);
                    if (conflict2 != null)
                        throw new Exception("IP 冲突！" + entry.Ip + " 在设置后被占用（MAC：" + conflict2 + "），请编辑 WiFi 库换一个 IP");
                }
                Log("局域网自检：同网段发现 " + CountLanNeighbors(entry.Ip, entry.Mask) + " 个 ARP 邻居（不含本机）");
                LoadSettingsAndRefresh();
                Log("完成。");
            }
            catch (Exception ex)
            {
                Log("失败：" + ex.Message);
                try { Restore(st); Log("已自动回滚到切换前的网络设置。"); }
                catch (Exception ex2) { Log("回滚失败：" + ex2.Message); }
            }
            finally { SetBusy(false); }
        }

        private static bool IsValidIPv4(string s)
        {
            IPAddress a;
            return IPAddress.TryParse(s, out a) && a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork;
        }

        private static int MaskToPrefix(string mask)
        {
            if (!IsValidIPv4(mask)) return -1;
            string[] o = mask.Split('.');
            long val = long.Parse(o[0]) * 16777216 + long.Parse(o[1]) * 65536 + long.Parse(o[2]) * 256 + long.Parse(o[3]);
            int prefix = 0;
            for (int i = 31; i >= 0; i--) { if ((val & (1L << i)) != 0) prefix++; else break; }
            long expected = 0;
            for (int i = 31; i >= 32 - prefix; i--) expected |= (1L << i);
            return val == expected ? prefix : -1;
        }

        private void BtnApplyWifi_Click(object sender, EventArgs e)
        {
            int idx = cmbWifi.SelectedIndex;
            var list = settings.AllEntries();
            if (idx < 0 || idx >= list.Count) return;
            var chosen = list[idx];
            if (chosen.Category == "上网") settings.Wifi1 = chosen.Ssid;
            else settings.Wifi2 = chosen.Ssid;
            SaveConfig(settings);
            LoadSettingsAndRefresh();
            Log("已绑定：" + chosen.Slot + " -> " + chosen.Category + "「" + chosen.Ssid + "」");
        }

        private void BtnApplyAdapter_Click(object sender, EventArgs e)
        {
            int idx = cmbAdapter.SelectedIndex;
            var list = GetAdapters();
            if (idx < 0 || idx >= list.Count) return;
            settings.Adapter = list[idx].Name;
            SaveConfig(settings);
            LoadSettingsAndRefresh();
            Log("已选择网卡：" + settings.Adapter);
        }

        private void ChkConflict_CheckedChanged(object sender, EventArgs e)
        {
            if (loading) return;
            settings.ConflictCheck = chkConflict.Checked;
            SaveConfig(settings);
            Log("IP 冲突检测已" + (settings.ConflictCheck ? "开启" : "关闭"));
        }

        private void BtnEditLib_Click(object sender, EventArgs e)
        {
            try
            {
                libMtime = File.GetLastWriteTimeUtc(WifiLibPath);
                Process.Start(new ProcessStartInfo("notepad.exe", Q(WifiLibPath)) { UseShellExecute = true });
                libTimer.Start();
                Log("已打开 WiFi 库，保存后自动刷新...");
            }
            catch (Exception ex) { Log("打开失败：" + ex.Message); }
        }

        private void LibTimer_Tick(object sender, EventArgs e)
        {
            try
            {
                DateTime now = File.GetLastWriteTimeUtc(WifiLibPath);
                if (now != libMtime)
                {
                    libMtime = now;
                    libTimer.Stop();
                    LoadSettingsAndRefresh();
                    Log("检测到 WiFi 库已保存，已刷新。");
                }
            }
            catch { libTimer.Stop(); }
        }
    }

    internal class HelpForm : Form
    {
        private const string GithubProfile = "https://github.com/zcrmain-beep";
        private const string GithubRepo = "https://github.com/zcrmain-beep/ip-wifi-switcher";

        public HelpForm()
        {
            this.Text = "使用帮助";
            this.Size = new Size(560, 600);
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Color.FromArgb(244, 247, 250);
            this.Font = new Font("Microsoft YaHei UI", 9F);
            this.KeyPreview = true;
            this.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) this.Close(); };

            Panel head = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Color.FromArgb(15, 76, 92) };
            head.Controls.Add(new Label { Text = "IP + WiFi 一键切换 · 使用帮助", ForeColor = Color.White, Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Bold), Location = new Point(16, 13), AutoSize = true });
            this.Controls.Add(head);

            TextBox txt = new TextBox
            {
                Location = new Point(14, 64),
                Size = new Size(516, 418),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Microsoft YaHei UI", 9F),
                Text = HelpText()
            };
            this.Controls.Add(txt);

            LinkLabel lnkProfile = new LinkLabel { Text = "作者 GitHub：" + GithubProfile, Location = new Point(16, 494), AutoSize = true };
            lnkProfile.Links.Add(0, lnkProfile.Text.Length, GithubProfile);
            lnkProfile.LinkClicked += OpenLink;
            this.Controls.Add(lnkProfile);

            LinkLabel lnkRepo = new LinkLabel { Text = "开源项目：" + GithubRepo, Location = new Point(16, 518), AutoSize = true };
            lnkRepo.Links.Add(0, lnkRepo.Text.Length, GithubRepo);
            lnkRepo.LinkClicked += OpenLink;
            this.Controls.Add(lnkRepo);

            Button btnClose = new Button { Text = "关闭", Location = new Point(438, 520), Size = new Size(92, 28), FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.OK };
            this.Controls.Add(btnClose);
            this.CancelButton = btnClose;
        }

        private static void OpenLink(object sender, LinkLabelLinkClickedEventArgs e)
        {
            string url = e.Link.LinkData as string;
            if (!string.IsNullOrEmpty(url))
            {
                try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
                catch { MessageBox.Show("无法打开浏览器，请手动访问：" + url); }
            }
        }

        private static string HelpText()
        {
            return
                "【给新用户的说明】\r\n\r\n" +
                "1. 把整个「IP切换」文件夹复制到任意位置（无需安装，Windows 7/10/11 自带 .NET Framework 4.0+ 即可）。\r\n" +
                "2. 双击 IP切换.exe（或右键 一键切换IP.bat → 发送到 → 桌面快捷方式），UAC 弹窗点「是」。\r\n" +
                "3. 窗口里点 ① 上网模式 或 ② 局域网模式：\r\n" +
                "   ① 上网模式：自动获取 IP/DNS + 连当前绑定的上网 WiFi（回公司网络用）\r\n" +
                "   ② 局域网模式：按该 WiFi 自己的静态 IP/掩码 + 连当前绑定的局域网 WiFi（直连 PLC 等设备用）\r\n" +
                "4. 修改预设：在「WiFi 绑定」下拉里选库中的 WiFi 点「应用绑定」；在「目标网卡」下拉里选要改 IP 的网卡点「应用网卡」。\r\n" +
                "5. 点「编辑 WiFi 库」打开 wifi-library.ini，保存后窗口自动刷新；也可按 F1 打开本帮助，按 TAB 刷新，ESC 或关窗退出。\r\n\r\n" +
                "【配置文件（与 exe 同目录）】\r\n" +
                "  wifi-library.ini —— WiFi 库，纯数据：\r\n" +
                "    [INTERNET]  名字 | 密码                   可上网，统一自动获取 IP/DNS\r\n" +
                "    [LAN]       名字 | 密码 | IP | 子网掩码     每条各自独立的静态 IP/掩码\r\n" +
                "    字段用 | 分隔，密码里不要出现 |；密码可留空（系统已保存该 WiFi 配置时直接连）。\r\n" +
                "  ip-config.ini —— 绑定与开关（由界面自动维护，一般不用手改）：\r\n" +
                "    Adapter / Wifi1 / Wifi2 / ConflictCheck\r\n\r\n" +
                "【安全机制】\r\n" +
                "  - 点 ② 时先连目标 WiFi，再用 ARP 预检该 IP 是否已被别的设备占用；有冲突立即回滚并提示换 IP，绝不会把冲突 IP 挂到旧网络。\r\n" +
                "  - 设完静态 IP 后再复检一次 + 局域网 ARP 邻居自检；任一步失败自动回滚到切换前的 IP/DNS 和 WiFi。\r\n" +
                "  - 库中密码与系统已保存配置不同时自动同步（企业版 802.1X WiFi 不覆盖）。\r\n" +
                "  - 冲突检测默认开启，可取消勾选临时关闭。\r\n" +
                "  - 无常驻进程，关掉窗口即完全退出。\r\n\r\n" +
                "【注意】\r\n" +
                "  - 局域网静态模式显示「无 Internet」属正常（无网关/DNS），不影响直连同网段的 PLC 设备；回公司网络务必点 ①。\r\n" +
                "  - ARP 冲突检测依赖设备会响应 ARP；若 AP 开启客户端隔离可能无法发现冲突，设置前仍请核对库中的 IP。\r\n" +
                "  - Windows 有时会因信号强弱自动重连其他 WiFi，被切走时重选一次即可。\r\n" +
                "  - 配置文件含明文 WiFi 密码，请勿随意外发。\r\n";
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            var id = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(id);
            if (!principal.IsInRole(WindowsBuiltInRole.Administrator))
            {
                try
                {
                    Process.Start(new ProcessStartInfo(Application.ExecutablePath)
                    {
                        Verb = "runas",
                        UseShellExecute = true
                    });
                }
                catch { MessageBox.Show("需要管理员权限才能修改 IP 和 WiFi。", "提权失败", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
