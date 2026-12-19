using System;
using System.Collections.Generic;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Principal;
using Microsoft.Win32;

namespace Net32.Services
{
    public static class SystemInfoService
    {
        public static bool IsAdministrator()
        {
            try
            {
                WindowsIdentity identity = WindowsIdentity.GetCurrent();
                WindowsPrincipal principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }

        public static bool IsWindows7()
        {
            Version v = Environment.OSVersion.Version;
            return v.Major == 6 && v.Minor == 1;
        }

        public static bool IsWindows10Or11()
        {
            return Environment.OSVersion.Version.Major >= 10;
        }

        public static string GetOsFriendlyName()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (key != null)
                    {
                        string productName = Convert.ToString(key.GetValue("ProductName", "Windows"));
                        string buildStr = Convert.ToString(key.GetValue("CurrentBuildNumber", "0"));
                        string csd = Convert.ToString(key.GetValue("CSDVersion", ""));
                        int build = 0;
                        int.TryParse(buildStr, out build);

                        if (build >= 22000 && productName.Contains("Windows 10"))
                        {
                            productName = productName.Replace("Windows 10", "Windows 11");
                        }

                        string arch = Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit";
                        if (!string.IsNullOrEmpty(csd))
                        {
                            return string.Format("{0} ({1}, {2})", productName, csd, arch);
                        }
                        return string.Format("{0} (Build {1}, {2})", productName, buildStr, arch);
                    }
                }
            }
            catch
            {
            }
            return Environment.OSVersion.VersionString;
        }

        public static string GetWorkgroup()
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT Workgroup, Domain FROM Win32_ComputerSystem"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        object wg = obj["Workgroup"];
                        if (wg != null && !string.IsNullOrEmpty(wg.ToString()))
                            return wg.ToString();
                        object dom = obj["Domain"];
                        if (dom != null && !string.IsNullOrEmpty(dom.ToString()))
                            return dom.ToString();
                    }
                }
            }
            catch
            {
            }
            return "WORKGROUP";
        }

        public static bool HasNet32ShareAccount()
        {
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                    "SELECT Name, Disabled FROM Win32_UserAccount WHERE LocalAccount = True AND Name = 'Net32Share'"))
                {
                    foreach (ManagementObject obj in s.Get())
                    {
                        return !Convert.ToBoolean(obj["Disabled"]);
                    }
                }
            }
            catch { }
            return false;
        }

        public static string GetCurrentLoginHint()
        {
            // If user configured a dedicated Net32Share password on this PC, advertise it automatically so the peer only asks for that exact password!
            if (HasNet32ShareAccount())
            {
                return Environment.MachineName + "\\Net32Share";
            }
            return Environment.MachineName + "\\" + Environment.UserName;
        }

        public static string GetMicrosoftAccountHint()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\IdentityCRL\UserExtendedProperties"))
                {
                    if (key != null)
                    {
                        string[] names = key.GetSubKeyNames();
                        if (names != null && names.Length > 0 && names[0].Contains("@"))
                            return "MicrosoftAccount\\" + names[0];
                    }
                }
            }
            catch { }
            return "";
        }

        public static string GetPrimaryLocalIp()
        {
            string fallback = "127.0.0.1";
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;

                    string desc = (ni.Description ?? "").ToLowerInvariant();
                    bool isVirtual = desc.Contains("virtual") || desc.Contains("vmware") ||
                                     desc.Contains("hyper-v") || desc.Contains("tap-") ||
                                     desc.Contains("vpn") || desc.Contains("loopback");

                    IPInterfaceProperties props = ni.GetIPProperties();
                    foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            string ip = ua.Address.ToString();
                            if (ip.StartsWith("169.254."))
                            {
                                if (fallback == "127.0.0.1") fallback = ip;
                                continue;
                            }
                            if (!isVirtual)
                                return ip;
                            if (fallback == "127.0.0.1")
                                fallback = ip;
                        }
                    }
                }
            }
            catch
            {
            }
            return fallback;
        }

        public static List<string> GetAllLocalIpv4Addresses()
        {
            List<string> ips = new List<string>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                    IPInterfaceProperties props = ni.GetIPProperties();
                    foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            string ip = ua.Address.ToString();
                            if (!ips.Contains(ip))
                                ips.Add(ip);
                        }
                    }
                }
            }
            catch
            {
            }
            return ips;
        }

        public static bool CheckInternetAccess()
        {
            try
            {
                using (Ping ping = new Ping())
                {
                    PingReply r1 = ping.Send("8.8.8.8", 2000);
                    if (r1 != null && r1.Status == IPStatus.Success) return true;

                    PingReply r2 = ping.Send("1.1.1.1", 2000);
                    if (r2 != null && r2.Status == IPStatus.Success) return true;
                }
            }
            catch
            {
            }

            try
            {
                using (TcpClient client = new TcpClient())
                {
                    IAsyncResult ar = client.BeginConnect("1.1.1.1", 443, null, null);
                    if (ar.AsyncWaitHandle.WaitOne(2000, false) && client.Connected)
                    {
                        client.EndConnect(ar);
                        return true;
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        public static bool IsTcpPortOpen(string host, int port, int timeoutMs)
        {
            try
            {
                using (TcpClient client = new TcpClient())
                {
                    IAsyncResult ar = client.BeginConnect(host, port, null, null);
                    bool ok = ar.AsyncWaitHandle.WaitOne(timeoutMs, false);
                    if (ok && client.Connected)
                    {
                        client.EndConnect(ar);
                        return true;
                    }
                }
            }
            catch
            {
            }
            return false;
        }
    }
}
