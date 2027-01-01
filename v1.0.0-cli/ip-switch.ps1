#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$OutputEncoding = [System.Text.Encoding]::UTF8

$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$ConfigPath = Join-Path $Root 'ip-config.ini'
$WifiLibPath = Join-Path $Root 'wifi-library.ini'

function Read-TextSmart([string]$path) {
    $bytes = [System.IO.File]::ReadAllBytes($path)
    $offset = 0
    if ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF) { $offset = 3 }
    try {
        $strict = New-Object System.Text.UTF8Encoding($false, $true)
        return $strict.GetString($bytes, $offset, $bytes.Length - $offset)
    } catch {
        return [System.Text.Encoding]::Default.GetString($bytes, $offset, $bytes.Length - $offset)
    }
}

function Remove-InlineComment([string]$t) {
    $m = [regex]::Match($t, '(?<=\s)[;#]')
    if ($m.Success) { return $t.Substring(0, $m.Index).TrimEnd() }
    return $t
}

function Assert-WifiReadable {
    $out = netsh wlan show interfaces 2>&1 | Out-String
    if ($LASTEXITCODE -ne 0) {
        $hint = '请确认已以管理员身份运行，并检查 WLAN 服务。'
        if ($out -match 'location|位置') { $hint = '请在 Windows 设置中开启「位置服务」并允许桌面应用访问位置（Windows 11 24H2 及以上需要）。' }
        throw ("无法读取 WiFi 信息。" + $hint + "`r`n" + $out.Trim())
    }
}

function Test-IsAdmin {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    return ([Security.Principal.WindowsPrincipal]$id).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}
if (-not (Test-IsAdmin)) {
    Write-Host '需要管理员权限，正在请求提权...' -ForegroundColor Yellow
    Start-Process -FilePath 'powershell.exe' -Verb RunAs -ArgumentList ('-NoProfile -ExecutionPolicy Bypass -File "{0}"' -f $PSCommandPath)
    exit
}

try { Assert-WifiReadable } catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    Read-Host '按回车退出' | Out-Null
    exit 1
}

function Read-Settings {
    if (-not (Test-Path -LiteralPath $ConfigPath)) {
        $ex = Join-Path $Root 'ip-config.example.ini'
        if (Test-Path -LiteralPath $ex) { Copy-Item -LiteralPath $ex -Destination $ConfigPath }
    }
    if (-not (Test-Path -LiteralPath $WifiLibPath)) {
        $ex = Join-Path $Root 'wifi-library.example.ini'
        if (Test-Path -LiteralPath $ex) { Copy-Item -LiteralPath $ex -Destination $WifiLibPath }
    }
    $cfg = [ordered]@{ Adapter = 'WLAN'; Wifi1 = ''; Wifi2 = ''; ConflictCheck = '1' }
    if (Test-Path -LiteralPath $ConfigPath) {
        foreach ($line in ((Read-TextSmart $ConfigPath) -split "`r?`n")) {
            $t = $line.Trim()
            if (-not $t -or $t.StartsWith(';') -or $t.StartsWith('#')) { continue }
            $t = Remove-InlineComment $t
            if ($t -match '^([^=]+)=(.*)$') {
                $k = $Matches[1].Trim(); $v = $Matches[2].Trim()
                if ($cfg.Contains($k)) { $cfg[$k] = $v }
            }
        }
    }
    $lib = @{
        INTERNET = (New-Object 'System.Collections.Generic.Dictionary[string,object]' -ArgumentList ([StringComparer]::Ordinal))
        LAN = (New-Object 'System.Collections.Generic.Dictionary[string,object]' -ArgumentList ([StringComparer]::Ordinal))
    }
    if (-not (Test-Path -LiteralPath $WifiLibPath)) { throw "找不到 WiFi 库：$WifiLibPath" }
    $section = ''
    $lines = @((Read-TextSmart $WifiLibPath) -split "`r?`n")
    for ($li = 0; $li -lt $lines.Count; $li++) {
        $t = $lines[$li].Trim()
        if (-not $t -or $t.StartsWith(';') -or $t.StartsWith('#')) { continue }
        if ($t -match '^\[([^\]]+)\]$') { $section = $Matches[1].Trim().ToUpperInvariant(); continue }
        if ($section -eq 'INTERNET') {
            $p = $t -split '\|', 2
            if ($p.Count -lt 2) { throw "WiFi 库第 $($li + 1) 行：上网 WiFi 格式应为「名字 | 密码」" }
            $name = $p[0].Trim(); if (-not $name) { throw "WiFi 库第 $($li + 1) 行：上网 WiFi 名字为空" }
            if ($lib.INTERNET.ContainsKey($name)) { throw "WiFi 库第 $($li + 1) 行：上网 WiFi 重复「$name」" }
            $lib.INTERNET[$name] = @{ SSID = $name; Password = $p[1].Trim() }
        } elseif ($section -eq 'LAN') {
            $p = $t -split '\|', 4
            if ($p.Count -lt 4) { throw "WiFi 库第 $($li + 1) 行：局域网 WiFi 格式应为「名字 | 密码 | IP | 子网掩码」" }
            $name = $p[0].Trim(); if (-not $name) { throw "WiFi 库第 $($li + 1) 行：局域网 WiFi 名字为空" }
            if ($lib.LAN.ContainsKey($name)) { throw "WiFi 库第 $($li + 1) 行：局域网 WiFi 重复「$name」" }
            $lib.LAN[$name] = @{ SSID = $name; Password = $p[1].Trim(); IP = $p[2].Trim(); Mask = $p[3].Trim() }
        }
    }
    return @{ cfg = $cfg; lib = $lib }
}

function Save-Binding([string]$adapter, [string]$wifi1, [string]$wifi2, [string]$conflictCheck = '1') {
    if ($conflictCheck -ne '0') { $conflictCheck = '1' }
    $values = @{ Adapter = $adapter; Wifi1 = $wifi1; Wifi2 = $wifi2; ConflictCheck = $conflictCheck }
    $existing = New-Object System.Collections.Generic.List[string]
    if (Test-Path -LiteralPath $ConfigPath) {
        foreach ($l in ((Read-TextSmart $ConfigPath) -split "`r?`n")) { $existing.Add($l) }
        while ($existing.Count -gt 0 -and $existing[$existing.Count - 1] -eq '') { $existing.RemoveAt($existing.Count - 1) }
    }
    $written = @{}
    $outLines = New-Object System.Collections.Generic.List[string]
    foreach ($line in $existing) {
        $t = $line.Trim()
        if (-not $t -or $t.StartsWith(';') -or $t.StartsWith('#')) { $outLines.Add($line); continue }
        $m = [regex]::Match($t, '^([^=]+)=')
        if (-not $m.Success) { $outLines.Add($line); continue }
        $k = $m.Groups[1].Value.Trim()
        if (-not $values.ContainsKey($k)) { $outLines.Add($line); continue }
        if ($written.ContainsKey($k)) { continue }
        $written[$k] = $true
        $outLines.Add("$k=$($values[$k])")
    }
    foreach ($key in @('Adapter', 'Wifi1', 'Wifi2', 'ConflictCheck')) {
        if (-not $written.ContainsKey($key)) { $outLines.Add("$key=$($values[$key])") }
    }
    $text = ($outLines -join "`r`n") + "`r`n"
    $dir = Split-Path -Parent $ConfigPath
    if ($dir -and -not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Path $dir | Out-Null }
    $tmp = Join-Path $dir ("ip-config.ini.tmp-" + [guid]::NewGuid().ToString('N'))
    $bom = New-Object System.Text.UTF8Encoding($true)
    [System.IO.File]::WriteAllText($tmp, $text, $bom)
    if (Test-Path -LiteralPath $ConfigPath) {
        try { [System.IO.File]::Replace($tmp, $ConfigPath, $null) }
        catch {
            [System.IO.File]::Copy($tmp, $ConfigPath, $true)
            Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
        }
    } else {
        Move-Item -LiteralPath $tmp -Destination $ConfigPath -Force
    }
}

function Get-LibEntry($table, [string]$name) {
    if ($table.ContainsKey($name)) { return $table[$name] }
    foreach ($k in $table.Keys) { if ($k -ieq $name) { return $table[$k] } }
    return $null
}

function Test-IPv4([string]$s) {
    if ([string]::IsNullOrWhiteSpace($s)) { return $false }
    $parts = $s.Trim().Split('.')
    if ($parts.Count -ne 4) { return $false }
    foreach ($p in $parts) {
        if ($p -notmatch '^(0|[1-9][0-9]{0,2})$') { return $false }
        $n = [int]$p
        if ($n -lt 0 -or $n -gt 255) { return $false }
    }
    return $true
}

function Convert-MaskToPrefix([string]$mask) {
    if (-not (Test-IPv4 $mask)) { throw "子网掩码不是合法的 IPv4 地址：$mask" }
    $o = $mask.Split('.') | ForEach-Object { [int]$_ }
    $val = [long]$o[0] * 16777216 + [long]$o[1] * 65536 + [long]$o[2] * 256 + [long]$o[3]
    $prefix = 0
    for ($i = 31; $i -ge 0; $i--) { if (($val -band (1L -shl $i)) -ne 0) { $prefix++ } else { break } }
    $expected = 0L
    for ($i = 31; $i -ge (32 - $prefix); $i--) { $expected = $expected -bor (1L -shl $i) }
    if ($val -ne $expected) { throw "子网掩码必须是连续的一段 1，例如 255.255.255.0：$mask" }
    return $prefix
}

function Assert-StaticAddress([string]$ip, [string]$mask) {
    if (-not (Test-IPv4 $ip)) { throw "预设 IP 不是合法的 IPv4 地址：$ip" }
    $prefix = Convert-MaskToPrefix $mask
    if ($prefix -eq 0) { throw '子网掩码不能是 0.0.0.0（/0）' }
    $b = [System.Net.IPAddress]::Parse($ip).GetAddressBytes()
    if ($b[0] -eq 0 -or $b[0] -eq 127 -or $b[0] -ge 224) { throw "预设 IP 不能是保留/回环/组播地址：$ip" }
    if ($b[0] -eq 169 -and $b[1] -eq 254) { throw "预设 IP 不能是自动专用地址 (169.254.x.x)：$ip" }
    if ($prefix -le 30) {
        $mb = [System.Net.IPAddress]::Parse($mask).GetAddressBytes()
        $ipU = [uint64]$b[0] * 16777216 + [uint64]$b[1] * 65536 + [uint64]$b[2] * 256 + [uint64]$b[3]
        $mU = [uint64]$mb[0] * 16777216 + [uint64]$mb[1] * 65536 + [uint64]$mb[2] * 256 + [uint64]$mb[3]
        $full = [uint64]4294967295
        $net = [uint64]($ipU -band $mU)
        $bcast = [uint64]($net -bor ($full -bxor $mU))
        if ($ipU -eq $net) { throw "预设 IP 是该网段的网络地址，不能给设备使用：$ip/$prefix" }
        if ($ipU -eq $bcast) { throw "预设 IP 是该网段的广播地址，不能给设备使用：$ip/$prefix" }
    }
}

function Get-CurrentWifiSsid {
    $out = (netsh wlan show interfaces) -join "`n"
    $m = [regex]::Match($out, '(?m)^\s*SSID\s*:\s*(.+?)\s*$')
    if ($m.Success) { return $m.Groups[1].Value.Trim() }
    return ''
}

function Add-ArpType {
    if ('ArpProbe' -as [type]) { return }
    $code = @'
using System.Runtime.InteropServices;
public class ArpProbe {
    [DllImport("iphlpapi.dll", ExactSpelling=true)]
    public static extern int SendARP(int DestIP, int SrcIP, byte[] pMacAddr, ref int PhyAddrLen);
}
'@
    Add-Type -TypeDefinition $code -ErrorAction Stop
}

function Test-OnSubnet([string]$adapter, [string]$ip, [string]$mask) {
    $a = Get-NetAdapter -Name $adapter -ErrorAction SilentlyContinue
    if (-not $a) { return $false }
    $tb = [System.Net.IPAddress]::Parse($ip).GetAddressBytes()
    $mb = [System.Net.IPAddress]::Parse($mask).GetAddressBytes()
    foreach ($ua in @(Get-NetIPAddress -InterfaceIndex $a.InterfaceIndex -AddressFamily IPv4 -ErrorAction SilentlyContinue)) {
        if ($ua.IPAddress -like '169.254.*') { continue }
        $ub = [System.Net.IPAddress]::Parse($ua.IPAddress).GetAddressBytes()
        $same = $true
        for ($i = 0; $i -lt 4; $i++) { if (($ub[$i] -band $mb[$i]) -ne ($tb[$i] -band $mb[$i])) { $same = $false; break } }
        if ($same) { return $true }
    }
    return $false
}

function Test-IPConflict([string]$ip, [string]$mask, [string]$adapter) {
    Add-ArpType
    $myMac = ((Get-NetAdapter -Name $adapter -ErrorAction Stop).MacAddress -replace '[^0-9A-Fa-f]', '').ToUpperInvariant()
    $dest = [BitConverter]::ToInt32([System.Net.IPAddress]::Parse($ip).GetAddressBytes(), 0)
    $src = 0
    try {
        $a = Get-NetAdapter -Name $adapter -ErrorAction Stop
        $tb = [System.Net.IPAddress]::Parse($ip).GetAddressBytes()
        $mb = [System.Net.IPAddress]::Parse($mask).GetAddressBytes()
        foreach ($ua in @(Get-NetIPAddress -InterfaceIndex $a.InterfaceIndex -AddressFamily IPv4 -ErrorAction SilentlyContinue)) {
            if ($ua.IPAddress -like '169.254.*') { continue }
            $ub = [System.Net.IPAddress]::Parse($ua.IPAddress).GetAddressBytes()
            $same = $true
            for ($i = 0; $i -lt 4; $i++) { if (($ub[$i] -band $mb[$i]) -ne ($tb[$i] -band $mb[$i])) { $same = $false; break } }
            if ($same) { $src = [BitConverter]::ToInt32($ub, 0); break }
        }
    } catch { }
    $mac = New-Object byte[] 6; $len = 6
    $ret = [ArpProbe]::SendARP($dest, $src, $mac, [ref]$len)
    if ($ret -eq 0 -and $len -ge 6) {
        $replyMac = (($mac[0..5] | ForEach-Object { $_.ToString('X2') }) -join '')
        if ($replyMac -ne $myMac) { return $replyMac }
    }
    return $null
}

function Test-LanConnectivity([string]$ip, [string]$mask, [int]$ifaceIndex) {
    $o = $mask.Split('.') | ForEach-Object { [int]$_ }
    $ipBytes = [System.Net.IPAddress]::Parse($ip).GetAddressBytes()
    $net = @(); for ($i = 0; $i -lt 4; $i++) { $net += ($ipBytes[$i] -band $o[$i]) }
    $prefix = Convert-MaskToPrefix $mask
    $arp = netsh interface ipv4 show neighbors 2>&1 | Out-String
    $count = 0
    foreach ($line in ($arp -split "`r?`n")) {
        if ($line -match '^\s*(\d+\.\d+\.\d+\.\d+)\s+([0-9a-fA-F-]{17})') {
            $a = $Matches[1]; if ($a -eq $ip) { continue }
            $ab = [System.Net.IPAddress]::Parse($a).GetAddressBytes()
            $same = $true
            for ($i = 0; $i -lt 4; $i++) { if (($ab[$i] -band $o[$i]) -ne $net[$i]) { $same = $false; break } }
            if ($same) { $count++ }
        }
    }
    Write-Host ("  局域网自检：同网段发现 {0} 个 ARP 邻居（/ {1}，不含本机）" -f $count, $prefix) -ForegroundColor DarkGray
}

function Connect-Wifi([string]$ssid, [string]$password) {
    if (-not $ssid) { throw 'WiFi 名字为空' }
    if ((Get-CurrentWifiSsid) -eq $ssid) { Write-Host ("  已连 WiFi：{0}" -f $ssid) -ForegroundColor Green; return }
    netsh wlan show profile name="$ssid" >$null 2>&1
    if ($LASTEXITCODE -ne 0) {
        if (-not $password) { throw "未找到已保存的 WiFi 配置「$ssid」，且库里没有密码" }
        $escSsid = [System.Security.SecurityElement]::Escape($ssid)
        $escPass = [System.Security.SecurityElement]::Escape($password)
        $keyType = if ($password -match '^[0-9A-Fa-f]{64}$') { 'networkKey' } else { 'passPhrase' }
        $xml = @"
<?xml version="1.0" encoding="utf-8"?>
<WLANProfile xmlns="http://www.microsoft.com/networking/WLAN/profile/v1">
  <name>$escSsid</name>
  <SSIDConfig><SSID><name>$escSsid</name></SSID></SSIDConfig>
  <connectionType>ESS</connectionType><connectionMode>auto</connectionMode>
  <MSM><security>
    <authEncryption><authentication>WPA2PSK</authentication><encryption>AES</encryption><useOneX>false</useOneX></authEncryption>
    <sharedKey><keyType>$keyType</keyType><protected>false</protected><keyMaterial>$escPass</keyMaterial></sharedKey>
  </security></MSM>
</WLANProfile>
"@
        $tmp = Join-Path $env:TEMP ("ipswitch_wifi_" + [guid]::NewGuid().ToString('N') + '.xml')
        Set-Content -LiteralPath $tmp -Value $xml -Encoding UTF8
        $importExit = 0
        try {
            netsh wlan add profile filename="$tmp" user=all >$null 2>&1
            $importExit = $LASTEXITCODE
        } finally {
            Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
        }
        if ($importExit -ne 0) { throw "导入 WiFi 配置「$ssid」失败" }
    }
    netsh wlan connect name="$ssid" >$null 2>&1
    if ($LASTEXITCODE -ne 0) { throw "连接 WiFi「$ssid」失败" }
    $start = Get-Date; $deadline = $start.AddSeconds(25)
    Write-Host ("  正在连接 WiFi「{0}」..." -f $ssid) -ForegroundColor DarkGray
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Seconds 2
        if ((Get-CurrentWifiSsid) -eq $ssid) { Write-Host ("  已连接 WiFi：{0}" -f $ssid) -ForegroundColor Green; return }
        Write-Host ("  正在连接「{0}」({1}/25 秒)..." -f $ssid, [int]((Get-Date) - $start).TotalSeconds) -ForegroundColor DarkGray
    }
    throw "等待连接 WiFi「$ssid」超时（当前：$(Get-CurrentWifiSsid)）"
}

function Show-Status([string]$adapterName) {
    $adapters = Get-NetAdapter | Sort-Object Name
    if ($adapterName) {
        $a = $adapters | Where-Object { $_.Name -eq $adapterName } | Select-Object -First 1
        if ($a) {
            $ips = @(Get-NetIPAddress -InterfaceIndex $a.InterfaceIndex -AddressFamily IPv4 -ErrorAction SilentlyContinue |
                     Where-Object { $_.IPAddress -notlike '169.254.*' } | Select-Object -ExpandProperty IPAddress)
            $dns = @(Get-DnsClientServerAddress -InterfaceIndex $a.InterfaceIndex -AddressFamily IPv4 -ErrorAction SilentlyContinue |
                     Select-Object -ExpandProperty ServerAddresses)
            $iface = Get-NetIPInterface -InterfaceIndex $a.InterfaceIndex -AddressFamily IPv4 -ErrorAction SilentlyContinue
            Write-Host ("  目标网卡  : {0} (Index {1}, {2})" -f $a.Name, $a.InterfaceIndex, $a.Status) -ForegroundColor Cyan
            Write-Host ("  当前 WiFi : {0}" -f (Get-CurrentWifiSsid))
            Write-Host ("  IPv4 模式 : {0}" -f $(if ($iface.Dhcp -eq 'Enabled') { '自动获取 (DHCP)' } else { '手动静态' }))
            Write-Host ("  IPv4 地址 : {0}" -f $(if ($ips.Count) { $ips -join ', ' } else { '(无)' }))
            Write-Host ("  DNS       : {0}" -f $(if ($dns.Count) { $dns -join ', ' } else { '自动获取' }))
        } else { Write-Host ("  未找到网卡「{0}」" -f $adapterName) -ForegroundColor Red }
    }
    Write-Host ''
    Write-Host '  所有网卡：' -ForegroundColor DarkGray
    foreach ($a in $adapters) {
        $ips = @(Get-NetIPAddress -InterfaceIndex $a.InterfaceIndex -AddressFamily IPv4 -ErrorAction SilentlyContinue |
                 Where-Object { $_.IPAddress -notlike '169.254.*' } | Select-Object -ExpandProperty IPAddress)
        $mark = $(if ($a.Name -eq $adapterName) { '*' } else { ' ' })
        $type = $(if ($a.InterfaceType -eq 71) { '无线' } else { '其他' })
        Write-Host ("   {0} {1,-16} [{2}] {3,-8} {4}" -f $mark, $a.Name, $a.Status, $type, ($ips -join ', ')) -ForegroundColor DarkGray
    }
}

function Remove-IPv4Config([int]$idx) {
    Get-NetRoute -InterfaceIndex $idx -AddressFamily IPv4 -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue | Remove-NetRoute -Confirm:$false -ErrorAction SilentlyContinue
    Get-NetIPAddress -InterfaceIndex $idx -AddressFamily IPv4 -ErrorAction SilentlyContinue | Remove-NetIPAddress -Confirm:$false -ErrorAction SilentlyContinue
}

function Capture-State([string]$adapter) {
    $a = Get-NetAdapter -Name $adapter -ErrorAction Stop
    $iface = Get-NetIPInterface -InterfaceIndex $a.InterfaceIndex -AddressFamily IPv4 -ErrorAction Stop
    $ips = @(Get-NetIPAddress -InterfaceIndex $a.InterfaceIndex -AddressFamily IPv4 -ErrorAction SilentlyContinue |
             Where-Object { $_.IPAddress -notlike '169.254.*' } | ForEach-Object { @{ IP = $_.IPAddress; Prefix = $_.PrefixLength } })
    $routes = @(Get-NetRoute -InterfaceIndex $a.InterfaceIndex -AddressFamily IPv4 -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue |
                ForEach-Object { @{ NextHop = $_.NextHop; RouteMetric = $_.RouteMetric } })
    $dns = @(Get-DnsClientServerAddress -InterfaceIndex $a.InterfaceIndex -AddressFamily IPv4 -ErrorAction SilentlyContinue | Select-Object -ExpandProperty ServerAddresses)
    $dnsModeKnown = $false; $dnsStatic = $false
    try {
        $guid = $a.InterfaceGuid
        if ($guid) {
            $reg = Get-ItemProperty -LiteralPath ("HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\$guid") -ErrorAction Stop
            $ns = [string]$reg.NameServer
            $dnsStatic = ($ns.Trim().Length -gt 0)
            $dnsModeKnown = $true
        }
    } catch { }
    return @{
        Index = $a.InterfaceIndex; Dhcp = ($iface.Dhcp -eq 'Enabled'); IPs = $ips; Routes = $routes; DNS = $dns
        DnsModeKnown = $dnsModeKnown; DnsStatic = $dnsStatic; InterfaceMetric = $iface.InterfaceMetric
        SSID = (Get-CurrentWifiSsid)
    }
}

function Restore-State($state) {
    $idx = $state.Index
    Remove-IPv4Config $idx
    if ($state.Dhcp) {
        Set-NetIPInterface -InterfaceIndex $idx -AddressFamily IPv4 -Dhcp Enabled
    } else {
        foreach ($p in $state.IPs) { New-NetIPAddress -InterfaceIndex $idx -IPAddress $p.IP -PrefixLength $p.Prefix -AddressFamily IPv4 | Out-Null }
        foreach ($r in @($state.Routes)) {
            if ($r.NextHop -and $r.NextHop -ne '0.0.0.0') {
                New-NetRoute -InterfaceIndex $idx -DestinationPrefix '0.0.0.0/0' -NextHop $r.NextHop -RouteMetric ([int]$r.RouteMetric) -ErrorAction SilentlyContinue | Out-Null
            }
        }
    }
    if ($state.InterfaceMetric) { Set-NetIPInterface -InterfaceIndex $idx -AddressFamily IPv4 -InterfaceMetric ([int]$state.InterfaceMetric) -ErrorAction SilentlyContinue }
    $restoreStaticDns = $false
    if ($state.DnsModeKnown) { $restoreStaticDns = [bool]$state.DnsStatic } else { $restoreStaticDns = -not $state.Dhcp }
    if ($restoreStaticDns -and $state.DNS.Count -gt 0) { Set-DnsClientServerAddress -InterfaceIndex $idx -ServerAddresses $state.DNS }
    else { Set-DnsClientServerAddress -InterfaceIndex $idx -ResetServerAddresses }
    if (-not $state.Dhcp -and $state.IPs.Count -gt 0) {
        $present = @(Get-NetIPAddress -InterfaceIndex $idx -AddressFamily IPv4 -ErrorAction SilentlyContinue | ForEach-Object { $_.IPAddress })
        foreach ($p in $state.IPs) {
            if ($present -notcontains $p.IP) { throw "回滚不完整：静态 IP $($p.IP) 未恢复。" }
        }
    }
    if ($state.SSID -and $state.SSID -ne (Get-CurrentWifiSsid)) {
        netsh wlan connect name="$($state.SSID)" >$null 2>&1
        $deadline = (Get-Date).AddSeconds(12)
        while ((Get-Date) -lt $deadline) {
            Start-Sleep -Milliseconds 1000
            if ((Get-CurrentWifiSsid) -eq $state.SSID) { break }
        }
        if ((Get-CurrentWifiSsid) -ne $state.SSID) { throw "回滚不完整：原 WiFi「$($state.SSID)」未能重新连接。" }
    }
    Write-Host '已尝试回滚到切换前的网络设置。' -ForegroundColor Yellow
}

function Set-DhcpMode([string]$adapter) {
    $a = Get-NetAdapter -Name $adapter -ErrorAction Stop
    Remove-IPv4Config $a.InterfaceIndex
    Set-NetIPInterface -InterfaceIndex $a.InterfaceIndex -AddressFamily IPv4 -Dhcp Enabled
    Set-DnsClientServerAddress -InterfaceIndex $a.InterfaceIndex -ResetServerAddresses
    Write-Host ("已设为【自动获取 IP 和 DNS】(DHCP)：{0}" -f $a.Name) -ForegroundColor Green
}

function Set-StaticMode([string]$adapter, [string]$ip, [string]$mask) {
    Assert-StaticAddress $ip $mask
    $prefix = Convert-MaskToPrefix $mask
    $a = Get-NetAdapter -Name $adapter -ErrorAction Stop
    Remove-IPv4Config $a.InterfaceIndex
    New-NetIPAddress -InterfaceIndex $a.InterfaceIndex -IPAddress $ip -PrefixLength $prefix -AddressFamily IPv4 | Out-Null
    Set-DnsClientServerAddress -InterfaceIndex $a.InterfaceIndex -ResetServerAddresses
    Write-Host ("已设为【预设静态 IP】：{0} = {1} / {2} (/{3})" -f $a.Name, $ip, $mask, $prefix) -ForegroundColor Green
}

function Read-TextOrCancel {
    $buf = ''; $left = [Console]::CursorLeft; $top = [Console]::CursorTop
    while ($true) {
        $k = [Console]::ReadKey($true)
        if ($k.Key -eq 'Escape') { Write-Host ''; return $null }
        if ($k.Key -eq 'Enter') { Write-Host ''; break }
        if ($k.Key -eq 'Backspace') {
            if ($buf.Length -gt 0) {
                $buf = $buf.Substring(0, $buf.Length - 1)
                [Console]::SetCursorPosition($left, $top)
                Write-Host (' ' * ($buf.Length + 2)) -NoNewline
                [Console]::SetCursorPosition($left, $top)
                Write-Host $buf -NoNewline
            }
            continue
        }
        if ($k.KeyChar -and -not [char]::IsControl($k.KeyChar)) { $buf += $k.KeyChar; Write-Host $k.KeyChar -NoNewline }
    }
    return $buf
}

function Choose-Preset($settings) {
    $cfg = $settings.cfg
    $list = @()
    foreach ($name in $settings.lib.INTERNET.Keys) { $list += @{ Category='上网'; Slot='Wifi1'; SSID=$name } }
    foreach ($name in $settings.lib.LAN.Keys) { $list += @{ Category='局域网'; Slot='Wifi2'; SSID=$name; IP=$settings.lib.LAN[$name].IP; Mask=$settings.lib.LAN[$name].Mask } }
    if ($list.Count -eq 0) { throw 'WiFi 库里没有条目' }
    Write-Host ''
    Write-Host '==== 切换预设（选一个 WiFi 自动绑定到 1 或 2）====' -ForegroundColor Cyan
    for ($i = 0; $i -lt $list.Count; $i++) {
        $item = $list[$i]; $extra = ''
        if ($item.Slot -eq 'Wifi2') { $extra = ("  {0}/{1}" -f $item.IP, $item.Mask) }
        $bound = $(if (($item.Slot -eq 'Wifi1' -and $item.SSID -ieq $cfg.Wifi1) -or ($item.Slot -eq 'Wifi2' -and $item.SSID -ieq $cfg.Wifi2)) { '  *当前*' } else { '' })
        Write-Host ("  [{0}] ({1} -> {2}) {3}{4}{5}" -f ($i + 1), $item.Category, $(if ($item.Slot -eq 'Wifi1') { '1' } else { '2' }), $item.SSID, $extra, $bound)
    }
    Write-Host '输入编号或直接输 WiFi 名字回车（Backspace 删，ESC 取消）：' -NoNewline
    $inputText = Read-TextOrCancel
    if ($null -eq $inputText) { Write-Host '已取消' -ForegroundColor Yellow; return }
    $inputText = $inputText.Trim(); if (-not $inputText) { throw '输入为空' }
    $chosen = $null; $idx = 0
    if ([int]::TryParse($inputText, [ref]$idx)) {
        if ($idx -lt 1 -or $idx -gt $list.Count) { throw "编号无效：$inputText" }
        $chosen = $list[$idx - 1]
    } else {
        $exact = @($list | Where-Object { $_.SSID -ceq $inputText })
        if ($exact.Count -eq 0) { $exact = @($list | Where-Object { $_.SSID -ieq $inputText }) }
        if ($exact.Count -eq 0) { $exact = @($list | Where-Object { $_.SSID.IndexOf($inputText, [System.StringComparison]::OrdinalIgnoreCase) -ge 0 }) }
        if ($exact.Count -eq 1) { $chosen = $exact[0] }
        elseif ($exact.Count -gt 1) { throw ("匹配到多个 WiFi：{0}，请输更完整的名字" -f (($exact | ForEach-Object { $_.SSID }) -join ' / ')) }
        else { throw "库里找不到名字包含「$inputText」的 WiFi" }
    }
    $w1 = $cfg.Wifi1; $w2 = $cfg.Wifi2
    if ($chosen.Slot -eq 'Wifi1') { $w1 = $chosen.SSID } else { $w2 = $chosen.SSID }
    Save-Binding $cfg.Adapter $w1 $w2 $cfg.ConflictCheck
    Write-Host ("已绑定：{0} -> {1}「{2}」" -f $chosen.Slot, $chosen.Category, $chosen.SSID) -ForegroundColor Green
}

function Choose-Adapter($settings) {
    $adapters = @(Get-NetAdapter | Sort-Object Name)
    if ($adapters.Count -eq 0) { throw '系统里没有找到网卡' }
    $cfg = $settings.cfg
    Write-Host ''
    Write-Host '==== 选择网卡 ====' -ForegroundColor Cyan
    for ($i = 0; $i -lt $adapters.Count; $i++) {
        $a = $adapters[$i]
        $ips = @(Get-NetIPAddress -InterfaceIndex $a.InterfaceIndex -AddressFamily IPv4 -ErrorAction SilentlyContinue | Where-Object { $_.IPAddress -notlike '169.254.*' } | Select-Object -ExpandProperty IPAddress)
        $type = $(if ($a.InterfaceType -eq 71) { '无线' } else { '其他' })
        $mark = $(if ($a.Name -ieq $cfg.Adapter) { '  *当前*' } else { '' })
        Write-Host ("  [{0}] {1}  [{2}] {3}  {4}{5}" -f ($i + 1), $a.Name, $a.Status, $type, ($ips -join ', '), $mark)
    }
    Write-Host '输入编号或直接输网卡名回车（Backspace 删，ESC 取消）：' -NoNewline
    $inputText = Read-TextOrCancel
    if ($null -eq $inputText) { Write-Host '已取消' -ForegroundColor Yellow; return }
    $inputText = $inputText.Trim(); if (-not $inputText) { throw '输入为空' }
    $chosen = $null; $idx = 0
    if ([int]::TryParse($inputText, [ref]$idx)) {
        if ($idx -lt 1 -or $idx -gt $adapters.Count) { throw "编号无效：$inputText" }
        $chosen = $adapters[$idx - 1]
    } else {
        $exact = @($adapters | Where-Object { $_.Name -ceq $inputText })
        if ($exact.Count -eq 0) { $exact = @($adapters | Where-Object { $_.Name -ieq $inputText }) }
        if ($exact.Count -eq 0) { $exact = @($adapters | Where-Object { $_.Name.IndexOf($inputText, [System.StringComparison]::OrdinalIgnoreCase) -ge 0 }) }
        if ($exact.Count -eq 1) { $chosen = $exact[0] }
        elseif ($exact.Count -gt 1) { throw ("匹配到多个网卡：{0}" -f (($exact | ForEach-Object { $_.Name }) -join ' / ')) }
        else { throw "找不到名字包含「$inputText」的网卡" }
    }
    Save-Binding $chosen.Name $cfg.Wifi1 $cfg.Wifi2 $cfg.ConflictCheck
    Write-Host ("已选择网卡：{0}" -f $chosen.Name) -ForegroundColor Green
}

function Resolve-AdapterName($cfg) {
    if (Get-NetAdapter -Name $cfg.Adapter -ErrorAction SilentlyContinue) { return }
    $wifi = Get-NetAdapter | Where-Object { $_.InterfaceType -eq 71 -and $_.Status -eq 'Up' } | Select-Object -First 1
    if ($wifi) { Write-Host ("未找到网卡「{0}」，自动改用无线网卡「{1}」" -f $cfg.Adapter, $wifi.Name) -ForegroundColor Yellow; $cfg.Adapter = $wifi.Name }
}

while ($true) {
    try {
        $settings = Read-Settings; $cfg = $settings.cfg; $lib = $settings.lib
        Resolve-AdapterName $cfg
        $e1 = Get-LibEntry $lib.INTERNET $cfg.Wifi1
        $e2 = Get-LibEntry $lib.LAN $cfg.Wifi2
    } catch {
        Write-Host ("配置错误：{0}" -f $_.Exception.Message) -ForegroundColor Red
        Read-Host '按回车退出' | Out-Null
        exit 1
    }
    Clear-Host
    Write-Host '================ IP + WiFi 一键切换 ================' -ForegroundColor Cyan
    Write-Host ("配置：{0}  |  WiFi 库：{1}" -f $ConfigPath, $WifiLibPath) -ForegroundColor DarkGray
    Show-Status $cfg.Adapter
    Write-Host '---------------------------------------------------'
    if ($e1) { Write-Host ("  [1] 上网 WiFi「{0}」：自动获取 IP/DNS + 连接" -f $e1.SSID) } else { Write-Host '  [1] 上网 WiFi：未绑定（按 4 选择）' -ForegroundColor Yellow }
    if ($e2) { Write-Host ("  [2] 局域网 WiFi「{0}」：{1} / {2} + 连接" -f $e2.SSID, $e2.IP, $e2.Mask) } else { Write-Host '  [2] 局域网 WiFi：未绑定（按 4 选择）' -ForegroundColor Yellow }
    Write-Host '  [3] 修改 WiFi 库（打开 wifi-library.ini）'
    Write-Host '  [4] 切换预设（从 WiFi 库选名字，绑定到 1 或 2）'
    Write-Host '  [5] 选择网卡（列出所有网卡，选当前要改的网卡）'
    Write-Host ("  [6] IP 冲突检测（预检+复检）：{0}（按 6 切换）" -f $(if ($cfg.ConflictCheck -eq '1') { '开' } else { '关' }))
    Write-Host '---------------------------------------------------'
    Write-Host '按 1 / 2 / 3 / 4 / 5 / 6 选择，TAB 刷新，ESC 退出：' -NoNewline
    $key = [Console]::ReadKey($true)
    if ($key.Key -eq 'Escape') { Write-Host ''; exit 0 }
    Write-Host ''
    if ($key.Key -eq 'Tab') { continue }
    try {
        $settings = Read-Settings; $cfg = $settings.cfg; $lib = $settings.lib
        Resolve-AdapterName $cfg
        $e1 = Get-LibEntry $lib.INTERNET $cfg.Wifi1
        $e2 = Get-LibEntry $lib.LAN $cfg.Wifi2
    } catch {
        Write-Host ("配置错误：{0}" -f $_.Exception.Message) -ForegroundColor Red
        Start-Sleep -Seconds 3; continue
    }
    $state = $null
    try {
        switch ($key.Key.ToString()) {
            'D1' {
                if (-not $e1) { throw '尚未绑定上网 WiFi，请先按 4 选择' }
                $state = Capture-State $cfg.Adapter
                try {
                    Set-DhcpMode $cfg.Adapter
                    Connect-Wifi $e1.SSID $e1.Password
                    Start-Sleep -Seconds 2
                    Write-Host ''
                    Show-Status $cfg.Adapter
                }
                catch {
                    $orig = $_
                    try { Restore-State $state } catch { Write-Host ("回滚不完整：{0}" -f $_.Exception.Message) -ForegroundColor Red }
                    throw $orig
                }
                Start-Sleep -Seconds 2
            }
            'D2' {
                if (-not $e2) { throw '尚未绑定局域网 WiFi，请先按 4 选择' }
                Assert-StaticAddress $e2.IP $e2.Mask
                $state = Capture-State $cfg.Adapter
                try {
                    Connect-Wifi $e2.SSID $e2.Password
                    Start-Sleep -Seconds 2
                    if ($cfg.ConflictCheck -eq '1') {
                        if (Test-OnSubnet $cfg.Adapter $e2.IP $e2.Mask) {
                            $conflictMac = Test-IPConflict $e2.IP $e2.Mask $cfg.Adapter
                            if ($conflictMac) { throw "IP 冲突！$($e2.IP) 已被局域网内设备占用（MAC/来源：$conflictMac），请按 3 在 WiFi 库里换一个 IP" }
                            Write-Host 'IP 冲突预检：未发现占用响应（ARP 探测受路由/AP 隔离影响，设置后将复检）' -ForegroundColor Yellow
                        } else {
                            Write-Host '当前网卡还不在目标网段，跳过 ARP 预检；设置静态 IP 后将立即复检。' -ForegroundColor Yellow
                        }
                    } else { Write-Host 'IP 冲突检测：已关闭（按 6 开启）' -ForegroundColor Yellow }
                    Set-StaticMode $cfg.Adapter $e2.IP $e2.Mask
                    Start-Sleep -Seconds 2
                    if ($cfg.ConflictCheck -eq '1') {
                        $conflictMac2 = Test-IPConflict $e2.IP $e2.Mask $cfg.Adapter
                        if ($conflictMac2) { throw "IP 冲突！$($e2.IP) 在设置后被占用（MAC/来源：$conflictMac2），请按 3 换一个 IP" }
                        Write-Host 'IP 冲突复检：未发现占用响应' -ForegroundColor Yellow
                    }
                    Test-LanConnectivity $e2.IP $e2.Mask $state.Index
                    Write-Host ''; Show-Status $cfg.Adapter
                } catch {
                    $orig = $_
                    try { Restore-State $state } catch { Write-Host ("回滚不完整：{0}" -f $_.Exception.Message) -ForegroundColor Red }
                    throw $orig
                }
                Start-Sleep -Seconds 2
            }
            'D3' {
                $before = (Get-Item -LiteralPath $WifiLibPath).LastWriteTimeUtc
                Start-Process -FilePath 'notepad.exe' -ArgumentList "`"$WifiLibPath`""
                Write-Host '已打开 WiFi 库；保存后菜单自动刷新，按 ESC 或 TAB 可提前返回菜单。' -ForegroundColor Yellow
                $deadline = (Get-Date).AddMinutes(15)
                while ((Get-Date) -lt $deadline) {
                    Start-Sleep -Milliseconds 600
                    if ((Get-Item -LiteralPath $WifiLibPath).LastWriteTimeUtc -ne $before) {
                        Write-Host '检测到 WiFi 库已保存，正在刷新...' -ForegroundColor Green
                        Start-Sleep -Milliseconds 500; break
                    }
                    if ([Console]::KeyAvailable) {
                        $k2 = [Console]::ReadKey($true)
                        if ($k2.Key -eq 'Escape' -or $k2.Key -eq 'Tab') { break }
                    }
                }
            }
            'D4' { Choose-Preset $settings; Start-Sleep -Seconds 2 }
            'D5' { Choose-Adapter $settings; Start-Sleep -Seconds 2 }
            'D6' {
                $newVal = $(if ($cfg.ConflictCheck -eq '1') { '0' } else { '1' })
                Save-Binding $cfg.Adapter $cfg.Wifi1 $cfg.Wifi2 $newVal
                Write-Host ("IP 冲突检测已切换为：{0}" -f $(if ($newVal -eq '1') { '开' } else { '关' })) -ForegroundColor Green
                Start-Sleep -Seconds 2
            }
            default { Write-Host '无效按键，请按 1 / 2 / 3 / 4 / 5 / 6，ESC 退出' -ForegroundColor Yellow; Start-Sleep -Seconds 1 }
        }
    } catch { Write-Host ("操作失败：{0}" -f $_.Exception.Message) -ForegroundColor Red; Start-Sleep -Seconds 4 }
}
