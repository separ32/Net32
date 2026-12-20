using System;
using System.Collections.Generic;
using System.IO;
using System.Management;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.ServiceProcess;
using System.Text;
using System.Web.Script.Serialization;
using Net32.Models;

namespace Net32.Services
{
    public static class NetworkConfigService
    {
        public static List<AdapterInfo> GetNetworkAdapters()
        {
            List<AdapterInfo> list = new List<AdapterInfo>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                        continue;

                    AdapterInfo info = new AdapterInfo();
                    info.Name = ni.Name;
                    info.Description = ni.Description;
                    info.InterfaceId = ni.Id;
                    info.Status = ni.OperationalStatus == OperationalStatus.Up ? "متصل" : "قطع";
                    info.SpeedMbps = ni.Speed > 0 ? (ni.Speed / 1000000L) : 0;
                    info.AdapterType = ni.NetworkInterfaceType.ToString();
                    info.IsWireless = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ||
                                      (ni.Name != null && ni.Name.IndexOf("wi-fi", StringComparison.OrdinalIgnoreCase) >= 0) ||
                                      (ni.Description != null && ni.Description.IndexOf("wireless", StringComparison.OrdinalIgnoreCase) >= 0);
                    info.MacAddress = FormatMac(ni.GetPhysicalAddress());

                    IPInterfaceProperties props = ni.GetIPProperties();
                    foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            info.IpAddress = ua.Address.ToString();
                            info.SubnetMask = ua.IPv4Mask != null ? ua.IPv4Mask.ToString() : "";
                            break;
                        }
                    }

                    foreach (GatewayIPAddressInformation gw in props.GatewayAddresses)
                    {
                        if (gw.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            info.Gateway = gw.Address.ToString();
                            break;
                        }
                    }

                    List<string> dnsList = new List<string>();
                    foreach (System.Net.IPAddress dns in props.DnsAddresses)
                    {
                        if (dns.AddressFamily == AddressFamily.InterNetwork)
                        {
                            dnsList.Add(dns.ToString());
                        }
                    }
                    info.DnsServers = string.Join(", ", dnsList.ToArray());

                    try
                    {
                        IPv4InterfaceProperties v4 = props.GetIPv4Properties();
                        if (v4 != null)
                        {
                            info.DhcpEnabled = v4.IsDhcpEnabled;
                        }
                    }
                    catch
                    {
                    }

                    list.Add(info);
                }
            }
            catch (Exception ex)
            {
                CommandRunner.Log("GetNetworkAdapters error: " + ex.Message);
            }
            return list;
        }

        private static string FormatMac(PhysicalAddress addr)
        {
            if (addr == null) return "";
            byte[] bytes = addr.GetAddressBytes();
            if (bytes.Length == 0) return "";
            string[] parts = new string[bytes.Length];
            for (int i = 0; i < bytes.Length; i++)
                parts[i] = bytes[i].ToString("X2");
            return string.Join("-", parts);
        }

        public static CommandResult SetStaticIp(string adapterName, string ip, string subnetMask, string gateway, string primaryDns, string secondaryDns)
        {
            string args;
            if (string.IsNullOrEmpty(gateway))
            {
                args = string.Format("interface ip set address name=\"{0}\" static {1} {2}", adapterName, ip, subnetMask);
            }
            else
            {
                args = string.Format("interface ip set address name=\"{0}\" static {1} {2} {3}", adapterName, ip, subnetMask, gateway);
            }

            CommandResult res = CommandRunner.Run("netsh", args);
            CommandRunner.Log("SetStaticIp: " + args + " => " + res.ExitCode + " " + res.StdOut + " " + res.StdErr);

            if (res.Success && !string.IsNullOrEmpty(primaryDns))
            {
                CommandRunner.Run("netsh", string.Format("interface ip set dns name=\"{0}\" static {1} primary", adapterName, primaryDns));
                if (!string.IsNullOrEmpty(secondaryDns))
                {
                    CommandRunner.Run("netsh", string.Format("interface ip add dns name=\"{0}\" {1} index=2", adapterName, secondaryDns));
                }
            }
            return res;
        }

        public static CommandResult SetDhcp(string adapterName)
        {
            CommandResult r1 = CommandRunner.Run("netsh", string.Format("interface ip set address name=\"{0}\" dhcp", adapterName));
            CommandRunner.Run("netsh", string.Format("interface ip set dns name=\"{0}\" dhcp", adapterName));
            CommandRunner.Log("SetDhcp: " + adapterName + " => " + r1.ExitCode);
            return r1;
        }

        public static bool EnableIcs(string internetAdapterName, string lanAdapterName, out string message)
        {
            message = "";
            try
            {
                if (string.Equals(internetAdapterName, lanAdapterName, StringComparison.OrdinalIgnoreCase))
                {
                    message = "کارت شبکه اینترنت و کارت شبکه محلی نمی‌توانند یکی باشند.";
                    return false;
                }

                // Ensure SharedAccess (ICS) service is set to Automatic and running
                DiagnosticsService.EnsureServiceRunning("SharedAccess");

                Type hnetType = Type.GetTypeFromProgID("HNetCfg.HNetShare");
                if (hnetType == null)
                {
                    message = "سرویس COM اشتراک‌گذاری اینترنت ویندوز (HNetCfg.HNetShare) در دسترس نیست.";
                    return false;
                }

                dynamic shareManager = Activator.CreateInstance(hnetType);
                dynamic connections = shareManager.EnumEveryConnection;

                dynamic publicConfig = null;
                dynamic privateConfig = null;

                // First disable any existing ICS to avoid conflicts
                foreach (dynamic conn in connections)
                {
                    dynamic props = shareManager.NetConnectionProps(conn);
                    string name = Convert.ToString(props.Name);
                    dynamic cfg = shareManager.INetSharingConfigurationForINetConnection(conn);

                    try
                    {
                        if (cfg.SharingEnabled)
                        {
                            cfg.DisableSharing();
                        }
                    }
                    catch
                    {
                    }

                    if (string.Equals(name, internetAdapterName, StringComparison.OrdinalIgnoreCase))
                    {
                        publicConfig = cfg;
                    }
                    else if (string.Equals(name, lanAdapterName, StringComparison.OrdinalIgnoreCase))
                    {
                        privateConfig = cfg;
                    }
                }

                if (publicConfig == null)
                {
                    message = "کارت شبکه منبع اینترنت پیدا نشد: " + internetAdapterName;
                    return false;
                }
                if (privateConfig == null)
                {
                    message = "کارت شبکه مقصد (محلی) پیدا نشد: " + lanAdapterName;
                    return false;
                }

                // 0 = ICSSHARINGTYPE_PUBLIC, 1 = ICSSHARINGTYPE_PRIVATE
                publicConfig.EnableSharing(0);
                privateConfig.EnableSharing(1);

                message = string.Format("اشتراک‌گذاری اینترنت (ICS) با موفقیت از «{0}» به «{1}» فعال شد.\nآی‌پی کارت شبکه محلی به صورت استاندارد روی 192.168.137.1 تنظیم می‌شود.", internetAdapterName, lanAdapterName);
                CommandRunner.Log("ICS enabled: " + internetAdapterName + " -> " + lanAdapterName);
                return true;
            }
            catch (Exception ex)
            {
                message = "خطا در فعال‌سازی ICS: " + ex.Message + "\nنکته: مطمئن شوید کارت شبکه مقصد وصل است و آنتی‌ویروس یا سرویس SharedAccess مسدود نشده است.";
                CommandRunner.Log("EnableIcs error: " + ex.ToString());
                return false;
            }
        }

        public static bool DisableAllIcs(out string message)
        {
            message = "";
            try
            {
                Type hnetType = Type.GetTypeFromProgID("HNetCfg.HNetShare");
                if (hnetType == null)
                {
                    message = "سرویس ICS در دسترس نیست.";
                    return false;
                }

                dynamic shareManager = Activator.CreateInstance(hnetType);
                dynamic connections = shareManager.EnumEveryConnection;
                int count = 0;

                foreach (dynamic conn in connections)
                {
                    dynamic cfg = shareManager.INetSharingConfigurationForINetConnection(conn);
                    try
                    {
                        if (cfg.SharingEnabled)
                        {
                            cfg.DisableSharing();
                            count++;
                        }
                    }
                    catch
                    {
                    }
                }

                message = count > 0
                    ? "اشتراک‌گذاری اینترنت (ICS) با موفقیت غیرفعال شد."
                    : "هیچ اشتراک‌گذاری اینترنت فعالی یافت نشد.";
                return true;
            }
            catch (Exception ex)
            {
                message = "خطا در غیرفعال‌سازی ICS: " + ex.Message;
                return false;
            }
        }

        public static bool SetWorkgroup(string newWorkgroup, out string message)
        {
            message = "";
            try
            {
                if (string.IsNullOrWhiteSpace(newWorkgroup))
                {
                    message = "نام Workgroup نمی‌تواند خالی باشد.";
                    return false;
                }

                using (ManagementObject cs = new ManagementObject("Win32_ComputerSystem.Name='" + Environment.MachineName + "'"))
                {
                    ManagementBaseObject inParams = cs.GetMethodParameters("JoinDomainOrWorkgroup");
                    inParams["Name"] = newWorkgroup.Trim();
                    ManagementBaseObject outParams = cs.InvokeMethod("JoinDomainOrWorkgroup", inParams, null);
                    uint ret = Convert.ToUInt32(outParams["ReturnValue"]);
                    if (ret == 0)
                    {
                        message = "نام Workgroup با موفقیت به «" + newWorkgroup.Trim() + "» تغییر یافت. برای اعمال کامل، یک‌بار سیستم را ریستارت کنید.";
                        return true;
                    }
                    message = "تغییر Workgroup ناموفق بود (کد خطا: " + ret + ").";
                    return false;
                }
            }
            catch (Exception ex)
            {
                message = "خطا در تغییر Workgroup: " + ex.Message;
                return false;
            }
        }

        public static string CreateBackup()
        {
            string fileName = string.Format("Net32_Backup_{0:yyyyMMdd_HHmmss}.json", DateTime.Now);
            string path = Path.Combine(AppInfo.BackupDirectory, fileName);

            Dictionary<string, object> snapshot = new Dictionary<string, object>();
            snapshot["Timestamp"] = DateTime.Now.ToString("o");
            snapshot["MachineName"] = Environment.MachineName;
            snapshot["OS"] = SystemInfoService.GetOsFriendlyName();
            snapshot["Workgroup"] = SystemInfoService.GetWorkgroup();
            snapshot["Adapters"] = GetNetworkAdapters();
            snapshot["Shares"] = ShareService.GetShares();

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            File.WriteAllText(path, serializer.Serialize(snapshot), Encoding.UTF8);
            CommandRunner.Log("Backup created: " + path);
            return path;
        }

        public static string RunQuickRepair(string action)
        {
            StringBuilder sb = new StringBuilder();
            switch (action)
            {
                case "ipconfigall":
                    sb.AppendLine(CommandRunner.Run("ipconfig", "/all").StdOut);
                    break;
                case "flushdns":
                    sb.AppendLine(CommandRunner.Run("ipconfig", "/flushdns").StdOut);
                    break;
                case "registerdns":
                    sb.AppendLine(CommandRunner.Run("ipconfig", "/registerdns").StdOut);
                    break;
                case "renewip":
                    sb.AppendLine(CommandRunner.Run("ipconfig", "/release").StdOut);
                    sb.AppendLine(CommandRunner.Run("ipconfig", "/renew").StdOut);
                    break;
                case "nbtstat":
                    sb.AppendLine(CommandRunner.Run("nbtstat", "-R").StdOut);
                    sb.AppendLine(CommandRunner.Run("nbtstat", "-RR").StdOut);
                    break;
                case "cleararp":
                    sb.AppendLine(CommandRunner.Run("netsh", "interface ip delete arpcache").StdOut);
                    sb.AppendLine(CommandRunner.Run("arp", "-d *").StdOut);
                    break;
                case "winsock":
                    sb.AppendLine(CommandRunner.Run("netsh", "winsock reset").StdOut);
                    sb.AppendLine("برای اعمال کامل ریست Winsock، سیستم را ریستارت کنید.");
                    break;
                case "tcpip":
                    sb.AppendLine(CommandRunner.Run("netsh", "int ip reset").StdOut);
                    sb.AppendLine(CommandRunner.Run("netsh", "int ipv4 reset").StdOut);
                    sb.AppendLine(CommandRunner.Run("netsh", "int ipv6 reset").StdOut);
                    sb.AppendLine("برای اعمال کامل ریست TCP/IP، سیستم را ریستارت کنید.");
                    break;
                case "fullreset":
                    sb.AppendLine("=== شروع ریست جامع و کامل شبکه ===");
                    sb.AppendLine(CommandRunner.Run("ipconfig", "/flushdns").StdOut);
                    sb.AppendLine(CommandRunner.Run("ipconfig", "/registerdns").StdOut);
                    sb.AppendLine(CommandRunner.Run("nbtstat", "-R").StdOut);
                    sb.AppendLine(CommandRunner.Run("nbtstat", "-RR").StdOut);
                    sb.AppendLine(CommandRunner.Run("netsh", "interface ip delete arpcache").StdOut);
                    sb.AppendLine(CommandRunner.Run("netsh", "winsock reset").StdOut);
                    sb.AppendLine(CommandRunner.Run("netsh", "int ip reset").StdOut);
                    sb.AppendLine(CommandRunner.Run("netsh", "int ipv4 reset").StdOut);
                    sb.AppendLine(CommandRunner.Run("ipconfig", "/release").StdOut);
                    sb.AppendLine(CommandRunner.Run("ipconfig", "/renew").StdOut);
                    sb.AppendLine("✔ تمام دستورات ریست شبکه اجرا شد. برای اعمال نهایی Winsock/TCP-IP سیستم را یک‌بار ریستارت کنید.");
                    break;
                case "restartservices":
                    string[] services = new string[]
                    {
                        "LanmanServer", "LanmanWorkstation", "fdPHost", "FDResPub",
                        "SSDPSRV", "upnphost", "lmhosts", "Dnscache", "Dhcp", "NlaSvc", "netprofm"
                    };
                    foreach (string svc in services)
                    {
                        bool ok = DiagnosticsService.EnsureServiceRunning(svc);
                        sb.AppendLine(svc + ": " + (ok ? "فعال شد ✔" : "در دسترس نیست / خطا"));
                    }
                    break;
                case "optimize":
                    sb.AppendLine(OptimizeNetworkPerformance());
                    break;
                case "internetboost":
                    sb.AppendLine(OptimizeInternetSpeed());
                    break;
                case "dnsbench":
                    sb.AppendLine(BenchmarkDnsServers());
                    break;
                case "lanscan":
                    sb.AppendLine(ScanLocalSubnetDevices());
                    break;
                case "ports":
                    sb.AppendLine("=== پورت‌های مهم شبکه و اتصال‌های فعال ===");
                    sb.AppendLine("SMB (445): " + (SystemInfoService.IsTcpPortOpen("127.0.0.1", 445, 500) ? "باز ✔" : "بسته ✖"));
                    sb.AppendLine("Net32 Control (43233): " + (SystemInfoService.IsTcpPortOpen("127.0.0.1", 43233, 500) ? "باز ✔" : "بسته ✖"));
                    sb.AppendLine("Net32 File Transfer (43234): " + (SystemInfoService.IsTcpPortOpen("127.0.0.1", 43234, 500) ? "باز ✔" : "بسته ✖"));
                    sb.AppendLine(CommandRunner.Run("netstat", "-an -p TCP").StdOut);
                    break;
            }
            return sb.ToString().Trim();
        }

        public static string OptimizeNetworkPerformance()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("🚀 شروع بهینه‌سازی سرعت انتقال، پینگ و پایداری شبکه (Win 7-11)...");

            // 1. TCP Auto-Tuning & Receive Side Scaling (RSS)
            CommandRunner.Run("netsh", "int tcp set global autotuninglevel=normal");
            CommandRunner.Run("netsh", "int tcp set global rss=enabled");
            CommandRunner.Run("netsh", "int tcp set global chimney=disabled");
            sb.AppendLine("✔ تنظیمات TCP Auto-Tuning و RSS برای حداکثر سرعت لن و اینترنت بهینه شد.");

            // 2. Remove Windows 10-packet/ms Network Throttling cap
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile"))
                {
                    if (k != null)
                    {
                        k.SetValue("NetworkThrottlingIndex", unchecked((int)0xFFFFFFFF), Microsoft.Win32.RegistryValueKind.DWord);
                        k.SetValue("SystemResponsiveness", 0, Microsoft.Win32.RegistryValueKind.DWord);
                    }
                }
                sb.AppendLine("✔ محدودیت مصنوعی سرعت شبکه ویندوز (NetworkThrottlingIndex) حذف شد.");
            }
            catch (Exception ex)
            {
                sb.AppendLine("⚠ تنظیم SystemProfile: " + ex.Message);
            }

            // 3. Disable Nagle's algorithm on active TCP/IP interfaces for lower ping & snappier SMB
            try
            {
                int ifaceCount = 0;
                using (Microsoft.Win32.RegistryKey ifaces = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces", true))
                {
                    if (ifaces != null)
                    {
                        foreach (string sub in ifaces.GetSubKeyNames())
                        {
                            using (Microsoft.Win32.RegistryKey sk = ifaces.OpenSubKey(sub, true))
                            {
                                if (sk == null) continue;
                                object ip = sk.GetValue("DhcpIPAddress") ?? sk.GetValue("IPAddress");
                                if (ip != null && !string.IsNullOrEmpty(ip.ToString()))
                                {
                                    sk.SetValue("TcpAckFrequency", 1, Microsoft.Win32.RegistryValueKind.DWord);
                                    sk.SetValue("TCPNoDelay", 1, Microsoft.Win32.RegistryValueKind.DWord);
                                    ifaceCount++;
                                }
                            }
                        }
                    }
                }
                sb.AppendLine(string.Format("✔ الگوریتم Nagle (تأخیر بسته) روی {0} کارت شبکه فعال بهینه شد (کاهش پینگ).", ifaceCount));
            }
            catch (Exception ex)
            {
                sb.AppendLine("⚠ بهینه‌سازی Nagle: " + ex.Message);
            }

            // 4. Clean stale caches
            CommandRunner.Run("ipconfig", "/flushdns");
            CommandRunner.Run("nbtstat", "-R");
            CommandRunner.Run("netsh", "interface ip delete arpcache");
            sb.AppendLine("✔ کش‌های قدیمی DNS، NetBIOS و ARP پاک‌سازی شدند.");
            sb.AppendLine("🎉 بهینه‌سازی شبکه با موفقیت انجام شد!");
            return sb.ToString();
        }

        public static string OptimizeInternetSpeed()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("شروع بهینه‌سازی اختصاصی سرعت اینترنت (دانلود و آپلود) — بدون تغییر در تنظیمات شبکه محلی و اشتراک فایل...");

            // 1. Free Windows QoS Reservable Bandwidth (0%) for full download/upload throughput
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Policies\Microsoft\Windows\Psched"))
                {
                    if (k != null)
                        k.SetValue("NonBestEffortLimit", 0, Microsoft.Win32.RegistryValueKind.DWord);
                }
                sb.AppendLine("✔ پهنای‌باند رزروشده QoS ویندوز آزاد شد (NonBestEffortLimit = 0).");
            }
            catch (Exception ex)
            {
                sb.AppendLine("⚠ تنظیم QoS: " + ex.Message);
            }

            // 2. TCP Internet Template: Auto-Tuning, RSS & CUBIC/CTCP Congestion Control
            CommandRunner.Run("netsh", "int tcp set global autotuninglevel=normal");
            CommandRunner.Run("netsh", "int tcp set global rss=enabled");
            CommandRunner.Run("netsh", "int tcp set global timestamps=disabled");
            CommandRunner.Run("netsh", "int tcp set global initialRto=2000");

            CommandResult cubicRes = CommandRunner.Run("netsh", "int tcp set supplemental template=internet congestionprovider=cubic");
            if (cubicRes.ExitCode == 0)
            {
                sb.AppendLine("✔ الگوریتم کنترل ازدحام اینترنت CUBIC + TCP Auto-Tuning و RSS فعال شدند.");
            }
            else
            {
                CommandRunner.Run("netsh", "int tcp set global congestionprovider=ctcp");
                sb.AppendLine("✔ الگوریتم کنترل ازدحام CTCP + TCP Auto-Tuning و RSS (سازگار با ویندوز ۷/۸) فعال شدند.");
            }

            // 3. Stop Windows Update Delivery Optimization P2P from consuming upload/download bandwidth
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization"))
                {
                    if (k != null)
                        k.SetValue("DODownloadMode", 0, Microsoft.Win32.RegistryValueKind.DWord);
                }
                sb.AppendLine("✔ اشتراک‌گذاری P2P آپدیت ویندوز (مصرف مخفی آپلود/دانلود در پس‌زمینه) غیرفعال شد.");
            }
            catch (Exception ex)
            {
                sb.AppendLine("⚠ تنظیم Delivery Optimization: " + ex.Message);
            }

            // 4. Optimize TCP ephemeral ports & connection reuse for multi-connection downloaders (IDM / browsers)
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters"))
                {
                    if (k != null)
                    {
                        k.SetValue("MaxUserPort", 65534, Microsoft.Win32.RegistryValueKind.DWord);
                        k.SetValue("TcpTimedWaitDelay", 30, Microsoft.Win32.RegistryValueKind.DWord);
                    }
                }
                using (Microsoft.Win32.RegistryKey m = Microsoft.Win32.Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile"))
                {
                    if (m != null)
                        m.SetValue("NetworkThrottlingIndex", unchecked((int)0xFFFFFFFF), Microsoft.Win32.RegistryValueKind.DWord);
                }
                sb.AppendLine("✔ ظرفیت پورت‌های دانلود چندرشته‌ای (MaxUserPort) و محدودیت ترافیک ویندوز بهینه شدند.");
            }
            catch (Exception ex)
            {
                sb.AppendLine("⚠ بهینه‌سازی پارامترهای TCP/IP: " + ex.Message);
            }

            // 5. Flush DNS cache for faster initial website/server lookups
            CommandRunner.Run("ipconfig", "/flushdns");
            sb.AppendLine("✔ کش DNS پاک‌سازی شد.");
            sb.AppendLine("پایان: بهینه‌سازی اختصاصی دانلود و آپلود اینترنت با موفقیت انجام شد (تنظیمات LAN و اشتراک فایل بدون تغییر ماندند).");
            return sb.ToString();
        }

        public static string BenchmarkDnsServers()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("⚡ تست پینگ سرورهای DNS معتبر (به ترتیب سرعت):");
            sb.AppendLine("────────────────────────────────────────────────");

            string[][] servers = new string[][]
            {
                new string[] { "Cloudflare", "1.1.1.1" },
                new string[] { "Google DNS", "8.8.8.8" },
                new string[] { "Quad9", "9.9.9.9" },
                new string[] { "Shecan (شکن)", "178.22.122.100" },
                new string[] { "403.online", "10.202.10.202" },
                new string[] { "Electro", "78.157.42.100" },
                new string[] { "Radar Game", "10.202.10.10" }
            };

            string bestName = "";
            string bestIp = "";
            long bestMs = long.MaxValue;

            foreach (string[] srv in servers)
            {
                try
                {
                    using (Ping p = new Ping())
                    {
                        PingReply r = p.Send(srv[1], 1800);
                        if (r != null && r.Status == IPStatus.Success)
                        {
                            sb.AppendLine(string.Format("  ✔ {0,-16} ({1,-15})  ->  {2} ms", srv[0], srv[1], r.RoundtripTime));
                            if (r.RoundtripTime < bestMs)
                            {
                                bestMs = r.RoundtripTime;
                                bestName = srv[0];
                                bestIp = srv[1];
                            }
                        }
                        else
                        {
                            sb.AppendLine(string.Format("  ✖ {0,-16} ({1,-15})  ->  Timeout", srv[0], srv[1]));
                        }
                    }
                }
                catch
                {
                    sb.AppendLine(string.Format("  ✖ {0,-16} ({1,-15})  ->  خطا", srv[0], srv[1]));
                }
            }

            if (!string.IsNullOrEmpty(bestIp))
            {
                sb.AppendLine();
                sb.AppendLine(string.Format("🏆 سریع‌ترین DNS فعلی برای اینترنت شما: {0} ({1}) با پینگ {2}ms", bestName, bestIp, bestMs));
            }
            return sb.ToString();
        }

        public static string ScanLocalSubnetDevices()
        {
            StringBuilder sb = new StringBuilder();
            string localIp = SystemInfoService.GetPrimaryLocalIp();
            int lastDot = localIp.LastIndexOf('.');
            if (lastDot <= 0)
                return "آی‌پی معتبر شبکه محلی یافت نشد.";

            string prefix = localIp.Substring(0, lastDot);
            sb.AppendLine(string.Format("🔎 اسکن سریع دستگاه‌های فعال در رنج {0}.1 تا {0}.254 ...", prefix));

            List<string> found = new List<string>();
            object lockObj = new object();
            System.Threading.CountdownEvent cde = new System.Threading.CountdownEvent(254);

            for (int i = 1; i <= 254; i++)
            {
                string ip = prefix + "." + i;
                System.Threading.ThreadPool.QueueUserWorkItem(delegate(object state)
                {
                    string targetIp = (string)state;
                    try
                    {
                        using (Ping p = new Ping())
                        {
                            PingReply r = p.Send(targetIp, 350);
                            if (r != null && r.Status == IPStatus.Success)
                            {
                                string host = "";
                                try
                                {
                                    System.Net.IPHostEntry he = System.Net.Dns.GetHostEntry(targetIp);
                                    if (he != null) host = he.HostName;
                                }
                                catch { }

                                string line = string.Format("  🟢 {0,-15}  |  {1,3} ms  |  {2}",
                                    targetIp, r.RoundtripTime, string.IsNullOrEmpty(host) ? "(دستگاه شبکه)" : host);
                                lock (lockObj) { found.Add(line); }
                            }
                        }
                    }
                    catch { }
                    finally { cde.Signal(); }
                }, ip);
            }

            cde.Wait(12000);
            found.Sort();
            foreach (string line in found) sb.AppendLine(line);
            sb.AppendLine(string.Format("✔ جمع کل دستگاه‌های پاسخ‌گو در شبکه محلی: {0} دستگاه", found.Count));
            return sb.ToString();
        }

        public static bool StartWifiHostedNetwork(string ssid, string password, out string message)
        {
            message = "";
            if (string.IsNullOrWhiteSpace(ssid))
            {
                message = "نام شبکه وای‌فای (SSID) را وارد کنید.";
                return false;
            }
            if (string.IsNullOrEmpty(password) || password.Length < 8)
            {
                message = "رمز عبور هات‌اسپات وایرلس باید حداقل 8 کاراکتر باشد.";
                return false;
            }

            DiagnosticsService.EnsureServiceRunning("WlanSvc");
            DiagnosticsService.EnsureServiceRunning("SharedAccess");

            CommandResult r1 = CommandRunner.Run("netsh", string.Format("wlan set hostednetwork mode=allow ssid=\"{0}\" key=\"{1}\"", ssid.Trim(), password));
            if (!r1.Success)
            {
                message = "کارت وایرلس این سیستم از Hosted Network کلاسیک پشتیبانی نمی‌کند (رایج در ویندوز 10/11 جدید).\nاز دکمه «باز کردن Mobile Hotspot ویندوز» استفاده کنید.\nجزئیات: " + r1.StdOut + " " + r1.StdErr;
                return false;
            }

            CommandResult r2 = CommandRunner.Run("netsh", "wlan start hostednetwork");
            if (r2.Success)
            {
                message = string.Format("هات‌اسپات وایرلس «{0}» با موفقیت روشن شد!\nاکنون سیستم دوم می‌تواند با وای‌فای به آن متصل شود و از بخش ICS اینترنت لن یا وایرلس را روی آن شیر کنید.", ssid.Trim());
                return true;
            }

            message = "راه‌اندازی Hosted Network ناموفق بود:\n" + r2.StdOut + "\n" + r2.StdErr + "\nپیشنهاد در ویندوز 10/11: از Mobile Hotspot ویندوز استفاده کنید.";
            return false;
        }

        public static bool StopWifiHostedNetwork(out string message)
        {
            CommandResult r = CommandRunner.Run("netsh", "wlan stop hostednetwork");
            message = r.Success ? "هات‌اسپات وایرلس (Hosted Network) متوقف شد." : "خطا در توقف هات‌اسپات: " + r.StdOut + " " + r.StdErr;
            return r.Success;
        }

        public static void OpenWindowsHotspotSettings()
        {
            try
            {
                if (SystemInfoService.IsWindows10Or11())
                {
                    System.Diagnostics.Process.Start("ms-settings:network-mobilehotspot");
                }
                else
                {
                    System.Diagnostics.Process.Start("ncpa.cpl");
                }
            }
            catch
            {
            }
        }
    }
}
