// IP + WiFi 一键切换 — 核心网络逻辑（.NET Framework 4.0+，无第三方依赖）
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using Microsoft.Win32;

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
        public string Theme = "system";
        public bool Floating = false;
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
        public bool DnsStatic;
        public bool DnsModeKnown;
        public bool WifiProbeOk;
        public string WifiProbeError = "";
        public List<string[]> Addresses = new List<string[]>(); // {ip, mask, gateway}
        public List<string> Dns = new List<string>();
        public string Ssid;
    }

    internal class WifiProbeResult
    {
        public bool Ok;
        public string Ssid = "";
        public string Error = "";
    }

    internal class CaptureResult
    {
        public bool IsLan;
        public WifiEntry Entry;
        public string PasswordNote = "";
        public string DnsNote = "";
    }

    internal static class ConfigStore
    {
        private static readonly UTF8Encoding Utf8Bom = new UTF8Encoding(true);

        public static string NormalizeTheme(string value)
        {
            string v = (value ?? "").Trim().ToLowerInvariant();
            if (v == "light" || v == "dark" || v == "system") return v;
            return "system";
        }

        private static string ReadTextSmart(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            int offset = 0;
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) offset = 3;
            try
            {
                return new UTF8Encoding(false, true).GetString(bytes, offset, bytes.Length - offset);
            }
            catch (DecoderFallbackException)
            {
                // 旧版记事本可能按系统 ANSI（GBK 等）保存
                try { return Encoding.Default.GetString(bytes, offset, bytes.Length - offset); }
                catch { return File.ReadAllText(path); }
            }
        }

        private static string[] SplitLines(string text)
        {
            return (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        }

        private static string StripInlineComment(string t)
        {
            for (int i = 1; i < t.Length; i++)
                if ((t[i] == ';' || t[i] == '#') && char.IsWhiteSpace(t[i - 1]))
                    return t.Substring(0, i).TrimEnd();
            return t;
        }

        public static Settings ReadConfigOnly(string configPath)
        {
            var s = new Settings();
            if (!File.Exists(configPath)) return s;
            foreach (string raw in SplitLines(ReadTextSmart(configPath)))
            {
                string t = raw.Trim();
                if (t.Length == 0 || t[0] == ';' || t[0] == '#') continue;
                t = StripInlineComment(t);
                int p = t.IndexOf('=');
                if (p <= 0) continue;
                string k = t.Substring(0, p).Trim();
                string v = t.Substring(p + 1).Trim();
                if (k == "Adapter") s.Adapter = v;
                else if (k == "Wifi1") s.Wifi1 = v;
                else if (k == "Wifi2") s.Wifi2 = v;
                else if (k == "ConflictCheck") s.ConflictCheck = v != "0" && !string.Equals(v, "false", StringComparison.OrdinalIgnoreCase);
                else if (k == "Theme") s.Theme = NormalizeTheme(v);
                else if (k == "Floating") s.Floating = v == "1" || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase);
            }
            return s;
        }

        public static void ReadLibrary(Settings s, string wifiLibPath)
        {
            if (!File.Exists(wifiLibPath)) throw new Exception("找不到 WiFi 库：" + wifiLibPath);
            s.Internet.Clear();
            s.Lan.Clear();
            string section = "";
            string[] lines = SplitLines(ReadTextSmart(wifiLibPath));
            for (int lineNo = 0; lineNo < lines.Length; lineNo++)
            {
                string t = lines[lineNo].Trim();
                if (t.Length == 0 || t[0] == ';' || t[0] == '#') continue;
                if (t.StartsWith("[") && t.EndsWith("]"))
                {
                    section = t.Substring(1, t.Length - 2).Trim().ToUpperInvariant();
                    continue;
                }
                if (section == "INTERNET")
                {
                    string[] p = t.Split(new char[] { '|' }, 2);
                    if (p.Length < 2) throw new Exception("WiFi 库第 " + (lineNo + 1) + " 行：上网 WiFi 格式应为「名字 | 密码」");
                    string name = p[0].Trim();
                    if (name.Length == 0) throw new Exception("WiFi 库第 " + (lineNo + 1) + " 行：上网 WiFi 名字为空");
                    if (s.Internet.ContainsKey(name)) throw new Exception("WiFi 库第 " + (lineNo + 1) + " 行：上网 WiFi 重复「" + name + "」");
                    s.Internet[name] = new WifiEntry { Ssid = name, Password = p[1].Trim(), Category = "上网" };
                }
                else if (section == "LAN")
                {
                    string[] p = t.Split(new char[] { '|' }, 4);
                    if (p.Length < 4) throw new Exception("WiFi 库第 " + (lineNo + 1) + " 行：局域网 WiFi 格式应为「名字 | 密码 | IP | 子网掩码」");
                    string name = p[0].Trim();
                    if (name.Length == 0) throw new Exception("WiFi 库第 " + (lineNo + 1) + " 行：局域网 WiFi 名字为空");
                    if (s.Lan.ContainsKey(name)) throw new Exception("WiFi 库第 " + (lineNo + 1) + " 行：局域网 WiFi 重复「" + name + "」");
                    s.Lan[name] = new WifiEntry { Ssid = name, Password = p[1].Trim(), Ip = p[2].Trim(), Mask = p[3].Trim(), Category = "局域网" };
                }
            }
        }

        public static Settings Read(string configPath, string wifiLibPath)
        {
            Settings s = ReadConfigOnly(configPath);
            ReadLibrary(s, wifiLibPath);
            return s;
        }

        public static string ReadThemePreference(string configPath)
        {
            try { return ReadConfigOnly(configPath).Theme; }
            catch { return "system"; }
        }

        public static DateTime LibraryMtime(string wifiLibPath)
        {
            try { return File.Exists(wifiLibPath) ? File.GetLastWriteTimeUtc(wifiLibPath) : DateTime.MinValue; }
            catch { return DateTime.MinValue; }
        }

        // 首次运行时从脱敏模板生成正式 ini；正式 ini 被 .gitignore 忽略，避免误提交真实密码
        public static void EnsureConfigs(string configPath, string wifiLibPath)
        {
            try
            {
                string configDir = Path.GetDirectoryName(configPath);
                string libDir = Path.GetDirectoryName(wifiLibPath);
                if (!File.Exists(configPath))
                {
                    string example = Path.Combine(configDir, "ip-config.example.ini");
                    if (File.Exists(example)) File.Copy(example, configPath);
                }
                if (!File.Exists(wifiLibPath))
                {
                    string example = Path.Combine(libDir, "wifi-library.example.ini");
                    if (File.Exists(example)) File.Copy(example, wifiLibPath);
                }
            }
            catch { }
        }

        public static void ValidateEntry(WifiEntry e)
        {
            if (e == null) throw new Exception("WiFi 条目为空");
            if (e.Ssid == null || e.Ssid.Trim().Length == 0) throw new Exception("WiFi 名字不能为空");
            if (e.Ssid.IndexOf('|') >= 0) throw new Exception("WiFi 名字不能包含「|」：" + e.Ssid);
            if (e.Password != null && e.Password.IndexOf('|') >= 0) throw new Exception("WiFi「" + e.Ssid + "」的密码不能包含「|」");
            if (e.Category == "局域网") NetOps.ValidateStaticAddress(e.Ip, e.Mask);
        }

        // 按界面给出的顺序原子写回 wifi-library.ini，保持与 v1 CLI 相同的纯数据格式
        public static void SaveLibrary(string wifiLibPath, IList<WifiEntry> internet, IList<WifiEntry> lan)
        {
            var sb = new StringBuilder();
            sb.Append("[INTERNET]\r\n");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (WifiEntry e in internet ?? new List<WifiEntry>())
            {
                WifiEntry copy = CloneEntry(e, "上网");
                ValidateEntry(copy);
                if (!seen.Add(copy.Ssid)) throw new Exception("上网 WiFi 重复「" + copy.Ssid + "」");
                sb.Append(copy.Ssid).Append(" | ").Append(copy.Password ?? "").Append("\r\n");
            }
            sb.Append("\r\n[LAN]\r\n");
            seen.Clear();
            foreach (WifiEntry e in lan ?? new List<WifiEntry>())
            {
                WifiEntry copy = CloneEntry(e, "局域网");
                ValidateEntry(copy);
                if (!seen.Add(copy.Ssid)) throw new Exception("局域网 WiFi 重复「" + copy.Ssid + "」");
                sb.Append(copy.Ssid).Append(" | ").Append(copy.Password ?? "")
                  .Append(" | ").Append(copy.Ip).Append(" | ").Append(copy.Mask).Append("\r\n");
            }
            WriteAtomic(wifiLibPath, sb.ToString());
        }

        public static WifiEntry CloneEntry(WifiEntry e, string category)
        {
            return new WifiEntry
            {
                Ssid = (e.Ssid ?? "").Trim(),
                Password = (e.Password ?? "").Trim(),
                Ip = (e.Ip ?? "").Trim(),
                Mask = (e.Mask ?? "").Trim(),
                Category = category
            };
        }

        public static void WriteAtomic(string path, string text)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp-" + Guid.NewGuid().ToString("N");
            File.WriteAllText(tmp, text, Utf8Bom);
            try
            {
                if (File.Exists(path))
                {
                    try { File.Replace(tmp, path, null); }
                    catch
                    {
                        File.Copy(tmp, path, true);
                        try { File.Delete(tmp); } catch { }
                    }
                }
                else File.Move(tmp, path);
            }
            catch
            {
                try { File.Delete(tmp); } catch { }
                throw;
            }
        }

        // 只改外观键，避免在配置无效/加载失败时用旧设置覆盖别的配置项
        public static void SaveTheme(string configPath, string theme)
        {
            Settings s = ReadConfigOnly(configPath);
            s.Theme = NormalizeTheme(theme);
            Save(configPath, s);
        }

        // 只改悬浮窗开关键，不影响其他配置
        public static void SaveFloating(string configPath, bool enabled)
        {
            Settings s = ReadConfigOnly(configPath);
            s.Floating = enabled;
            Save(configPath, s);
        }

        // 保存时保留未知键与注释，只更新本程序认识的键；UTF-8 带 BOM，兼容旧版记事本。
        public static void Save(string configPath, Settings s)
        {
            var lines = new List<string>();
            if (File.Exists(configPath))
            {
                try { lines.AddRange(SplitLines(ReadTextSmart(configPath))); }
                catch { }
            }
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            values["Adapter"] = s.Adapter ?? "";
            values["Wifi1"] = s.Wifi1 ?? "";
            values["Wifi2"] = s.Wifi2 ?? "";
            values["ConflictCheck"] = s.ConflictCheck ? "1" : "0";
            values["Theme"] = NormalizeTheme(s.Theme);
            values["Floating"] = s.Floating ? "1" : "0";
            var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < lines.Count; i++)
            {
                string t = lines[i].Trim();
                if (t.Length == 0 || t[0] == ';' || t[0] == '#') continue;
                int p = t.IndexOf('=');
                if (p <= 0) continue;
                string key = t.Substring(0, p).Trim();
                if (!values.ContainsKey(key)) continue;
                if (written.Contains(key)) { lines[i] = null; continue; }
                lines[i] = key + "=" + values[key];
                written.Add(key);
            }
            lines.RemoveAll(delegate(string x) { return x == null; });
            foreach (string key in new string[] { "Adapter", "Wifi1", "Wifi2", "ConflictCheck", "Theme", "Floating" })
                if (!written.Contains(key)) lines.Add(key + "=" + values[key]);
            string text = string.Join("\r\n", lines.ToArray()) + "\r\n";
            WriteAtomic(configPath, text);
        }
    }

    internal static class NetOps
    {
        [DllImport("iphlpapi.dll", ExactSpelling = true)]
        private static extern int SendARP(int DestIP, int SrcIP, byte[] pMacAddr, ref int PhyAddrLen);

        [DllImport("kernel32.dll")]
        private static extern uint GetOEMCP();

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("wlanapi.dll")]
        private static extern uint WlanOpenHandle(uint dwClientVersion, IntPtr pReserved, out uint pdwNegotiatedVersion, out IntPtr phClientHandle);

        [DllImport("wlanapi.dll")]
        private static extern uint WlanCloseHandle(IntPtr hClientHandle, IntPtr pReserved);

        [DllImport("wlanapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint WlanGetProfile(IntPtr hClientHandle, ref Guid pInterfaceGuid, string strProfileName, IntPtr pReserved,
            out IntPtr pstrProfileXml, ref uint pdwFlags, out uint pdwGrantedAccess);

        [DllImport("wlanapi.dll")]
        private static extern void WlanFreeMemory(IntPtr pMemory);

        public static void EnableDpiAwareness()
        {
            try { SetProcessDPIAware(); } catch { }
        }

        public static List<NetworkInterface> GetAdapters()
        {
            return NetworkInterface.GetAllNetworkInterfaces().OrderBy(n => n.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static NetworkInterface GetAdapter(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                if (string.Equals(ni.Name, name, StringComparison.OrdinalIgnoreCase)) return ni;
            return null;
        }

        public static bool IsWirelessAdapter(string adapter)
        {
            NetworkInterface ni = GetAdapter(adapter);
            return ni != null && ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
        }

        public static List<string> GetIPv4List(NetworkInterface ni)
        {
            var list = new List<string>();
            try
            {
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    if (ua.Address.AddressFamily == AddressFamily.InterNetwork && !ua.Address.ToString().StartsWith("169.254."))
                        list.Add(ua.Address.ToString());
            }
            catch { }
            return list;
        }

        public static List<string> GetDnsList(NetworkInterface ni)
        {
            var list = new List<string>();
            try
            {
                foreach (var d in ni.GetIPProperties().DnsAddresses)
                    if (d.AddressFamily == AddressFamily.InterNetwork) list.Add(d.ToString());
            }
            catch { }
            return list;
        }

        public static bool IsDhcp(NetworkInterface ni)
        {
            try { return ni.GetIPProperties().GetIPv4Properties().IsDhcpEnabled; }
            catch { return false; }
        }

        // 按 CommandLineToArgvW 规则转义一个参数
        private static string Q(string s)
        {
            s = s ?? "";
            var sb = new StringBuilder();
            sb.Append('"');
            int i = 0;
            while (i < s.Length)
            {
                int bs = 0;
                while (i < s.Length && s[i] == '\\') { bs++; i++; }
                if (i == s.Length) { sb.Append('\\', bs * 2); break; }
                if (s[i] == '"') { sb.Append('\\', bs * 2 + 1); sb.Append('"'); i++; }
                else
                {
                    if (bs > 0) sb.Append('\\', bs);
                    sb.Append(s[i]);
                    i++;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        private static byte[] ReadAllBytes(Stream stream)
        {
            using (var ms = new MemoryStream())
            {
                byte[] buf = new byte[8192];
                int n;
                while ((n = stream.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
                return ms.ToArray();
            }
        }

        private static string DecodeBytes(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return "";
            int offset = 0;
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) offset = 3;
            try
            {
                return new UTF8Encoding(false, true).GetString(bytes, offset, bytes.Length - offset);
            }
            catch (DecoderFallbackException)
            {
                try { return Encoding.GetEncoding((int)GetOEMCP()).GetString(bytes, offset, bytes.Length - offset); }
                catch
                {
                    try { return Encoding.Default.GetString(bytes, offset, bytes.Length - offset); }
                    catch { return ""; }
                }
            }
        }

        // GUI（winexe）里 netsh 的重定向输出在本机是 UTF-8；优先严格 UTF-8，失败再回退 OEM/ANSI。
        private static CmdResult Run(string file, string args)
        {
            var psi = new ProcessStartInfo(file, args)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            using (var p = Process.Start(psi))
            {
                Task<byte[]> outTask = Task.Factory.StartNew(delegate { return ReadAllBytes(p.StandardOutput.BaseStream); });
                Task<byte[]> errTask = Task.Factory.StartNew(delegate { return ReadAllBytes(p.StandardError.BaseStream); });
                bool exited = p.WaitForExit(20000);
                if (!exited) { try { p.Kill(); } catch { } }
                try { p.WaitForExit(); } catch { }
                try { Task.WaitAll(new Task[] { outTask, errTask }, 3000); } catch { }
                string output = "";
                if (outTask.Status == TaskStatus.RanToCompletion) output += DecodeBytes(outTask.Result);
                if (errTask.Status == TaskStatus.RanToCompletion) output += DecodeBytes(errTask.Result);
                if (!exited)
                {
                    output += "\r\n[命令超时]";
                    return new CmdResult { Code = -1, Output = output };
                }
                return new CmdResult { Code = p.ExitCode, Output = output };
            }
        }

        private static CmdResult Netsh(string args) { return Run("netsh.exe", args); }

        private static string ExtractSsid(string text)
        {
            Match m = Regex.Match(text, @"(?m)^\s*SSID\s*:\s*(.+?)\s*$");
            return m.Success ? m.Groups[1].Value.Trim() : "";
        }

        private static bool LooksLikeWifiError(string text)
        {
            string lower = (text ?? "").ToLowerInvariant();
            return lower.IndexOf("location") >= 0 || lower.IndexOf("error 5") >= 0 ||
                   lower.IndexOf("requires elevation") >= 0 || lower.IndexOf("access is denied") >= 0 ||
                   text.IndexOf("位置") >= 0 || text.IndexOf("管理员") >= 0 || text.IndexOf("拒绝访问") >= 0;
        }

        public static string WifiHint(string raw)
        {
            string lower = (raw ?? "").ToLowerInvariant();
            if (lower.IndexOf("location") >= 0 || (raw ?? "").IndexOf("位置") >= 0)
                return "无法读取 WiFi 信息：请在系统设置中开启「位置服务」，并允许桌面应用访问位置（Windows 11 24H2 及以上需要）。";
            if (lower.IndexOf("elevation") >= 0 || lower.IndexOf("error 5") >= 0 || lower.IndexOf("access is denied") >= 0 || (raw ?? "").IndexOf("管理员") >= 0)
                return "无法读取 WiFi 信息：需要管理员权限运行本程序。";
            string msg = "";
            foreach (string line in Regex.Split((raw ?? "").Trim(), @"\r?\n"))
            {
                if (line.Trim().Length == 0) continue;
                msg = line.Trim();
                break;
            }
            if (msg.Length > 180) msg = msg.Substring(0, 180) + "…";
            return msg.Length > 0 ? "无法读取 WiFi 信息：" + msg : "无法读取 WiFi 信息。";
        }

        // 读取当前 WiFi 状态。Ok=false 表示“读不到”（权限/位置服务/WLAN 服务问题），不能当作未连接。
        public static WifiProbeResult ProbeWifi(string adapter)
        {
            CmdResult r = Netsh("wlan show interfaces");
            var res = new WifiProbeResult();
            if (r.Code != 0)
            {
                res.Ok = false;
                res.Error = r.Output;
                return res;
            }
            string normalized = r.Output.Replace("\r\n", "\n").Replace('\r', '\n');
            if (!string.IsNullOrEmpty(adapter))
            {
                string[] blocks = Regex.Split(normalized, @"\n\s*\n");
                foreach (string block in blocks)
                {
                    if (block.IndexOf(adapter, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        res.Ssid = ExtractSsid(block);
                        res.Ok = true;
                        return res;
                    }
                }
            }
            res.Ssid = ExtractSsid(normalized);
            if (res.Ssid.Length == 0 && LooksLikeWifiError(normalized))
            {
                res.Ok = false;
                res.Error = normalized;
                return res;
            }
            res.Ok = true;
            return res;
        }

        public static string GetCurrentSsid(string adapter)
        {
            WifiProbeResult p = ProbeWifi(adapter);
            return p.Ok ? p.Ssid : "";
        }

        public static string WifiInterfaceArg(string adapter)
        {
            if (IsWirelessAdapter(adapter)) return " interface=" + Q(adapter);
            return "";
        }

        // ---------- IP 配置 ----------

        public static bool IsAlreadyDhcp(string adapter)
        {
            NetworkInterface a = GetAdapter(adapter);
            return a != null && IsDhcp(a);
        }

        public static bool IsAlreadyStatic(string adapter, string ip, string mask)
        {
            NetworkInterface a = GetAdapter(adapter);
            if (a == null || IsDhcp(a)) return false;
            try
            {
                foreach (var ua in a.GetIPProperties().UnicastAddresses)
                    if (ua.Address.AddressFamily == AddressFamily.InterNetwork &&
                        ua.Address.ToString() == ip && ua.IPv4Mask != null && ua.IPv4Mask.ToString() == mask) return true;
            }
            catch { }
            return false;
        }

        private static bool TryGetDnsMode(NetworkInterface ni, out bool isStatic)
        {
            isStatic = false;
            try
            {
                string id = ni.Id; // {GUID}
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\" + id))
                {
                    if (key == null) return false;
                    string ns = key.GetValue("NameServer") as string;
                    isStatic = !string.IsNullOrEmpty(ns) && ns.Trim().Length > 0;
                    return true;
                }
            }
            catch { return false; }
        }

        // 采集当前连接的 WiFi：SSID / 密码 / 按 DHCP 或静态 IP 分流，DNS 不写库（格式不支持）
        public static CaptureResult CaptureCurrentWifi(string adapter)
        {
            WifiProbeResult probe = ProbeWifi(adapter);
            if (!probe.Ok) throw new Exception(WifiHint(probe.Error));
            if (string.IsNullOrEmpty(probe.Ssid)) throw new Exception("当前没有连接 WiFi，无法采集。");

            NetworkInterface ni = GetAdapter(adapter);
            if (ni == null) throw new Exception("找不到网卡：" + adapter);
            bool dhcp = IsDhcp(ni);

            string password = "";
            string note = "";
            string key; bool enterprise, hasKey, plaintext, openNetwork;
            if (TryGetWlanProfileInfo(adapter, probe.Ssid, out key, out enterprise, out hasKey, out plaintext, out openNetwork))
            {
                if (enterprise) note = "企业版 802.1X，密码留空（切换时复用系统配置）";
                else if (openNetwork) note = "开放网络，无需密码";
                else if (plaintext && hasKey) password = key ?? "";
                else note = "系统加密保存的密钥无法读取，密码留空";
            }
            else note = "无法读取系统保存的密码，密码留空";

            var res = new CaptureResult();
            res.PasswordNote = note;
            res.Entry = new WifiEntry { Ssid = probe.Ssid, Password = password, Category = dhcp ? "上网" : "局域网" };
            if (!dhcp)
            {
                string ip = "", mask = "";
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    if (ua.Address.ToString().StartsWith("169.254.")) continue;
                    if (ua.IPv4Mask == null) continue;
                    ip = ua.Address.ToString();
                    mask = ua.IPv4Mask.ToString();
                    break;
                }
                if (string.IsNullOrEmpty(ip) || string.IsNullOrEmpty(mask))
                    throw new Exception("当前网卡没有可用的静态 IPv4 地址 / 掩码，无法采集。");
                res.Entry.Ip = ip;
                res.Entry.Mask = mask;
                res.IsLan = true;
            }

            bool dnsStatic = false;
            if (TryGetDnsMode(ni, out dnsStatic) && dnsStatic)
                res.DnsNote = "DNS 为手动配置，库格式不支持保存，未写入";
            return res;
        }

        private static void SetStaticDns(string adapter, List<string> dns)
        {
            CmdResult r1 = Netsh("interface ipv4 set dnsservers name=" + Q(adapter) + " source=static address=" + dns[0] + " register=primary validate=no");
            if (r1.Code != 0) throw new Exception("设置 DNS 失败：" + r1.Output.Trim());
            for (int i = 1; i < dns.Count; i++)
            {
                CmdResult r2 = Netsh("interface ipv4 add dnsservers name=" + Q(adapter) + " address=" + dns[i] + " validate=no");
                if (r2.Code != 0) throw new Exception("设置 DNS 失败：" + r2.Output.Trim());
            }
        }

        public static void SetDhcp(string adapter)
        {
            if (!IsAlreadyDhcp(adapter))
            {
                CmdResult r1 = Netsh("interface ipv4 set address name=" + Q(adapter) + " source=dhcp");
                if (r1.Code != 0 && !IsAlreadyDhcp(adapter))
                    throw new Exception("设置 DHCP IP 失败：" + r1.Output.Trim());
            }
            CmdResult rd = Netsh("interface ipv4 set dnsservers name=" + Q(adapter) + " source=dhcp");
            if (rd.Code != 0)
            {
                NetworkInterface ni = GetAdapter(adapter);
                bool dnsStatic = false;
                if (ni != null && TryGetDnsMode(ni, out dnsStatic) && dnsStatic)
                    throw new Exception("设置 DNS 自动获取失败：" + rd.Output.Trim());
            }
        }

        public static void SetStatic(string adapter, string ip, string mask, string gateway)
        {
            if (!IsAlreadyStatic(adapter, ip, mask))
            {
                string gw = string.IsNullOrEmpty(gateway) ? "none" : gateway;
                CmdResult r1 = Netsh(string.Format("interface ipv4 set address name={0} source=static address={1} mask={2} gateway={3}", Q(adapter), ip, mask, gw));
                if (r1.Code != 0 && !IsAlreadyStatic(adapter, ip, mask))
                    throw new Exception("设置静态 IP 失败：" + r1.Output.Trim());
            }
            Netsh("interface ipv4 set dnsservers name=" + Q(adapter) + " source=dhcp");
        }

        public static NetState CaptureNetState(string adapter)
        {
            NetworkInterface a = GetAdapter(adapter);
            if (a == null) throw new Exception("找不到网卡：" + adapter);
            var st = new NetState { AdapterName = adapter, Dhcp = IsDhcp(a), Dns = GetDnsList(a) };
            WifiProbeResult wp = ProbeWifi(adapter);
            st.WifiProbeOk = wp.Ok;
            st.WifiProbeError = wp.Error;
            st.Ssid = wp.Ok ? wp.Ssid : "";
            bool dnsStatic = false;
            bool dnsModeKnown = TryGetDnsMode(a, out dnsStatic);
            st.DnsModeKnown = dnsModeKnown;
            st.DnsStatic = dnsModeKnown && dnsStatic;
            try
            {
                foreach (var ua in a.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.Address.ToString().StartsWith("169.254.")) continue;
                    string mask = ua.IPv4Mask != null ? ua.IPv4Mask.ToString() : "";
                    if (mask.Length == 0) continue;
                    st.Addresses.Add(new string[] { ua.Address.ToString(), mask, "" });
                }
                foreach (var g in a.GetIPProperties().GatewayAddresses)
                    if (g.Address.AddressFamily == AddressFamily.InterNetwork && st.Addresses.Count > 0)
                        st.Addresses[0][2] = g.Address.ToString();
            }
            catch { }
            return st;
        }

        public static void Restore(NetState st)
        {
            Exception first = null;
            try
            {
                bool restoreStaticDns = st.DnsModeKnown ? st.DnsStatic : !st.Dhcp;
                if (st.Dhcp)
                {
                    SetDhcp(st.AdapterName);
                    if (restoreStaticDns && st.Dns.Count > 0) SetStaticDns(st.AdapterName, st.Dns);
                }
                else if (st.Addresses.Count > 0)
                {
                    SetStatic(st.AdapterName, st.Addresses[0][0], st.Addresses[0][1], st.Addresses[0][2]);
                    for (int i = 1; i < st.Addresses.Count; i++)
                    {
                        CmdResult r = Netsh("interface ipv4 add address name=" + Q(st.AdapterName) + " address=" + st.Addresses[i][0] + " mask=" + st.Addresses[i][1]);
                        if (r.Code != 0) throw new Exception("恢复附加 IP 失败：" + r.Output.Trim());
                    }
                    if (restoreStaticDns && st.Dns.Count > 0) SetStaticDns(st.AdapterName, st.Dns);
                    else Netsh("interface ipv4 set dnsservers name=" + Q(st.AdapterName) + " source=dhcp");
                }
                else
                {
                    SetDhcp(st.AdapterName);
                }
            }
            catch (Exception ex) { first = ex; }
            try
            {
                if (!string.IsNullOrEmpty(st.Ssid))
                {
                    WifiProbeResult p = ProbeWifi(st.AdapterName);
                    if (!p.Ok) throw new Exception(WifiHint(p.Error));
                    if (p.Ssid != st.Ssid)
                    {
                        CmdResult r = Netsh("wlan connect name=" + Q(st.Ssid) + WifiInterfaceArg(st.AdapterName));
                        if (r.Code != 0) throw new Exception("恢复原 WiFi「" + st.Ssid + "」失败：" + r.Output.Trim());
                        bool ok = false;
                        DateTime start = DateTime.Now;
                        while ((DateTime.Now - start).TotalSeconds < 12)
                        {
                            Thread.Sleep(1000);
                            p = ProbeWifi(st.AdapterName);
                            if (p.Ok && p.Ssid == st.Ssid) { ok = true; break; }
                        }
                        if (!ok) throw new Exception("恢复原 WiFi「" + st.Ssid + "」超时");
                    }
                }
            }
            catch (Exception ex) { if (first == null) first = ex; }
            if (first != null) throw first;
        }

        // ---------- 校验 ----------

        public static bool TryParseIPv4Strict(string text, out IPAddress addr)
        {
            addr = null;
            if (string.IsNullOrEmpty(text)) return false;
            string[] parts = text.Trim().Split('.');
            if (parts.Length != 4) return false;
            var bytes = new byte[4];
            for (int i = 0; i < 4; i++)
            {
                if (parts[i].Length == 0) return false;
                if (parts[i].Length > 1 && parts[i][0] == '0') return false; // 拒绝 01、001 等歧义写法
                foreach (char ch in parts[i]) if (ch < '0' || ch > '9') return false;
                int n;
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out n) || n < 0 || n > 255) return false;
                bytes[i] = (byte)n;
            }
            addr = new IPAddress(bytes);
            return true;
        }

        public static int MaskToPrefix(string mask)
        {
            IPAddress a;
            if (!TryParseIPv4Strict(mask, out a)) return -1;
            byte[] b = a.GetAddressBytes();
            uint val = ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
            int prefix = 0;
            for (int i = 31; i >= 0; i--) { if ((val & (1u << i)) != 0) prefix++; else break; }
            uint expected = prefix == 0 ? 0u : (0xFFFFFFFFu << (32 - prefix));
            return val == expected ? prefix : -1;
        }

        private static uint ToUInt(IPAddress a)
        {
            byte[] b = a.GetAddressBytes();
            return ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
        }

        public static void ValidateStaticAddress(string ip, string mask)
        {
            IPAddress addr;
            if (!TryParseIPv4Strict(ip, out addr)) throw new Exception("预设 IP 不是合法的 IPv4 地址：" + ip);
            int prefix = MaskToPrefix(mask);
            if (prefix < 0) throw new Exception("子网掩码必须是连续的一段 1，例如 255.255.255.0：" + mask);
            if (prefix == 0) throw new Exception("子网掩码不能是 0.0.0.0（/0）");
            uint ipv = ToUInt(addr);
            byte[] b = addr.GetAddressBytes();
            if (ipv == 0u || ipv == 0xFFFFFFFFu) throw new Exception("预设 IP 不可用：" + ip);
            if (b[0] == 0 || b[0] == 127 || b[0] >= 224) throw new Exception("预设 IP 不能是保留/回环/组播地址：" + ip);
            if (b[0] == 169 && b[1] == 254) throw new Exception("预设 IP 不能是自动专用地址 (169.254.x.x)：" + ip);
            if (prefix <= 30)
            {
                uint maskv = 0xFFFFFFFFu << (32 - prefix);
                uint network = ipv & maskv;
                uint broadcast = network | ~maskv;
                if (ipv == network) throw new Exception("预设 IP 是该网段的网络地址，不能给设备使用：" + ip + "/" + prefix);
                if (ipv == broadcast) throw new Exception("预设 IP 是该网段的广播地址，不能给设备使用：" + ip + "/" + prefix);
            }
        }

        public static bool IsOnSubnet(string adapter, string ip, string mask)
        {
            IPAddress target, maskAddr;
            if (!TryParseIPv4Strict(ip, out target) || !TryParseIPv4Strict(mask, out maskAddr)) return false;
            NetworkInterface a = GetAdapter(adapter);
            if (a == null) return false;
            byte[] tb = target.GetAddressBytes(), mb = maskAddr.GetAddressBytes();
            try
            {
                foreach (var ua in a.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    if (ua.Address.ToString().StartsWith("169.254.")) continue;
                    byte[] ub = ua.Address.GetAddressBytes();
                    bool same = true;
                    for (int i = 0; i < 4; i++) if ((ub[i] & mb[i]) != (tb[i] & mb[i])) { same = false; break; }
                    if (same) return true;
                }
            }
            catch { }
            return false;
        }

        // ---------- WiFi 连接 ----------

        private static bool TryGetWlanProfileInfo(string adapter, string ssid, out string keyMaterial, out bool enterprise, out bool hasKey, out bool plaintext, out bool openNetwork)
        {
            keyMaterial = null; enterprise = false; hasKey = false; plaintext = true; openNetwork = false;
            try
            {
                NetworkInterface wni = GetAdapter(adapter);
                if (wni == null || wni.NetworkInterfaceType != NetworkInterfaceType.Wireless80211)
                    wni = GetAdapters().FirstOrDefault(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 && n.OperationalStatus == OperationalStatus.Up)
                        ?? GetAdapters().FirstOrDefault(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211);
                if (wni == null) return false;
                Guid g;
                if (!Guid.TryParse(wni.Id, out g)) return false;
                IntPtr client = IntPtr.Zero; uint negotiated;
                if (WlanOpenHandle(2, IntPtr.Zero, out negotiated, out client) != 0 || client == IntPtr.Zero) return false;
                IntPtr xmlPtr = IntPtr.Zero;
                try
                {
                    uint flags = 4 /* WLAN_PROFILE_GET_PLAINTEXT_KEY */, granted;
                    if (WlanGetProfile(client, ref g, ssid, IntPtr.Zero, out xmlPtr, ref flags, out granted) != 0 || xmlPtr == IntPtr.Zero) return false;
                    string xml = Marshal.PtrToStringUni(xmlPtr);
                    if (string.IsNullOrEmpty(xml)) return false;
                    var doc = new XmlDocument();
                    try { doc.XmlResolver = null; } catch { }
                    doc.LoadXml(xml);
                    bool anyAuth = false;
                    bool allOpen = true;
                    foreach (XmlNode n in doc.GetElementsByTagName("authentication"))
                    {
                        anyAuth = true;
                        string lower = (n.InnerText ?? "").Trim().ToLowerInvariant();
                        if (lower.IndexOf("enterprise") >= 0 || lower.IndexOf("802.1x") >= 0 || lower.IndexOf("eap") >= 0) enterprise = true;
                        if (lower != "open") allOpen = false;
                    }
                    foreach (XmlNode n in doc.GetElementsByTagName("useOneX"))
                        if (string.Equals((n.InnerText ?? "").Trim(), "true", StringComparison.OrdinalIgnoreCase)) enterprise = true;
                    XmlNodeList km = doc.GetElementsByTagName("keyMaterial");
                    if (km.Count > 0)
                    {
                        hasKey = true;
                        keyMaterial = km[0].InnerText ?? "";
                    }
                    foreach (XmlNode n in doc.GetElementsByTagName("protected"))
                        if (string.Equals((n.InnerText ?? "").Trim(), "true", StringComparison.OrdinalIgnoreCase)) plaintext = false;
                    if (!anyAuth) return false;
                    openNetwork = !hasKey && allOpen;
                    return true;
                }
                catch (XmlException) { return false; }
                finally
                {
                    if (xmlPtr != IntPtr.Zero) WlanFreeMemory(xmlPtr);
                    WlanCloseHandle(client, IntPtr.Zero);
                }
            }
            catch (DllNotFoundException) { return false; }
            catch (EntryPointNotFoundException) { return false; }
            catch (Exception) { return false; }
        }

        private static CmdResult SetProfileKey(string ssid, string key)
        {
            return Netsh("wlan set profileparameter name=" + Q(ssid) + " keyMaterial=" + Q(key));
        }

        private static void TryDeleteProfile(string ssid)
        {
            try { Netsh("wlan delete profile name=" + Q(ssid)); } catch { }
        }

        private static bool TryConnectAndWait(string ssid, string adapter, string ifaceArg, int timeoutMs, Action<string> log)
        {
            CmdResult c = Netsh("wlan connect name=" + Q(ssid) + ifaceArg);
            if (c.Code != 0) throw new Exception("连接 WiFi「" + ssid + "」失败：" + c.Output.Trim());
            log("正在连接 WiFi「" + ssid + "」...");
            DateTime start = DateTime.Now;
            int lastSec = -1;
            while ((DateTime.Now - start).TotalMilliseconds < timeoutMs)
            {
                Thread.Sleep(2000);
                WifiProbeResult p = ProbeWifi(adapter);
                if (!p.Ok) throw new Exception(WifiHint(p.Error));
                if (p.Ssid == ssid) { log("已连接 WiFi：" + ssid); return true; }
                int sec = (int)(DateTime.Now - start).TotalSeconds;
                int total = Math.Max(1, timeoutMs / 1000);
                if (sec != lastSec)
                {
                    log(string.Format("正在连接「{0}」({1}/{2} 秒)...", ssid, Math.Min(sec, total), total));
                    lastSec = sec;
                }
            }
            return false;
        }

        public static void ConnectWifi(WifiEntry e, string adapter, Action<string> log)
        {
            if (string.IsNullOrEmpty(e.Ssid)) throw new Exception("WiFi 名字为空");
            string ifaceArg = WifiInterfaceArg(adapter);
            WifiProbeResult probe = ProbeWifi(adapter);
            if (!probe.Ok) throw new Exception(WifiHint(probe.Error));
            if (probe.Ssid == e.Ssid) { log("已连 WiFi：" + e.Ssid); return; }

            bool profileExists = Netsh("wlan show profile name=" + Q(e.Ssid)).Code == 0;
            string oldKey = null; bool enterprise = false, hasKey = false, plaintext = false, openNetwork = false;
            bool infoKnown = false;
            if (profileExists)
                infoKnown = TryGetWlanProfileInfo(adapter, e.Ssid, out oldKey, out enterprise, out hasKey, out plaintext, out openNetwork);
            bool canSync = infoKnown && !enterprise && !openNetwork && hasKey && plaintext &&
                           !string.IsNullOrEmpty(e.Password) && oldKey != e.Password;

            bool createdProfile = false;
            if (!profileExists)
            {
                if (string.IsNullOrEmpty(e.Password)) throw new Exception("未找到已保存的 WiFi 配置「" + e.Ssid + "」，且库里没有密码");
                string s = System.Security.SecurityElement.Escape(e.Ssid), p = System.Security.SecurityElement.Escape(e.Password);
                bool hex64 = e.Password.Length == 64 && Regex.IsMatch(e.Password, @"^[0-9A-Fa-f]{64}$");
                string keyType = hex64 ? "networkKey" : "passPhrase";
                string xml = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" +
                    "<WLANProfile xmlns=\"http://www.microsoft.com/networking/WLAN/profile/v1\">" +
                    "<name>" + s + "</name><SSIDConfig><SSID><name>" + s + "</name></SSID></SSIDConfig>" +
                    "<connectionType>ESS</connectionType><connectionMode>auto</connectionMode><MSM><security>" +
                    "<authEncryption><authentication>WPA2PSK</authentication><encryption>AES</encryption><useOneX>false</useOneX></authEncryption>" +
                    "<sharedKey><keyType>" + keyType + "</keyType><protected>false</protected><keyMaterial>" + p + "</keyMaterial></sharedKey>" +
                    "</security></MSM></WLANProfile>";
                string tmp = Path.Combine(Path.GetTempPath(), "ipswitch_wifi_" + Guid.NewGuid().ToString("N") + ".xml");
                try
                {
                    File.WriteAllText(tmp, xml, new UTF8Encoding(true));
                    CmdResult r = Netsh("wlan add profile filename=" + Q(tmp) + " user=all");
                    if (r.Code != 0) throw new Exception("导入 WiFi 配置「" + e.Ssid + "」失败：" + r.Output.Trim());
                }
                finally { try { File.Delete(tmp); } catch { } }
                createdProfile = true;
                log("已导入 WiFi 配置：" + e.Ssid);
            }

            // 先用系统现有配置（不碰它保存的密码）。只有连接失败且库密码不同时，才备份旧 key 后尝试同步。
            int firstTimeout = canSync ? 15000 : 25000;
            bool connected = TryConnectAndWait(e.Ssid, adapter, ifaceArg, firstTimeout, log);
            if (connected) return;

            if (!canSync)
            {
                if (createdProfile) TryDeleteProfile(e.Ssid);
                throw new Exception("等待连接 WiFi「" + e.Ssid + "」超时（当前：" + GetCurrentSsid(adapter) + "）。如系统配置的密码已变化，请在 WiFi 库中填入正确密码后重试。");
            }

            log("系统保存的配置连接超时，尝试用 WiFi 库中的密码重试...");
            CmdResult set = SetProfileKey(e.Ssid, e.Password);
            if (set.Code != 0)
            {
                if (createdProfile) TryDeleteProfile(e.Ssid);
                throw new Exception("更新 WiFi 密码失败：" + set.Output.Trim());
            }
            bool secondOk = false;
            try
            {
                secondOk = TryConnectAndWait(e.Ssid, adapter, ifaceArg, 25000, log);
            }
            finally
            {
                if (!secondOk)
                {
                    CmdResult rk = SetProfileKey(e.Ssid, oldKey);
                    if (rk.Code == 0) log("已恢复系统原来的 WiFi 密码配置。");
                    else log("警告：恢复系统原来的 WiFi 密码配置失败：" + rk.Output.Trim());
                }
            }
            if (!secondOk)
                throw new Exception("使用 WiFi 库密码重试仍超时（当前：" + GetCurrentSsid(adapter) + "），已恢复原密码配置。");
        }

        // ---------- IP 冲突检测 & 局域网自检 ----------

        // 返回占用 IP 的非本机 MAC；返回 null 表示“未发现响应/无法确认”，不等于保证空闲。
        public static string TestIpConflict(string ip, string mask, string adapter)
        {
            NetworkInterface a = GetAdapter(adapter);
            if (a == null) return null;
            IPAddress targetAddr, maskAddr;
            if (!TryParseIPv4Strict(ip, out targetAddr) || !TryParseIPv4Strict(mask, out maskAddr)) return null;
            string myMac = BitConverter.ToString(a.GetPhysicalAddress().GetAddressBytes()).Replace("-", "").ToUpperInvariant();
            int src = 0;
            try
            {
                byte[] tb = targetAddr.GetAddressBytes(), mb = maskAddr.GetAddressBytes();
                foreach (var ua in a.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    if (ua.Address.ToString().StartsWith("169.254.")) continue;
                    byte[] ub = ua.Address.GetAddressBytes();
                    bool same = true;
                    for (int i = 0; i < 4; i++) if ((ub[i] & mb[i]) != (tb[i] & mb[i])) { same = false; break; }
                    if (same) { src = BitConverter.ToInt32(ub, 0); break; }
                }
            }
            catch { }
            int dest = BitConverter.ToInt32(targetAddr.GetAddressBytes(), 0);
            byte[] mac = new byte[6];
            int len = 6;
            int ret = SendARP(dest, src, mac, ref len);
            if (ret == 0 && len >= 6)
            {
                string reply = BitConverter.ToString(mac, 0, 6).Replace("-", "").ToUpperInvariant();
                if (reply != myMac) return reply;
            }
            return null;
        }

        public static int CountLanNeighbors(string ip, string mask)
        {
            IPAddress ipa, maska;
            if (!TryParseIPv4Strict(ip, out ipa) || !TryParseIPv4Strict(mask, out maska)) return 0;
            byte[] ib = ipa.GetAddressBytes(), mb = maska.GetAddressBytes();
            CmdResult r = Netsh("interface ipv4 show neighbors");
            int count = 0;
            foreach (string line in Regex.Split(r.Output, @"\r?\n"))
            {
                Match m = Regex.Match(line, @"^\s*(\d+\.\d+\.\d+\.\d+)\s+([0-9a-fA-F-]{17})");
                if (!m.Success) continue;
                if (m.Groups[1].Value == ip) continue;
                IPAddress ab;
                if (!TryParseIPv4Strict(m.Groups[1].Value, out ab)) continue;
                byte[] a = ab.GetAddressBytes();
                bool same = true;
                for (int i = 0; i < 4; i++) if ((a[i] & mb[i]) != (ib[i] & mb[i])) { same = false; break; }
                if (same) count++;
            }
            return count;
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            NetOps.EnableDpiAwareness();
            var id = System.Security.Principal.WindowsIdentity.GetCurrent();
            var principal = new System.Security.Principal.WindowsPrincipal(id);
            if (!principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator))
            {
                try
                {
                    Process.Start(new ProcessStartInfo(System.Windows.Forms.Application.ExecutablePath)
                    {
                        Verb = "runas",
                        UseShellExecute = true
                    });
                }
                catch
                {
                    System.Windows.Forms.MessageBox.Show("需要管理员权限才能修改 IP 和 WiFi。", "提权失败",
                        System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Warning);
                }
                return;
            }
            System.Windows.Forms.Application.EnableVisualStyles();
            System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
            System.Windows.Forms.Application.SetUnhandledExceptionMode(System.Windows.Forms.UnhandledExceptionMode.CatchException);
            System.Windows.Forms.Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
            {
                System.Windows.Forms.MessageBox.Show("发生未预期的错误：\r\n" + e.Exception.Message, "IP + WiFi 切换",
                    System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Error);
            };
            System.Windows.Forms.Application.Run(new MainForm());
        }
    }
}
