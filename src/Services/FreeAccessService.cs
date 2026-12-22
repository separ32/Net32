using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace Net32.Services
{
    public class DnsPreset
    {
        public string Name;
        public string Primary;
        public string Secondary;
        public override string ToString()
        {
            return string.Format("{0}  ({1} , {2})", Name, Primary, Secondary);
        }
    }

    public static class FreeAccessService
    {
        [DllImport("wininet.dll", SetLastError = true)]
        private static extern bool InternetSetOption(IntPtr hInternet, int dwOption, IntPtr lpBuffer, int dwBufferLength);

        private const int INTERNET_OPTION_SETTINGS_CHANGED = 39;
        private const int INTERNET_OPTION_REFRESH = 37;

        public const string DefaultLanBypass = "localhost;127.*;10.*;172.16.*;172.17.*;172.18.*;172.19.*;172.2*.*;172.30.*;172.31.*;192.168.*;*.local;<local>";
        private const string WarpPlusLatestApi = "https://api.github.com/repos/bepass-org/warp-plus/releases/latest";

        private static Process _coreProcess;
        private static readonly object _procLock = new object();

        public static string CoreDirectory
        {
            get
            {
                string dir = Path.Combine(AppInfo.DataDirectory, "Core");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string WarpPlusExePath
        {
            get { return Path.Combine(CoreDirectory, "warp-plus.exe"); }
        }

        public static bool IsCoreInstalled
        {
            get { return File.Exists(WarpPlusExePath); }
        }

        public static bool IsCoreRunning
        {
            get
            {
                lock (_procLock)
                {
                    return _coreProcess != null && !_coreProcess.HasExited;
                }
            }
        }

        public static List<DnsPreset> GetPublicDnsPresets()
        {
            List<DnsPreset> list = new List<DnsPreset>();
            list.Add(new DnsPreset { Name = "شکن (Shecan — آنتی‌تحریم)", Primary = "178.22.122.100", Secondary = "185.51.200.2" });
            list.Add(new DnsPreset { Name = "۴۰۳ (403.online — آنتی‌تحریم)", Primary = "10.202.10.202", Secondary = "10.202.10.102" });
            list.Add(new DnsPreset { Name = "الکترو (Electro — گیم و تحریم)", Primary = "78.157.42.100", Secondary = "78.157.42.101" });
            list.Add(new DnsPreset { Name = "رادار گیم (Radar Game)", Primary = "10.202.10.10", Secondary = "10.202.10.11" });
            list.Add(new DnsPreset { Name = "بگذر (Begzar)", Primary = "185.55.226.26", Secondary = "185.55.225.25" });
            list.Add(new DnsPreset { Name = "Cloudflare (سریع و عمومی)", Primary = "1.1.1.1", Secondary = "1.0.0.1" });
            list.Add(new DnsPreset { Name = "Google Public DNS", Primary = "8.8.8.8", Secondary = "8.8.4.4" });
            list.Add(new DnsPreset { Name = "Quad9 (امن و ضدبدافزار)", Primary = "9.9.9.9", Secondary = "149.112.112.112" });
            return list;
        }

        // ============================================================
        // Mode 1: Open-Source WARP / WARP-in-WARP (Gool) / Psiphon Core
        // ============================================================

        public static bool DownloadWarpPlusCore(Action<string> onStatus, out string error)
        {
            error = "";
            try
            {
                UpdateService.EnsureTls12();
                if (onStatus != null) onStatus("در حال دریافت آدرس آخرین نسخه رسمی warp-plus از گیت‌هاب...");

                string archPattern = Environment.Is64BitOperatingSystem ? "windows-amd64.zip" : "windows-386.zip";
                string downloadUrl = null;
                string tagName = "latest";

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(WarpPlusLatestApi);
                req.UserAgent = "Net32/" + AppInfo.Version;
                req.Timeout = 15000;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream()))
                {
                    string json = sr.ReadToEnd();
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(json);
                    if (root != null)
                    {
                        if (root.ContainsKey("tag_name") && root["tag_name"] != null)
                            tagName = root["tag_name"].ToString();

                        if (root.ContainsKey("assets") && root["assets"] is System.Collections.ArrayList)
                        {
                            System.Collections.ArrayList assets = (System.Collections.ArrayList)root["assets"];
                            foreach (object obj in assets)
                            {
                                Dictionary<string, object> a = obj as Dictionary<string, object>;
                                if (a == null) continue;
                                string name = a.ContainsKey("name") && a["name"] != null ? a["name"].ToString() : "";
                                if (name.EndsWith(archPattern, StringComparison.OrdinalIgnoreCase))
                                {
                                    downloadUrl = a.ContainsKey("browser_download_url") && a["browser_download_url"] != null
                                        ? a["browser_download_url"].ToString()
                                        : null;
                                    break;
                                }
                            }
                        }
                    }
                }

                if (string.IsNullOrEmpty(downloadUrl))
                {
                    error = "فایل ویندوزی هسته warp-plus در ریلیز گیت‌هاب پیدا نشد.";
                    return false;
                }

                string zipPath = Path.Combine(CoreDirectory, "warp-plus.zip");
                if (File.Exists(zipPath)) File.Delete(zipPath);

                if (onStatus != null) onStatus("در حال دانلود هسته warp-plus " + tagName + " ...");
                using (WebClient wc = new WebClient())
                {
                    wc.Headers.Add("User-Agent", "Net32/" + AppInfo.Version);
                    wc.DownloadFile(downloadUrl, zipPath);
                }

                if (onStatus != null) onStatus("در حال استخراج فایل اجرایی هسته...");
                StopCore(false);
                if (File.Exists(WarpPlusExePath)) File.Delete(WarpPlusExePath);

                // Extract cleanly using PowerShell (compatible across Win 7/8/10/11)
                string psCmd = string.Format(
                    "Add-Type -AssemblyName System.IO.Compression.FileSystem; " +
                    "[System.IO.Compression.ZipFile]::ExtractToDirectory('{0}', '{1}')",
                    zipPath.Replace("'", "''"),
                    CoreDirectory.Replace("'", "''"));
                CommandResult extRes = CommandRunner.Run("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + psCmd + "\"", 20000);
                if (!File.Exists(WarpPlusExePath))
                {
                    // Fallback: Expand-Archive
                    string psCmd2 = string.Format("Expand-Archive -Path '{0}' -DestinationPath '{1}' -Force",
                        zipPath.Replace("'", "''"), CoreDirectory.Replace("'", "''"));
                    CommandRunner.Run("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + psCmd2 + "\"", 20000);
                }

                try { if (File.Exists(zipPath)) File.Delete(zipPath); } catch { }

                if (!File.Exists(WarpPlusExePath))
                {
                    error = "استخراج warp-plus.exe ناموفق بود: " + extRes.StdErr;
                    return false;
                }

                if (onStatus != null) onStatus("✔ هسته رسمی warp-plus " + tagName + " با موفقیت نصب شد.");
                return true;
            }
            catch (Exception ex)
            {
                error = "خطا در دانلود هسته: " + ex.Message;
                return false;
            }
        }

        public static bool StartWarpPlus(string mode, string psiphonCountry, bool enableScan, bool setSystemProxy, int localPort, Action<string> onLog, out string error)
        {
            error = "";
            if (!IsCoreInstalled)
            {
                error = "هسته warp-plus هنوز دانلود نشده است.";
                return false;
            }

            StopCore(false);

            StringBuilder args = new StringBuilder();
            // Always use -4 (IPv4 endpoints) so broken ISP IPv6 never causes hangs!
            args.Append("-4 --bind 127.0.0.1:" + localPort);
            args.Append(" --cache-dir \"" + CoreDirectory + "\"");
            if (enableScan) args.Append(" --scan");

            if (mode == "gool")
            {
                args.Append(" --gool");
            }
            else if (mode == "psiphon")
            {
                string cc = (!string.IsNullOrEmpty(psiphonCountry) && psiphonCountry != "AUTO") ? psiphonCountry : "AT";
                args.Append(" --cfon --country " + cc);
            }

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = WarpPlusExePath;
                psi.Arguments = args.ToString();
                psi.WorkingDirectory = CoreDirectory;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;

                Process p = new Process();
                p.StartInfo = psi;
                p.EnableRaisingEvents = true;
                p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                {
                    if (!string.IsNullOrEmpty(e.Data) && onLog != null) onLog(e.Data);
                };
                p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                {
                    if (!string.IsNullOrEmpty(e.Data) && onLog != null) onLog(e.Data);
                };

                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();

                lock (_procLock)
                {
                    _coreProcess = p;
                }

                // Wait in background until SOCKS5 port is actually listening before enabling Windows System Proxy!
                if (setSystemProxy)
                {
                    System.Threading.ThreadPool.QueueUserWorkItem(delegate
                    {
                        bool ready = false;
                        for (int i = 0; i < 40; i++)
                        {
                            if (!IsCoreRunning) return;
                            if (SystemInfoService.IsTcpPortOpen("127.0.0.1", localPort, 300))
                            {
                                ready = true;
                                break;
                            }
                            System.Threading.Thread.Sleep(500);
                        }

                        if (!IsCoreRunning) return;
                        if (ready)
                        {
                            string pMsg;
                            // CRITICAL: warp-plus serves SOCKS5, so Windows ProxyServer MUST use "socks=127.0.0.1:port"!
                            SetWindowsSystemProxy(true, "socks=127.0.0.1:" + localPort, true, out pMsg);
                            if (onLog != null)
                            {
                                onLog("✔ تونل متصل شد و پورت SOCKS5 روی 127.0.0.1:" + localPort + " آماده است.");
                                onLog("✔ " + pMsg);
                            }
                        }
                        else if (onLog != null)
                        {
                            onLog("⚠ اتصال به سرور کلودفلر طول کشید؛ لطفاً چند ثانیه دیگر صبر کنید یا حالت Gool / اسکن IP را امتحان کنید.");
                        }
                    });
                }

                return true;
            }
            catch (Exception ex)
            {
                error = "خطا در اجرای هسته (ممکن است نسخه ویندوز قدیمی باشد): " + ex.Message;
                return false;
            }
        }

        public static void StopCore(bool disableProxy)
        {
            lock (_procLock)
            {
                try
                {
                    if (_coreProcess != null && !_coreProcess.HasExited)
                    {
                        _coreProcess.Kill();
                        _coreProcess.WaitForExit(1500);
                    }
                }
                catch { }
                _coreProcess = null;
            }

            if (disableProxy)
            {
                string dummy;
                SetWindowsSystemProxy(false, "", true, out dummy);
            }
        }

        // ============================================================
        // Mode 2: Native Public / Anti-Sanction DNS + System Proxy
        // ============================================================

        public static bool ApplyDnsToAdapter(string adapterName, string primaryDns, string secondaryDns, out string message)
        {
            if (string.IsNullOrWhiteSpace(adapterName))
            {
                message = "کارت شبکه انتخاب نشده است.";
                return false;
            }

            // Use validate=no so netsh applies DNS immediately without hanging or failing validation!
            CommandResult r1 = CommandRunner.Run("netsh", string.Format("interface ipv4 set dnsservers name=\"{0}\" source=static address={1} register=primary validate=no", adapterName, primaryDns));
            if (r1.ExitCode != 0)
            {
                // Fallback syntax for older Windows 7 netsh
                r1 = CommandRunner.Run("netsh", string.Format("interface ipv4 set dns name=\"{0}\" static {1} primary", adapterName, primaryDns));
            }
            if (r1.ExitCode != 0)
            {
                message = "خطا در تنظیم DNS اصلی: " + (string.IsNullOrWhiteSpace(r1.StdErr) ? r1.StdOut : r1.StdErr);
                return false;
            }

            if (!string.IsNullOrWhiteSpace(secondaryDns))
            {
                CommandResult r2 = CommandRunner.Run("netsh", string.Format("interface ipv4 add dnsservers name=\"{0}\" address={1} index=2 validate=no", adapterName, secondaryDns));
                if (r2.ExitCode != 0)
                {
                    CommandRunner.Run("netsh", string.Format("interface ipv4 add dns name=\"{0}\" {1} index=2", adapterName, secondaryDns));
                }
            }

            // Flush DNS cache and verify applied configuration
            CommandRunner.Run("ipconfig", "/flushdns");
            CommandResult verify = CommandRunner.Run("netsh", string.Format("interface ipv4 show dnsservers name=\"{0}\"", adapterName));
            string verifyText = (verify.StdOut ?? "").Trim();

            message = string.Format("DNS کارت شبکه «{0}» به {1} / {2} تغییر یافت و کش DNS پاک شد.\r\nنکته مهم مرورگرها: اگر از Chrome/Edge استفاده می‌کنید و DNS آنتی‌تحریم اثر نکرد، گزینه Use Secure DNS را در تنظیمات مرورگر خاموش کنید تا از DNS ویندوز استفاده کند.\r\n{3}",
                adapterName, primaryDns, secondaryDns, verifyText);
            return true;
        }

        public static bool ResetDnsToDhcp(string adapterName, out string message)
        {
            if (string.IsNullOrWhiteSpace(adapterName))
            {
                message = "کارت شبکه انتخاب نشده است.";
                return false;
            }

            CommandResult r = CommandRunner.Run("netsh", string.Format("interface ipv4 set dns name=\"{0}\" dhcp", adapterName));
            CommandRunner.Run("ipconfig", "/flushdns");
            if (r.ExitCode != 0)
            {
                message = "خطا در بازگردانی DNS به حالت خودکار: " + r.StdOut;
                return false;
            }
            message = string.Format("DNS کارت شبکه «{0}» به حالت خودکار (DHCP) بازگردانده شد.", adapterName);
            return true;
        }

        public static bool SetWindowsSystemProxy(bool enable, string serverHostPort, bool preserveLanBypass, out string message)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings", true))
                {
                    if (key == null)
                    {
                        message = "کلید رجیستری Internet Settings یافت نشد.";
                        return false;
                    }

                    key.SetValue("ProxyEnable", enable ? 1 : 0, RegistryValueKind.DWord);
                    if (enable && !string.IsNullOrWhiteSpace(serverHostPort))
                    {
                        key.SetValue("ProxyServer", serverHostPort.Trim(), RegistryValueKind.String);
                    }
                    if (preserveLanBypass)
                    {
                        key.SetValue("ProxyOverride", DefaultLanBypass, RegistryValueKind.String);
                    }
                }

                InternetSetOption(IntPtr.Zero, INTERNET_OPTION_SETTINGS_CHANGED, IntPtr.Zero, 0);
                InternetSetOption(IntPtr.Zero, INTERNET_OPTION_REFRESH, IntPtr.Zero, 0);

                message = enable
                    ? string.Format("پروکسی سیستم روی {0} فعال شد (با استثنای کامل شبکه محلی LAN Bypass).", serverHostPort)
                    : "پروکسی سیستم غیرفعال شد و اتصال به حالت عادی برگشت.";
                return true;
            }
            catch (Exception ex)
            {
                message = "خطا در تغییر پروکسی سیستم: " + ex.Message;
                return false;
            }
        }

        // ============================================================
        // Mode 3: Detect Active VPN/Hiddify/WARP & Enforce LAN Bypass
        // ============================================================

        public static string InspectActiveVpnAndProxyStatus()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== وضعیت فعلی پروکسی، VPN و تداخل با شبکه محلی ===");

            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings", false))
                {
                    int enabled = key != null && key.GetValue("ProxyEnable") != null ? Convert.ToInt32(key.GetValue("ProxyEnable")) : 0;
                    string server = key != null && key.GetValue("ProxyServer") != null ? key.GetValue("ProxyServer").ToString() : "(خالی)";
                    string ovr = key != null && key.GetValue("ProxyOverride") != null ? key.GetValue("ProxyOverride").ToString() : "(تنظیم نشده)";
                    sb.AppendLine("• پروکسی سیستم ویندوز: " + (enabled == 1 ? "فعال (" + server + ")" : "غیرفعال"));
                    sb.AppendLine("• لیست استثنای شبکه محلی (ProxyOverride): " + ovr);
                    if (enabled == 1 && (string.IsNullOrEmpty(ovr) || !ovr.Contains("192.168")))
                    {
                        sb.AppendLine("  ⚠ هشدار: رنج شبکه محلی (192.168.*) در استثناها نیست و ممکن است اتصال محلی را مختل کند.");
                    }
                }
            }
            catch { }

            string[] knownProcs = new string[] { "Hiddify", "HiddifyCli", "warp-svc", "Cloudflare WARP", "warp-plus", "v2rayN", "sing-box", "xray", "psiphon3" };
            List<string> running = new List<string>();
            foreach (string name in knownProcs)
            {
                try
                {
                    if (Process.GetProcessesByName(name).Length > 0)
                        running.Add(name);
                }
                catch { }
            }

            sb.AppendLine("• کلاینت‌های فعال شناسایی‌شده: " + (running.Count > 0 ? string.Join(" ، ", running.ToArray()) : "هیچ کلاینت VPN فعالی در حال اجرا نیست"));
            sb.AppendLine("• پورت پیش‌فرض Hiddify (12334): " + (SystemInfoService.IsTcpPortOpen("127.0.0.1", 12334, 300) ? "باز و فعال ✔" : "بسته"));
            sb.AppendLine("• پورت هسته Net32 WARP/Psiphon (8086): " + (SystemInfoService.IsTcpPortOpen("127.0.0.1", 8086, 300) ? "باز و فعال ✔" : "بسته"));
            return sb.ToString();
        }

        public static string ApplyLanBypassForVpns()
        {
            StringBuilder sb = new StringBuilder();

            // 1. Ensure Windows ProxyOverride always bypasses private LAN subnets
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings", true))
                {
                    if (key != null)
                    {
                        key.SetValue("ProxyOverride", DefaultLanBypass, RegistryValueKind.String);
                    }
                }
                InternetSetOption(IntPtr.Zero, INTERNET_OPTION_SETTINGS_CHANGED, IntPtr.Zero, 0);
                InternetSetOption(IntPtr.Zero, INTERNET_OPTION_REFRESH, IntPtr.Zero, 0);
                sb.AppendLine("✔ استثنای کامل رنج‌های محلی (192.168.*، 10.*، 172.16.* و <local>) روی پروکسی ویندوز اعمال شد.");
            }
            catch (Exception ex)
            {
                sb.AppendLine("⚠ تنظیم ProxyOverride: " + ex.Message);
            }

            // 2. Ensure WinHTTP proxy also bypasses local addresses
            CommandRunner.Run("netsh", "winhttp reset proxy");
            sb.AppendLine("✔ کش پروکسی WinHTTP ریست شد تا سرویس‌های ویندوز و SMB مستقیم از شبکه محلی عبور کنند.");

            // 3. Ensure local network firewall & discovery remain open even when VPN adapter is present
            CommandRunner.Run("ipconfig", "/flushdns");
            CommandRunner.Run("nbtstat", "-R");
            sb.AppendLine("✔ کش DNS و NetBIOS تازه‌سازی شد. اکنون می‌توانید همزمان با VPN/WARP/Hiddify از اشتراک فایل شبکه محلی استفاده کنید.");
            return sb.ToString();
        }
    }
}
