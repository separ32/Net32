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
            }
            return sb.ToString().Trim();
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
