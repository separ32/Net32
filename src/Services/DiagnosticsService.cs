using System;
using System.Collections.Generic;
using System.ServiceProcess;
using Microsoft.Win32;
using Net32.Models;

namespace Net32.Services
{
    public static class DiagnosticsService
    {
        public static List<CheckItem> RunChecklist(AppConfig config)
        {
            ScenarioType scenario = config != null ? config.Scenario : ScenarioType.FileSharingOnly;
            string preferredWorkgroup = config != null ? config.PreferredWorkgroup : "WORKGROUP";
            ConnectionTopology topology = config != null ? config.Topology : ConnectionTopology.LanAndWifi;
            IpModePreference ipMode = config != null ? config.IpMode : IpModePreference.AutoDhcp;
            bool preferPrivate = config == null || config.PreferPrivateProfile;

            List<CheckItem> items = new List<CheckItem>();
            bool isWin7 = SystemInfoService.IsWindows7();

            // 1. Network Profile Private (only required if user prefers Private)
            if (preferPrivate)
            {
                items.Add(CheckNetworkProfilePrivate());
            }

            // 2. ICMP Ping Firewall Rule
            items.Add(CheckFirewallPing());

            // 3. Net32 Peer Firewall Rules (43232-43234)
            items.Add(CheckFirewallNet32Ports());

            // 4. SMB & File Sharing Firewall
            items.Add(CheckFirewallFileSharing());

            // 5. Core Network Discovery & SMB Services
            items.Add(CheckCoreServices());

            // 6. SMBv2 Enabled (Crucial for Win7 <-> Win10/11)
            items.Add(CheckSmb2Enabled());

            // 7. Insecure Guest Auth & Win11 24H2 SMB Signing (Crucial on Win10/11 to access Win7 shares!)
            if (!isWin7)
            {
                items.Add(CheckInsecureGuestAuth());
                items.Add(CheckSmbSigningWin11());
            }

            // 8. NTLM / LAN Manager Compatibility (Win7 <-> Win10/11 auth)
            items.Add(CheckLmCompatibility());

            // 9. Password Protected Sharing / Guest Access Friendly Mode
            items.Add(CheckGuestShareFriendly());

            // 10. NetBIOS over TCP/IP
            items.Add(CheckNetBiosEnabled());

            // 11. Workgroup Match
            items.Add(CheckWorkgroup(preferredWorkgroup));

            // 12. IP Mode check (Auto DHCP vs Static IP Range)
            items.Add(CheckIpModeMatch(ipMode, config != null ? config.PreferredIpPrefix : "192.168.137"));

            // 12b. Physical Layer Link Speed & Cable / RJ45 Pinout Health Check
            items.Add(CheckPhysicalLinkAndCable());

            // 13. Wireless / LAN+Wi-Fi specific check
            if (topology == ConnectionTopology.LanAndWifi || topology == ConnectionTopology.WifiToWifi)
            {
                items.Add(CheckWirelessServiceAndTopology(topology));
            }

            // 14. Scenario-specific checks
            if (scenario == ScenarioType.Server)
            {
                items.Add(CheckIcsService());
                items.Add(CheckInternetConnectivityItem("اینترنت سیستم سرور", "برای اشتراک‌گذاری اینترنت، این سیستم باید خودش به اینترنت متصل باشد."));
            }
            else if (scenario == ScenarioType.Client)
            {
                items.Add(CheckInternetConnectivityItem("وضعیت اینترنت کلاینت", "بررسی دسترسی فعلی این سیستم به اینترنت از طریق سرور یا مودم."));
            }

            return items;
        }

        public static List<CheckItem> RunChecklist(ScenarioType scenario, string preferredWorkgroup)
        {
            AppConfig tmp = new AppConfig();
            tmp.Scenario = scenario;
            tmp.PreferredWorkgroup = preferredWorkgroup;
            return RunChecklist(tmp);
        }

        public static bool FixCheckItem(string itemId, string preferredWorkgroup, out string message)
        {
            AppConfig tmp = new AppConfig();
            tmp.PreferredWorkgroup = preferredWorkgroup;
            return FixCheckItem(itemId, tmp, out message);
        }

        public static bool FixCheckItem(string itemId, AppConfig config, out string message)
        {
            string preferredWorkgroup = config != null ? config.PreferredWorkgroup : "WORKGROUP";
            message = "";
            try
            {
                switch (itemId)
                {
                    case "net_profile":
                        return FixNetworkProfilePrivate(out message);
                    case "fw_ping":
                        return FixFirewallPing(out message);
                    case "fw_net32":
                        return FixFirewallNet32Ports(out message);
                    case "fw_smb":
                        return FixFirewallFileSharing(out message);
                    case "core_services":
                        return FixCoreServices(out message);
                    case "smb2":
                        return FixSmb2Enabled(out message);
                    case "guest_auth":
                        return FixInsecureGuestAuth(out message);
                    case "smb_signing":
                        return FixSmbSigningWin11(out message);
                    case "lm_compat":
                        return FixLmCompatibility(out message);
                    case "guest_share":
                        return FixGuestShareFriendly(out message);
                    case "netbios":
                        return FixNetBiosEnabled(out message);
                    case "workgroup":
                        return NetworkConfigService.SetWorkgroup(
                            string.IsNullOrEmpty(preferredWorkgroup) ? "WORKGROUP" : preferredWorkgroup,
                            out message);
                    case "ip_mode_check":
                        return FixIpModeMatch(config, null, out message);
                    case "ics_service":
                        bool ok = EnsureServiceRunning("SharedAccess");
                        message = ok ? "سرویس SharedAccess (ICS) با موفقیت فعال شد." : "خطا در راه‌اندازی سرویس SharedAccess.";
                        return ok;
                    case "wlan_service":
                        bool wok = EnsureServiceRunning("WlanSvc");
                        message = wok ? "سرویس وایرلس ویندوز (WLAN AutoConfig) فعال شد." : "کارت یا سرویس وایرلس در این سیستم یافت نشد.";
                        return wok;
                    default:
                        message = "این مورد نیاز به بررسی دستی دارد یا قابل اصلاح خودکار نیست.";
                        return false;
                }
            }
            catch (Exception ex)
            {
                message = "خطا در رفع مشکل: " + ex.Message;
                CommandRunner.Log("FixCheckItem " + itemId + " error: " + ex.ToString());
                return false;
            }
        }

        // --- Individual Checks ---

        private static CheckItem CheckNetworkProfilePrivate()
        {
            CheckItem item = new CheckItem();
            item.Id = "net_profile";
            item.Category = "شبکه پایه";
            item.Title = "پروفایل شبکه روی حالت خصوصی (Private)";
            item.Description = "اگر شبکه روی Public باشد، ویندوز دسترسی فایل و شناسایی شبکه را مسدود می‌کند.";
            item.HelpTip = "در ویندوز 7 تا 11، شبکه‌های خانگی و اداری باید حتماً روی Private (یا Home/Work) باشند.";

            try
            {
                int publicCount = 0;
                int privateCount = 0;
                using (RegistryKey profilesKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\NetworkList\Profiles"))
                {
                    if (profilesKey != null)
                    {
                        foreach (string subName in profilesKey.GetSubKeyNames())
                        {
                            using (RegistryKey sub = profilesKey.OpenSubKey(subName))
                            {
                                if (sub == null) continue;
                                object catObj = sub.GetValue("Category");
                                if (catObj != null)
                                {
                                    int cat = Convert.ToInt32(catObj);
                                    if (cat == 0) publicCount++;
                                    else if (cat == 1 || cat == 2) privateCount++;
                                }
                            }
                        }
                    }
                }

                if (publicCount == 0 && privateCount > 0)
                {
                    item.Status = CheckStatus.Ok;
                    item.StatusDetail = "پروفایل‌های شبکه روی حالت خصوصی/دامنه تنظیم هستند.";
                }
                else
                {
                    item.Status = CheckStatus.Warning;
                    item.StatusDetail = string.Format("{0} پروفایل روی حالت عمومی (Public) قرار دارد.", publicCount);
                }
            }
            catch (Exception ex)
            {
                item.Status = CheckStatus.Warning;
                item.StatusDetail = "خطا در خواندن پروفایل شبکه: " + ex.Message;
            }
            return item;
        }

        private static bool FixNetworkProfilePrivate(out string message)
        {
            int changed = 0;
            using (RegistryKey profilesKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\NetworkList\Profiles", true))
            {
                if (profilesKey != null)
                {
                    foreach (string subName in profilesKey.GetSubKeyNames())
                    {
                        using (RegistryKey sub = profilesKey.OpenSubKey(subName, true))
                        {
                            if (sub == null) continue;
                            object catObj = sub.GetValue("Category");
                            if (catObj != null && Convert.ToInt32(catObj) == 0)
                            {
                                sub.SetValue("Category", 1, RegistryValueKind.DWord);
                                changed++;
                            }
                        }
                    }
                }
            }

            // Also try PowerShell on Win8/10/11 for immediate runtime effect without reconnect
            if (!SystemInfoService.IsWindows7())
            {
                CommandRunner.Run("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"Get-NetConnectionProfile | Where-Object {$_.NetworkCategory -eq 'Public'} | Set-NetConnectionProfile -NetworkCategory Private\"");
            }

            message = changed > 0
                ? string.Format("{0} پروفایل شبکه به حالت خصوصی (Private) تغییر یافت.", changed)
                : "پروفایل‌های شبکه بررسی و روی حالت خصوصی تنظیم شدند.";
            return true;
        }

        private static CheckItem CheckFirewallPing()
        {
            CheckItem item = new CheckItem();
            item.Id = "fw_ping";
            item.Category = "فایروال";
            item.Title = "مجوز پاسخ به پینگ (ICMP Echo Request)";
            item.Description = "به سیستم‌های دیگر اجازه می‌دهد این کامپیوتر را پینگ کنند و از سلامت اتصال مطمئن شوند.";
            item.HelpTip = "اگر پینگ Request Timed Out می‌دهد ولی کابل وصل است، تقریباً همیشه مشکل از همین قانون فایروال است.";

            CommandResult res = CommandRunner.Run("netsh", "advfirewall firewall show rule name=\"Net32_Allow_ICMP_Ping\"");
            if (res.Success && res.StdOut.IndexOf("Net32_Allow_ICMP_Ping", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                item.Status = CheckStatus.Ok;
                item.StatusDetail = "قانون مجوز پینگ (Net32) فعال است.";
            }
            else
            {
                item.Status = CheckStatus.Warning;
                item.StatusDetail = "قانون صریح پینگ در فایروال ثبت نشده است (ممکن است پینگ مسدود باشد).";
            }
            return item;
        }

        private static bool FixFirewallPing(out string message)
        {
            CommandRunner.Run("netsh", "advfirewall firewall delete rule name=\"Net32_Allow_ICMP_Ping\"");
            CommandResult r = CommandRunner.Run("netsh", "advfirewall firewall add rule name=\"Net32_Allow_ICMP_Ping\" protocol=icmpv4:8,any dir=in action=allow profile=any");
            message = r.Success ? "مجوز پاسخ به پینگ (ICMPv4) در فایروال ویندوز فعال شد." : "خطا در افزودن قانون فایروال: " + r.StdErr;
            return r.Success;
        }

        private static CheckItem CheckFirewallNet32Ports()
        {
            CheckItem item = new CheckItem();
            item.Id = "fw_net32";
            item.Category = "ارتباط Net32";
            item.Title = "پورت‌های ارتباطی نرم‌افزار Net32 در فایروال";
            item.Description = "باز کردن پورت‌های 43232 تا 43234 برای شناسایی خودکار، تست و ارسال مستقیم فایل بین دو Net32.";
            item.HelpTip = "برای اینکه دو نسخه Net32 روی دو سیستم همدیگر را پیدا کنند، این مورد باید فعال باشد.";

            CommandResult res = CommandRunner.Run("netsh", "advfirewall firewall show rule name=\"Net32_Peer_TCP\"");
            if (res.Success && res.StdOut.IndexOf("Net32_Peer_TCP", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                item.Status = CheckStatus.Ok;
                item.StatusDetail = "پورت‌های ارتباطی Net32 در فایروال باز هستند.";
            }
            else
            {
                item.Status = CheckStatus.Warning;
                item.StatusDetail = "پورت‌های Net32 هنوز در فایروال ثبت نشده‌اند.";
            }
            return item;
        }

        public static bool FixFirewallNet32Ports(out string message)
        {
            CommandRunner.Run("netsh", "advfirewall firewall delete rule name=\"Net32_Peer_UDP\"");
            CommandRunner.Run("netsh", "advfirewall firewall delete rule name=\"Net32_Peer_TCP\"");

            CommandResult r1 = CommandRunner.Run("netsh", "advfirewall firewall add rule name=\"Net32_Peer_UDP\" dir=in action=allow protocol=UDP localport=43232 profile=any");
            CommandResult r2 = CommandRunner.Run("netsh", "advfirewall firewall add rule name=\"Net32_Peer_TCP\" dir=in action=allow protocol=TCP localport=43233,43234 profile=any");

            bool ok = r1.Success && r2.Success;
            message = ok ? "پورت‌های ارتباطی Net32 در فایروال ویندوز باز شدند." : "خطا در باز کردن پورت‌های Net32.";
            return ok;
        }

        private static CheckItem CheckFirewallFileSharing()
        {
            CheckItem item = new CheckItem();
            item.Id = "fw_smb";
            item.Category = "اشتراک فایل";
            item.Title = "مجوز اشتراک فایل و شناسایی شبکه (پورت 445/SMB)";
            item.Description = "باز کردن پورت‌های SMB و NetBIOS در فایروال برای دسترسی به پوشه‌های اشتراکی.";
            item.HelpTip = "بدون باز بودن پورت 445، خطای Network Path Not Found (0x80070035) رخ می‌دهد.";

            CommandResult res = CommandRunner.Run("netsh", "advfirewall firewall show rule name=\"Net32_Allow_SMB_445\"");
            if (res.Success && res.StdOut.IndexOf("Net32_Allow_SMB_445", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                item.Status = CheckStatus.Ok;
                item.StatusDetail = "پورت‌های اشتراک فایل SMB در فایروال مجاز هستند.";
            }
            else
            {
                item.Status = CheckStatus.Warning;
                item.StatusDetail = "قانون صریح SMB (پورت 445 و 139) توسط Net32 فعال نشده است.";
            }
            return item;
        }

        private static bool FixFirewallFileSharing(out string message)
        {
            CommandRunner.Run("netsh", "advfirewall firewall set rule group=\"File and Printer Sharing\" new enable=Yes");
            CommandRunner.Run("netsh", "advfirewall firewall set rule group=\"Network Discovery\" new enable=Yes");

            CommandRunner.Run("netsh", "advfirewall firewall delete rule name=\"Net32_Allow_SMB_445\"");
            CommandRunner.Run("netsh", "advfirewall firewall delete rule name=\"Net32_Allow_NetBIOS_UDP\"");

            CommandResult r1 = CommandRunner.Run("netsh", "advfirewall firewall add rule name=\"Net32_Allow_SMB_445\" dir=in action=allow protocol=TCP localport=139,445 profile=any");
            CommandResult r2 = CommandRunner.Run("netsh", "advfirewall firewall add rule name=\"Net32_Allow_NetBIOS_UDP\" dir=in action=allow protocol=UDP localport=137,138 profile=any");

            bool ok = r1.Success && r2.Success;
            message = ok ? "فایروال برای اشتراک فایل (SMB 445) و شناسایی شبکه باز شد." : "خطا در تنظیم فایروال اشتراک فایل.";
            return ok;
        }

        private static CheckItem CheckCoreServices()
        {
            CheckItem item = new CheckItem();
            item.Id = "core_services";
            item.Category = "سرویس‌های ویندوز";
            item.Title = "سرویس‌های حیاتی اشتراک فایل و شناسایی شبکه";
            item.Description = "بررسی فعال بودن سرویس‌های LanmanServer، LanmanWorkstation، fdPHost، FDResPub و SSDPSRV.";
            item.HelpTip = "در ویندوز 10 و 11 سرویس‌های Function Discovery اغلب خاموش هستند و باعث می‌شوند سیستم در Network دیده نشود.";

            string[] required = new string[] { "LanmanServer", "LanmanWorkstation", "fdPHost", "FDResPub", "SSDPSRV", "upnphost" };
            List<string> stopped = new List<string>();

            foreach (string name in required)
            {
                try
                {
                    using (ServiceController sc = new ServiceController(name))
                    {
                        if (sc.Status != ServiceControllerStatus.Running)
                            stopped.Add(name);
                    }
                }
                catch
                {
                    // Service might not exist on some stripped editions
                }
            }

            if (stopped.Count == 0)
            {
                item.Status = CheckStatus.Ok;
                item.StatusDetail = "تمام سرویس‌های حیاتی شبکه در حال اجرا هستند.";
            }
            else
            {
                item.Status = CheckStatus.Error;
                item.StatusDetail = "سرویس‌های متوقف‌شده: " + string.Join("، ", stopped.ToArray());
            }
            return item;
        }

        private static bool FixCoreServices(out string message)
        {
            string[] required = new string[] { "LanmanServer", "LanmanWorkstation", "fdPHost", "FDResPub", "SSDPSRV", "upnphost" };
            List<string> failed = new List<string>();
            foreach (string svc in required)
            {
                if (!EnsureServiceRunning(svc))
                    failed.Add(svc);
            }

            if (failed.Count == 0)
            {
                message = "تمام سرویس‌های شبکه روی حالت Automatic قرار گرفتند و اجرا شدند.";
                return true;
            }
            message = "برخی سرویس‌ها اجرا شدند، موارد ناموفق: " + string.Join(", ", failed.ToArray());
            return false;
        }

        public static bool EnsureServiceRunning(string serviceName)
        {
            try
            {
                CommandRunner.Run("sc", string.Format("config \"{0}\" start= auto", serviceName));
                using (ServiceController sc = new ServiceController(serviceName))
                {
                    if (sc.Status != ServiceControllerStatus.Running && sc.Status != ServiceControllerStatus.StartPending)
                    {
                        sc.Start();
                    }
                    sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(8));
                    return sc.Status == ServiceControllerStatus.Running;
                }
            }
            catch
            {
                return false;
            }
        }

        private static CheckItem CheckSmb2Enabled()
        {
            CheckItem item = new CheckItem();
            item.Id = "smb2";
            item.Category = "سازگاری ویندوز 7 و 10/11";
            item.Title = "فعال بودن پروتکل SMBv2 (کلید ارتباط ویندوز 7 با 10/11)";
            item.Description = "ویندوز 7 از SMBv2 پشتیبانی می‌کند. فعال بودن آن باعث ارتباط سریع و ایمن با ویندوز 10/11 بدون نیاز به SMBv1 می‌شود.";
            item.HelpTip = "بسیاری از مشکلات انتقال فایل بین ویندوز 7 و 11 به دلیل غیرفعال بودن SMB2 در رجیستری است.";

            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters"))
                {
                    object val = key != null ? key.GetValue("SMB2") : null;
                    if (val == null || Convert.ToInt32(val) != 0)
                    {
                        item.Status = CheckStatus.Ok;
                        item.StatusDetail = "پروتکل SMBv2 فعال است.";
                    }
                    else
                    {
                        item.Status = CheckStatus.Error;
                        item.StatusDetail = "پروتکل SMBv2 در رجیستری غیرفعال (0) شده است!";
                    }
                }
            }
            catch
            {
                item.Status = CheckStatus.Warning;
                item.StatusDetail = "وضعیت SMBv2 قابل خواندن نبود.";
            }
            return item;
        }

        private static bool FixSmb2Enabled(out string message)
        {
            using (RegistryKey key = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters"))
            {
                key.SetValue("SMB2", 1, RegistryValueKind.DWord);
            }
            message = "پروتکل SMBv2 فعال شد (برای اعمال در صورت نیاز سیستم را ریستارت کنید).";
            return true;
        }

        private static CheckItem CheckInsecureGuestAuth()
        {
            CheckItem item = new CheckItem();
            item.Id = "guest_auth";
            item.Category = "سازگاری ویندوز 7 و 10/11";
            item.Title = "اجازه ورود مهمان در ویندوز 10/11 (AllowInsecureGuestAuth)";
            item.Description = "ویندوز 10 و 11 به صورت پیش‌فرض اجازه اتصال به پوشه‌های بدون رمز ویندوز 7 را نمی‌دهند.";
            item.HelpTip = "رفع خطای معروف: You can't access this shared folder because your organization's security policies block unauthenticated guest access.";

            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters"))
                {
                    object val = key != null ? key.GetValue("AllowInsecureGuestAuth") : null;
                    if (val != null && Convert.ToInt32(val) == 1)
                    {
                        item.Status = CheckStatus.Ok;
                        item.StatusDetail = "AllowInsecureGuestAuth فعال (1) است.";
                    }
                    else
                    {
                        item.Status = CheckStatus.Error;
                        item.StatusDetail = "غیرفعال است! اتصال به پوشه‌های اشتراکی ویندوز 7 ممکن است مسدود شود.";
                    }
                }
            }
            catch
            {
                item.Status = CheckStatus.Warning;
                item.StatusDetail = "قابل بررسی نبود.";
            }
            return item;
        }

        private static bool FixInsecureGuestAuth(out string message)
        {
            using (RegistryKey key = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters"))
            {
                key.SetValue("AllowInsecureGuestAuth", 1, RegistryValueKind.DWord);
                key.SetValue("RequireSecuritySignature", 0, RegistryValueKind.DWord);
                key.SetValue("DirectoryCacheLifetime", 0, RegistryValueKind.DWord);
                key.SetValue("FileNotFoundCacheLifetime", 0, RegistryValueKind.DWord);
                key.SetValue("FileInfoCacheLifetime", 0, RegistryValueKind.DWord);
            }
            ShareService.EnsureInstantShareVisibility();
            if (!SystemInfoService.IsWindows7())
            {
                CommandRunner.Run("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"Set-SmbClientConfiguration -EnableInsecureGuestLogons $true -RequireSecuritySignature $false -Force\"");
            }
            CommandRunner.Run("net", "use * /delete /y");
            CommandRunner.EmitTerminalLine("✔ AllowInsecureGuestAuth=1 & RequireSecuritySignature=0 به صورت زنده اعمال شد.");
            message = "گزینه AllowInsecureGuestAuth و SMB Client به صورت زنده فعال شد (بدون نیاز به ریستارت).";
            return true;
        }

        private static CheckItem CheckSmbSigningWin11()
        {
            CheckItem item = new CheckItem();
            item.Id = "smb_signing";
            item.Category = "سازگاری ویندوز 11 (24H2) و 7";
            item.Title = "تنظیم امضای دیجیتال SMB (رفع خطای معروف ویندوز 11 24H2)";
            item.Description = "در ویندوز 11 نسخه 24H2 الزام SMB Signing باعث خطای رمز عبور اشتباه یا 0x80070035 هنگام اتصال به ویندوز 7/10 می‌شود.";
            item.HelpTip = "تنظیم RequireSecuritySignature = 0 در LanmanWorkstation و LanmanServer این باگ معروف فروم مایکروسافت را برطرف می‌کند.";

            try
            {
                int wReq = 0, sReq = 0;
                using (RegistryKey wk = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters"))
                {
                    if (wk != null && wk.GetValue("RequireSecuritySignature") != null)
                        wReq = Convert.ToInt32(wk.GetValue("RequireSecuritySignature"));
                }
                using (RegistryKey sk = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters"))
                {
                    if (sk != null && sk.GetValue("RequireSecuritySignature") != null)
                        sReq = Convert.ToInt32(sk.GetValue("RequireSecuritySignature"));
                }

                if (wReq == 0 && sReq == 0)
                {
                    item.Status = CheckStatus.Ok;
                    item.StatusDetail = "الزام اجباری SMB Signing غیرفعال است (سازگار با ویندوز 7/10).";
                }
                else
                {
                    item.Status = CheckStatus.Error;
                    item.StatusDetail = "SMB Signing اجباری روشن است! (باعث خطای دسترسی در ویندوز 11 24H2 می‌شود)";
                }
            }
            catch
            {
                item.Status = CheckStatus.Warning;
                item.StatusDetail = "وضعیت SMB Signing قابل خواندن نبود.";
            }
            return item;
        }

        private static bool FixSmbSigningWin11(out string message)
        {
            using (RegistryKey wk = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters"))
            {
                wk.SetValue("RequireSecuritySignature", 0, RegistryValueKind.DWord);
                wk.SetValue("EnableSecuritySignature", 1, RegistryValueKind.DWord);
            }
            using (RegistryKey sk = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters"))
            {
                sk.SetValue("RequireSecuritySignature", 0, RegistryValueKind.DWord);
                sk.SetValue("EnableSecuritySignature", 1, RegistryValueKind.DWord);
            }
            if (!SystemInfoService.IsWindows7())
            {
                CommandRunner.Run("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"Set-SmbClientConfiguration -RequireSecuritySignature $false -Force; Set-SmbServerConfiguration -RequireSecuritySignature $false -Force\"");
            }
            CommandRunner.EmitTerminalLine("✔ SMB Signing (Win11 24H2/25H2 fix) روی Client و Server به صورت زنده اعمال شد.");
            message = "تنظیمات SMB Signing برای سازگاری ویندوز 11 (24H2/25H2) با موفقیت و به صورت زنده اعمال شد.";
            return true;
        }

        private static CheckItem CheckLmCompatibility()
        {
            CheckItem item = new CheckItem();
            item.Id = "lm_compat";
            item.Category = "سازگاری ویندوز 7 و 10/11";
            item.Title = "سطح احراز هویت شبکه (NTLMv2 / LMCompatibilityLevel)";
            item.Description = "هماهنگ‌سازی روش احراز هویت بین ویندوز 7 و ویندوز 10/11 برای جلوگیری از خطای نام کاربری/رمز عبور.";
            item.HelpTip = "تنظیم سطح 3 باعث می‌شود ویندوز 7 و 10/11 هر دو از NTLMv2 مشترک استفاده کنند.";

            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Lsa"))
                {
                    object val = key != null ? key.GetValue("LmCompatibilityLevel") : null;
                    if (val != null && Convert.ToInt32(val) >= 3)
                    {
                        item.Status = CheckStatus.Ok;
                        item.StatusDetail = "سطح احراز هویت سازگار است (مقدار: " + val + ").";
                    }
                    else
                    {
                        item.Status = CheckStatus.Warning;
                        item.StatusDetail = "تنظیم نشده است (توصیه می‌شود روی مقدار 3 تنظیم شود).";
                    }
                }
            }
            catch
            {
                item.Status = CheckStatus.Warning;
                item.StatusDetail = "قابل بررسی نبود.";
            }
            return item;
        }

        private static bool FixLmCompatibility(out string message)
        {
            using (RegistryKey key = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Control\Lsa"))
            {
                key.SetValue("LmCompatibilityLevel", 3, RegistryValueKind.DWord);
            }
            message = "سطح احراز هویت شبکه (LmCompatibilityLevel) روی 3 (NTLMv2) تنظیم شد.";
            return true;
        }

        private static bool IsGuestAccountEnabled()
        {
            try
            {
                using (System.Management.ManagementObjectSearcher s = new System.Management.ManagementObjectSearcher(
                    "SELECT Disabled FROM Win32_UserAccount WHERE LocalAccount = True AND SID LIKE '%-501'"))
                {
                    foreach (System.Management.ManagementObject obj in s.Get())
                    {
                        return !Convert.ToBoolean(obj["Disabled"]);
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private static CheckItem CheckGuestShareFriendly()
        {
            CheckItem item = new CheckItem();
            item.Id = "guest_share";
            item.Category = "اشتراک فایل (اختیاری)";
            item.Title = "حالت اشتراک عمومی بدون رمز (Guest — اختیاری)";
            item.Description = "فقط اگر می‌خواهید سیستم‌های شبکه بدون وارد کردن رمز به پوشه‌های اشتراکی دسترسی داشته باشند این گزینه را فعال کنید.";
            item.HelpTip = "در حالت پیش‌فرض (امن)، Guest خاموش است و اتصال با نام کاربری و رمز اصلی ویندوز انجام می‌شود. برای دسترسی عمومی بدون رمز، می‌توانید این مورد را فعال کنید.";
            item.IsRecommended = false;

            try
            {
                bool guestActive = IsGuestAccountEnabled();
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Lsa"))
                {
                    int ea = key != null && key.GetValue("everyoneincludesanonymous") != null ? Convert.ToInt32(key.GetValue("everyoneincludesanonymous")) : 0;
                    int ra = key != null && key.GetValue("restrictanonymous") != null ? Convert.ToInt32(key.GetValue("restrictanonymous")) : 1;
                    int bp = key != null && key.GetValue("LimitBlankPasswordUse") != null ? Convert.ToInt32(key.GetValue("LimitBlankPasswordUse")) : 1;

                    if (guestActive && ea == 1 && ra == 0 && bp == 0)
                    {
                        item.Status = CheckStatus.Ok;
                        item.StatusDetail = "حالت عمومی بدون رمز (Guest) فعال است.";
                    }
                    else
                    {
                        item.Status = CheckStatus.Ok;
                        item.StatusDetail = "حالت امن فعال است (Guest خاموش — اتصال با یوزر و رمز اصلی ویندوز).";
                    }
                }
            }
            catch
            {
                item.Status = CheckStatus.Warning;
                item.StatusDetail = "قابل بررسی نبود.";
            }
            return item;
        }

        private static bool FixGuestShareFriendly(out string message)
        {
            // 1. Enable built-in Guest account (SID -501, language-independent via WMI + net user)
            try
            {
                string guestName = "Guest";
                using (System.Management.ManagementObjectSearcher s = new System.Management.ManagementObjectSearcher(
                    "SELECT Name FROM Win32_UserAccount WHERE LocalAccount = True AND SID LIKE '%-501'"))
                {
                    foreach (System.Management.ManagementObject obj in s.Get())
                    {
                        guestName = Convert.ToString(obj["Name"]);
                        break;
                    }
                }
                CommandRunner.Run("net", string.Format("user \"{0}\" /active:yes", guestName));
                CommandRunner.Run("net", string.Format("user \"{0}\" \"\"", guestName));
            }
            catch { }

            // 2. Remove Guest from SeDenyNetworkLogonRight via secedit (fixes Win11 "The username or password is incorrect"!)
            try
            {
                string infPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "net32_sec_export.inf");
                string newInfPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "net32_sec_apply.inf");
                string dbPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "net32_sec.sdb");
                if (System.IO.File.Exists(infPath)) System.IO.File.Delete(infPath);

                CommandRunner.Run("secedit", string.Format("/export /cfg \"{0}\" /areas USER_RIGHTS", infPath), 15000);
                if (System.IO.File.Exists(infPath))
                {
                    string[] lines = System.IO.File.ReadAllLines(infPath);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        if (lines[i].TrimStart().StartsWith("SeDenyNetworkLogonRight", StringComparison.OrdinalIgnoreCase))
                        {
                            int eq = lines[i].IndexOf('=');
                            if (eq > 0)
                            {
                                string rhs = lines[i].Substring(eq + 1);
                                string[] sids = rhs.Split(',');
                                List<string> kept = new List<string>();
                                foreach (string raw in sids)
                                {
                                    string t = raw.Trim();
                                    if (string.IsNullOrEmpty(t)) continue;
                                    if (t.Equals("Guest", StringComparison.OrdinalIgnoreCase) ||
                                        t.Equals("*S-1-5-32-546", StringComparison.OrdinalIgnoreCase) ||
                                        t.EndsWith("-501"))
                                        continue;
                                    kept.Add(t);
                                }
                                lines[i] = "SeDenyNetworkLogonRight = " + string.Join(",", kept.ToArray());
                            }
                        }
                    }
                    System.IO.File.WriteAllLines(newInfPath, lines, System.Text.Encoding.Unicode);
                    CommandRunner.Run("secedit", string.Format("/configure /db \"{0}\" /cfg \"{1}\" /areas USER_RIGHTS /quiet", dbPath, newInfPath), 15000);
                    try { System.IO.File.Delete(infPath); System.IO.File.Delete(newInfPath); System.IO.File.Delete(dbPath); } catch { }
                }
            }
            catch { }

            // 3. Apply LSA & LanmanServer guest-friendly keys
            using (RegistryKey key = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Control\Lsa"))
            {
                key.SetValue("everyoneincludesanonymous", 1, RegistryValueKind.DWord);
                key.SetValue("restrictanonymous", 0, RegistryValueKind.DWord);
                key.SetValue("LimitBlankPasswordUse", 0, RegistryValueKind.DWord);
                key.SetValue("forceguest", 0, RegistryValueKind.DWord);
            }
            using (RegistryKey srv = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters"))
            {
                srv.SetValue("restrictnullsessaccess", 0, RegistryValueKind.DWord);
            }

            // 4. Clear cached SMB sessions & reload LanmanServer so change takes effect immediately!
            CommandRunner.Run("net", "use * /delete /y");
            CommandRunner.Run("net", "stop LanmanServer /y");
            EnsureServiceRunning("LanmanServer");

            message = "اشتراک‌گذاری عمومی بدون رمز عبور (Guest) فعال شد. برای بازگشت به حالت امن، در تب اشتراک پوشه روی «بستن Guest» کلیک کنید.";
            return true;
        }

        public static bool DisableGuestShare(out string message)
        {
            try
            {
                string guestName = "Guest";
                using (System.Management.ManagementObjectSearcher s = new System.Management.ManagementObjectSearcher(
                    "SELECT Name FROM Win32_UserAccount WHERE LocalAccount = True AND SID LIKE '%-501'"))
                {
                    foreach (System.Management.ManagementObject obj in s.Get())
                    {
                        guestName = Convert.ToString(obj["Name"]);
                        break;
                    }
                }
                CommandRunner.Run("net", string.Format("user \"{0}\" /active:no", guestName));
            }
            catch { }

            using (RegistryKey key = Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Control\Lsa"))
            {
                key.SetValue("everyoneincludesanonymous", 0, RegistryValueKind.DWord);
                key.SetValue("restrictanonymous", 1, RegistryValueKind.DWord);
            }
            CommandRunner.Run("net", "use * /delete /y");
            CommandRunner.Run("net", "stop LanmanServer /y");
            EnsureServiceRunning("LanmanServer");

            message = "حساب Guest غیرفعال شد و سیستم به حالت امن (اتصال فقط با یوزر و رمز ویندوز) بازگشت.";
            return true;
        }

        private static CheckItem CheckNetBiosEnabled()
        {
            CheckItem item = new CheckItem();
            item.Id = "netbios";
            item.Category = "سازگاری ویندوز 7 و 10/11";
            item.Title = "فعال بودن NetBIOS over TCP/IP";
            item.Description = "کمک می‌کند نام کامپیوترها (به‌ویژه ویندوز 7) در شبکه محلی به‌درستی شناسایی شوند.";
            item.HelpTip = "در صورت غیرفعال بودن، فقط با آی‌پی می‌توان متصل شد و نام سیستم در Network نمایش داده نمی‌شود.";

            try
            {
                int disabledCount = 0;
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\NetBT\Parameters\Interfaces"))
                {
                    if (key != null)
                    {
                        foreach (string subName in key.GetSubKeyNames())
                        {
                            using (RegistryKey sub = key.OpenSubKey(subName))
                            {
                                object val = sub != null ? sub.GetValue("NetbiosOptions") : null;
                                if (val != null && Convert.ToInt32(val) == 2)
                                {
                                    disabledCount++;
                                }
                            }
                        }
                    }
                }

                if (disabledCount == 0)
                {
                    item.Status = CheckStatus.Ok;
                    item.StatusDetail = "NetBIOS روی کارت‌های شبکه غیرفعال نیست.";
                }
                else
                {
                    item.Status = CheckStatus.Warning;
                    item.StatusDetail = string.Format("NetBIOS روی {0} اینترفیس غیرفعال شده است.", disabledCount);
                }
            }
            catch
            {
                item.Status = CheckStatus.Warning;
                item.StatusDetail = "قابل بررسی نبود.";
            }
            return item;
        }

        private static bool FixNetBiosEnabled(out string message)
        {
            int count = 0;
            using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\NetBT\Parameters\Interfaces", true))
            {
                if (key != null)
                {
                    foreach (string subName in key.GetSubKeyNames())
                    {
                        using (RegistryKey sub = key.OpenSubKey(subName, true))
                        {
                            if (sub != null)
                            {
                                sub.SetValue("NetbiosOptions", 1, RegistryValueKind.DWord);
                                count++;
                            }
                        }
                    }
                }
            }
            message = string.Format("NetBIOS over TCP/IP روی {0} اینترفیس فعال شد.", count);
            return true;
        }

        private static CheckItem CheckWorkgroup(string preferredWorkgroup)
        {
            CheckItem item = new CheckItem();
            item.Id = "workgroup";
            item.Category = "شبکه پایه";
            item.Title = "هماهنگی نام گروه کاری (Workgroup)";
            item.Description = "هر دو سیستم در شبکه محلی باید نام Workgroup یکسان (معمولاً WORKGROUP) داشته باشند.";
            item.HelpTip = "اگر یکی روی WORKGROUP و دیگری روی MSHOME باشد، در لیست شبکه همدیگر را پیدا نمی‌کنند.";

            string target = string.IsNullOrEmpty(preferredWorkgroup) ? "WORKGROUP" : preferredWorkgroup;
            string current = SystemInfoService.GetWorkgroup();
            if (string.Equals(current, target, StringComparison.OrdinalIgnoreCase))
            {
                item.Status = CheckStatus.Ok;
                item.StatusDetail = "نام Workgroup فعلی: " + current;
            }
            else
            {
                item.Status = CheckStatus.Warning;
                item.StatusDetail = string.Format("فعلی: {0} (پیشنهادی: {1})", current, target);
            }
            return item;
        }

        private static CheckItem CheckIcsService()
        {
            CheckItem item = new CheckItem();
            item.Id = "ics_service";
            item.Category = "اشتراک اینترنت (سرور)";
            item.Title = "سرویس اشتراک‌گذاری اینترنت ویندوز (SharedAccess / ICS)";
            item.Description = "برای اشتراک‌گذاری اینترنت از سیستم سرور به کلاینت، سرویس SharedAccess باید فعال باشد.";
            item.HelpTip = "از بخش «آی‌پی و اشتراک اینترنت» می‌توانید کارت شبکه اینترنت و لن را انتخاب و ICS را فعال کنید.";

            try
            {
                using (ServiceController sc = new ServiceController("SharedAccess"))
                {
                    if (sc.Status == ServiceControllerStatus.Running)
                    {
                        item.Status = CheckStatus.Ok;
                        item.StatusDetail = "سرویس SharedAccess در حال اجرا است.";
                    }
                    else
                    {
                        item.Status = CheckStatus.Warning;
                        item.StatusDetail = "سرویس SharedAccess متوقف است.";
                    }
                }
            }
            catch
            {
                item.Status = CheckStatus.Warning;
                item.StatusDetail = "سرویس SharedAccess یافت نشد.";
            }
            return item;
        }

        private static CheckItem CheckInternetConnectivityItem(string title, string desc)
        {
            CheckItem item = new CheckItem();
            item.Id = "internet_check";
            item.Category = "اینترنت";
            item.Title = title;
            item.Description = desc;
            item.HelpTip = "اگر اینترنت قطع است، Gateway و DNS کارت شبکه را در تب «آی‌پی و اشتراک اینترنت» بررسی کنید.";
            item.CanAutoFix = false;

            bool ok = SystemInfoService.CheckInternetAccess();
            item.Status = ok ? CheckStatus.Ok : CheckStatus.Error;
            item.StatusDetail = ok ? "اتصال به اینترنت برقرار است." : "دسترسی به اینترنت برقرار نیست (پینگ 8.8.8.8 ناموفق).";
            return item;
        }

        private static CheckItem CheckIpModeMatch(IpModePreference ipMode, string preferredPrefix)
        {
            CheckItem item = new CheckItem();
            item.Id = "ip_mode_check";
            item.Category = "آی‌پی و رنج شبکه";
            item.CanAutoFix = true;

            AdapterInfo primary = FindPrimaryPhysicalAdapter();
            string ip = primary != null && !string.IsNullOrEmpty(primary.IpAddress)
                ? primary.IpAddress
                : SystemInfoService.GetPrimaryLocalIp();

            if (ipMode == IpModePreference.AutoDhcp)
            {
                item.Title = "تطابق آی‌پی خودکار (حالت اتوماتیک / DHCP)";
                item.Description = "شما حالت آی‌پی خودکار روی شبکه و Workgroup را انتخاب کرده‌اید.";
                item.HelpTip = "اگر قبلاً روی کارت شبکه آی‌پی استاتیک دستی ست شده یا آی‌پی 169.254 گرفته باشد، با اصلاح خودکار به حالت DHCP برمی‌گردد و آی‌پی جدید دریافت می‌کند.";

                if (ip.StartsWith("169.254.") || ip == "127.0.0.1")
                {
                    item.Status = CheckStatus.Error;
                    item.StatusDetail = "آی‌پی معتبر دریافت نشده است (" + ip + ") — قابل اصلاح خودکار به DHCP.";
                }
                else if (primary != null && !primary.DhcpEnabled)
                {
                    item.Status = CheckStatus.Warning;
                    item.StatusDetail = string.Format("کارت «{0}» روی آی‌پی ثابت دستی ({1}) مانده است در حالی که حالت DHCP انتخاب شده.", primary.Name, ip);
                }
                else
                {
                    item.Status = CheckStatus.Ok;
                    item.StatusDetail = "آی‌پی خودکار DHCP فعال و سالم است (" + ip + ").";
                }
            }
            else
            {
                string prefix = string.IsNullOrEmpty(preferredPrefix) ? "192.168.137" : preferredPrefix.TrimEnd('.');
                item.Title = "تطابق رنج آی‌پی ثابت (" + prefix + ".x)";
                item.Description = "شما حالت شبکه با رنج آی‌پی ثابت دستی را انتخاب کرده‌اید.";
                item.HelpTip = "با اصلاح خودکار، آی‌پی کارت شبکه روی رنج انتخابی شما (سرور .1 یا کلاینت .2 + Gateway و DNS) تنظیم می‌شود.";

                if (ip.StartsWith(prefix + "."))
                {
                    item.Status = CheckStatus.Ok;
                    item.StatusDetail = "آی‌پی فعلی در رنج انتخابی شما است: " + ip;
                }
                else
                {
                    item.Status = CheckStatus.Warning;
                    item.StatusDetail = string.Format("آی‌پی فعلی ({0}) با رنج انتخابی ({1}.x) ناهماهنگ است — قابل اصلاح خودکار.", ip, prefix);
                }
            }
            return item;
        }

        public static AdapterInfo FindPrimaryPhysicalAdapter()
        {
            List<AdapterInfo> list = NetworkConfigService.GetNetworkAdapters();
            AdapterInfo fallback = null;
            foreach (AdapterInfo a in list)
            {
                string desc = (a.Description ?? "").ToLowerInvariant();
                bool isVirtual = desc.Contains("virtual") || desc.Contains("vmware") ||
                                 desc.Contains("hyper-v") || desc.Contains("tap-") ||
                                 desc.Contains("vpn") || desc.Contains("loopback");
                if (a.Status == "متصل" && !isVirtual)
                    return a;
                if (fallback == null && !isVirtual)
                    fallback = a;
            }
            return fallback ?? (list.Count > 0 ? list[0] : null);
        }

        public static bool FixIpModeMatch(AppConfig config, string explicitAdapterName, out string message)
        {
            message = "";
            string adapterName = explicitAdapterName;
            if (string.IsNullOrEmpty(adapterName))
            {
                AdapterInfo primary = FindPrimaryPhysicalAdapter();
                if (primary == null)
                {
                    message = "هیچ کارت شبکه فعالی برای تنظیم آی‌پی یافت نشد.";
                    return false;
                }
                adapterName = primary.Name;
            }

            IpModePreference mode = config != null ? config.IpMode : IpModePreference.AutoDhcp;
            if (mode == IpModePreference.AutoDhcp)
            {
                CommandResult res = NetworkConfigService.SetDhcp(adapterName);
                CommandRunner.Run("ipconfig", "/renew", 15000);
                message = res.Success
                    ? string.Format("کارت شبکه «{0}» به حالت خودکار (DHCP) برگشت و آی‌پی جدید دریافت شد.", adapterName)
                    : "خطا در تنظیم DHCP: " + res.StdErr;
                return res.Success;
            }
            else
            {
                string prefix = (config != null && !string.IsNullOrEmpty(config.PreferredIpPrefix))
                    ? config.PreferredIpPrefix.Trim().TrimEnd('.')
                    : "192.168.137";
                bool isClient = config != null && config.Scenario == ScenarioType.Client;
                string ip = prefix + (isClient ? ".2" : ".1");
                string gw = isClient ? (prefix + ".1") : "";
                CommandResult res = NetworkConfigService.SetStaticIp(adapterName, ip, "255.255.255.0", gw, "8.8.8.8", "1.1.1.1");
                message = res.Success
                    ? string.Format("آی‌پی ثابت کارت «{0}» روی {1} (Subnet 255.255.255.0{2}) تنظیم شد.",
                        adapterName, ip, string.IsNullOrEmpty(gw) ? "" : " | Gateway " + gw)
                    : "خطا در تنظیم آی‌پی ثابت: " + res.StdOut + " " + res.StdErr;
                return res.Success;
            }
        }

        private static CheckItem CheckPhysicalLinkAndCable()
        {
            CheckItem item = new CheckItem();
            item.Id = "physical_link";
            item.Category = "لایه فیزیکی (کابل/سوئیچ)";
            item.Title = "سلامت لینک فیزیکی، کابل و سرعت سوئیچ/هاب";
            item.Description = "بررسی سرعت واقعی لینک کارت شبکه (10/100/1000 Mbps) برای تشخیص کابل ضعیف (Cat5)، سوکت‌زنی ناقص RJ45 یا هاب قدیمی.";
            item.HelpTip = "استاندارد رنگ‌بندی سوکت T568B (از چپ به راست وقتی گیره پشت است): سفید-نارنجی، نارنجی، سفید-سبز، آبی، سفید-آبی، سبز، سفید-قهوه‌ای، قهوه‌ای. اگر لینک روی 100Mbps قفل شده، معمولاً یکی از زوج‌های 4-5 یا 7-8 قطعی دارد یا سوئیچ 10/100 است.";
            item.CanAutoFix = false;

            AdapterInfo primary = FindPrimaryPhysicalAdapter();
            if (primary == null)
            {
                item.Status = CheckStatus.Error;
                item.StatusDetail = "هیچ کارت شبکه فیزیکی فعالی شناسایی نشد (کابل لن یا وای‌فای را بررسی کنید).";
                return item;
            }

            if (primary.SpeedMbps >= 1000)
            {
                item.Status = CheckStatus.Ok;
                item.StatusDetail = string.Format("لینک گیگابیتی سالم روی «{0}» ({1} Mbps — کابل Cat5e/Cat6 و سوکت سالم است).", primary.Name, primary.SpeedMbps);
            }
            else if (primary.SpeedMbps > 0 && primary.SpeedMbps <= 100 && !primary.IsWireless)
            {
                item.Status = CheckStatus.Warning;
                item.StatusDetail = string.Format("لینک لن «{0}» روی {1} Mbps محدود شده! (احتمال کابل Cat5، قطعی یکی از رشته‌های سوکت RJ45 یا سوئیچ 10/100).", primary.Name, primary.SpeedMbps);
            }
            else
            {
                item.Status = CheckStatus.Ok;
                item.StatusDetail = string.Format("کارت «{0}» متصل است (سرعت لینک: {1} Mbps).", primary.Name, primary.SpeedMbps);
            }
            return item;
        }

        private static CheckItem CheckWirelessServiceAndTopology(ConnectionTopology topology)
        {
            CheckItem item = new CheckItem();
            item.Id = "wlan_service";
            item.Category = topology == ConnectionTopology.WifiToWifi ? "ترکیب وایرلس + وایرلس" : "ترکیب لن + وایرلس";
            item.Title = "وضعیت سرویس وایرلس (WLAN) و نکته AP Isolation";
            item.Description = "بررسی فعال بودن سرویس وایرلس ویندوز برای ارتباط پایدار در ترکیب‌های لن/وایرلس و وایرلس/وایرلس.";
            item.HelpTip = "در مودم‌های وایرلس اگر گزینه AP Isolation یا Client Isolation روشن باشد، دو سیستم روی وای‌فای (یا لن و وای‌فای) همدیگر را پینگ نمی‌کنند! حتماً آن را در تنظیمات مودم خاموش کنید.";

            try
            {
                using (ServiceController sc = new ServiceController("WlanSvc"))
                {
                    if (sc.Status == ServiceControllerStatus.Running)
                    {
                        item.Status = CheckStatus.Ok;
                        item.StatusDetail = "سرویس WLAN فعال است. (نکته: AP Isolation مودم را خاموش نگه دارید)";
                    }
                    else
                    {
                        item.Status = CheckStatus.Warning;
                        item.StatusDetail = "سرویس وایرلس (WlanSvc) متوقف است.";
                    }
                }
            }
            catch
            {
                item.Status = CheckStatus.Ok;
                item.StatusDetail = "این سیستم فقط کارت لن دارد (برای ترکیب لن+وایرلس روی سیستم مقابل وایرلس را بررسی کنید).";
                item.CanAutoFix = false;
            }
            return item;
        }
    }
}
