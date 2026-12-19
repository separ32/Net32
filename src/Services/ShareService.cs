using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using Net32.Models;

namespace Net32.Services
{
    public static class ShareService
    {
        public static string LastConnectedHost { get; set; }
        public static string LastConnectedUser { get; set; }
        public static string LastConnectedAltUser { get; set; }
        public static string LastConnectedPass { get; set; }

        public static void RememberPeerCredentials(string host, string user, string pass)
        {
            LastConnectedHost = (host ?? "").Trim();
            LastConnectedUser = (user ?? "").Trim();
            LastConnectedPass = pass ?? "";
        }

        public static string ClearAllCachedCredentials(string hostFilter)
        {
            int removedCreds = 0;
            try
            {
                CommandResult listRes = CommandRunner.Run("cmdkey", "/list", 8000);
                if (!string.IsNullOrEmpty(listRes.StdOut))
                {
                    string[] lines = listRes.StdOut.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (string rawLine in lines)
                    {
                        string line = rawLine.Trim();
                        if (line.StartsWith("Target:", StringComparison.OrdinalIgnoreCase))
                        {
                            string target = line.Substring("Target:".Length).Trim();
                            if (target.StartsWith("Domain:target=", StringComparison.OrdinalIgnoreCase))
                                target = target.Substring("Domain:target=".Length).Trim();
                            else if (target.StartsWith("LegacyGeneric:target=", StringComparison.OrdinalIgnoreCase))
                                target = target.Substring("LegacyGeneric:target=".Length).Trim();

                            bool match = string.IsNullOrWhiteSpace(hostFilter)
                                ? (target.Contains(".") || target.StartsWith("TERMSRV/", StringComparison.OrdinalIgnoreCase))
                                : (target.IndexOf(hostFilter.Trim(), StringComparison.OrdinalIgnoreCase) >= 0);

                            if (match && !string.IsNullOrEmpty(target))
                            {
                                CommandRunner.Run("cmdkey", "/delete:\"" + target + "\"", 5000);
                                removedCreds++;
                            }
                        }
                    }
                }
            }
            catch { }

            if (!string.IsNullOrWhiteSpace(hostFilter))
            {
                CommandRunner.Run("cmdkey", "/delete:" + hostFilter.Trim(), 5000);
                CommandRunner.Run("net", string.Format("use \\\\{0}\\IPC$ /delete /y", hostFilter.Trim()), 5000);
                CommandRunner.Run("net", string.Format("use \\\\{0} /delete /y", hostFilter.Trim()), 5000);
            }
            else
            {
                CommandRunner.Run("net", "use * /delete /y", 6000);
            }

            // Also clear cached SMB sessions in the non-elevated Explorer session!
            try
            {
                string clrCmd = Path.Combine(Path.GetTempPath(), "net32_clear_creds.cmd");
                string body = string.IsNullOrWhiteSpace(hostFilter)
                    ? "@echo off\r\nnet use * /delete /y >nul 2>&1\r\n"
                    : string.Format("@echo off\r\ncmdkey /delete:{0} >nul 2>&1\r\nnet use \\\\{0}\\IPC$ /delete /y >nul 2>&1\r\nnet use \\\\{0} /delete /y >nul 2>&1\r\n", hostFilter.Trim());
                File.WriteAllText(clrCmd, body, System.Text.Encoding.Default);
                CommandRunner.Run("runas", string.Format("/trustlevel:0x20000 \"cmd /c \\\"{0}\\\"\"", clrCmd), 6000);
                try { File.Delete(clrCmd); } catch { }
            }
            catch { }

            if (string.IsNullOrWhiteSpace(hostFilter) ||
                string.Equals(hostFilter.Trim(), LastConnectedHost, StringComparison.OrdinalIgnoreCase))
            {
                LastConnectedHost = "";
                LastConnectedUser = "";
                LastConnectedPass = "";
            }

            return string.Format("✔ کش نام کاربری و رمزهای قدیمی و نشست‌های SMB پاک‌سازی شد ({0} مورد از Credential Manager حذف گردید).", removedCreds);
        }

        public static void EnsureLinkedConnectionsEnabled()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System"))
                {
                    if (key != null)
                        key.SetValue("EnableLinkedConnections", 1, Microsoft.Win32.RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        public static List<ShareInfo> GetShares()
        {
            List<ShareInfo> list = new List<ShareInfo>();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT Name, Path, Description, Type FROM Win32_Share"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        uint type = Convert.ToUInt32(obj["Type"]);
                        string name = Convert.ToString(obj["Name"]);
                        // Type 0 = Disk Drive (exclude default admin shares ending with $)
                        if (type == 0 && !name.EndsWith("$"))
                        {
                            ShareInfo s = new ShareInfo();
                            s.Name = name;
                            s.Path = Convert.ToString(obj["Path"]);
                            s.Description = Convert.ToString(obj["Description"]);
                            list.Add(s);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                CommandRunner.Log("GetShares error: " + ex.Message);
            }
            return list;
        }

        public static void EnsureInstantShareVisibility()
        {
            try
            {
                // Make moved (Cut & Paste) files inherit the shared folder's NTFS permissions automatically!
                using (Microsoft.Win32.RegistryKey exp = Microsoft.Win32.Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer"))
                {
                    if (exp != null) exp.SetValue("MoveSecurityAttributes", 0, Microsoft.Win32.RegistryValueKind.DWord);
                }
                // Disable SMB 10-second stale directory cache so newly added files appear immediately on mapped drives!
                using (Microsoft.Win32.RegistryKey lw = Microsoft.Win32.Registry.LocalMachine.CreateSubKey(@"SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters"))
                {
                    if (lw != null)
                    {
                        lw.SetValue("DirectoryCacheLifetime", 0, Microsoft.Win32.RegistryValueKind.DWord);
                        lw.SetValue("FileNotFoundCacheLifetime", 0, Microsoft.Win32.RegistryValueKind.DWord);
                        lw.SetValue("FileInfoCacheLifetime", 0, Microsoft.Win32.RegistryValueKind.DWord);
                    }
                }
            }
            catch { }
        }

        public static bool RefreshSharePermissions(string folderPath, bool allowWrite, out string message)
        {
            message = "";
            if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
            {
                message = "مسیر پوشه معتبر نیست یا وجود ندارد.";
                return false;
            }

            EnsureInstantShareVisibility();

            // Re-enable NTFS inheritance on all files/subfolders (fixes Cut & Paste files!) and grant Everyone access
            CommandRunner.Run("icacls", string.Format("\"{0}\" /inheritance:e /T /C /Q", folderPath), 30000);
            string ntfsPerm = allowWrite ? "(OI)(CI)M" : "(OI)(CI)RX";
            CommandRunner.Run("icacls", string.Format("\"{0}\" /grant *S-1-1-0:{1} /T /C /Q", folderPath, ntfsPerm), 30000);

            message = "✔ مجوزهای NTFS تمام فایل‌های داخل پوشه همگام‌سازی شد و کش نمایش دایرکتوری SMB غیرفعال گردید.\nاکنون فایل‌های جدید و جابه‌جاشده بلافاصله در درایو شبکه نمایش داده می‌شوند!";
            return true;
        }

        public const string DedicatedShareUser = "Net32Share";

        public static bool ConfigureDedicatedSharePassword(string sharePassword, out string message)
        {
            message = "";
            if (string.IsNullOrEmpty(sharePassword))
            {
                message = "رمز اشتراک‌گذاری نمی‌تواند خالی باشد.";
                return false;
            }

            // Create or update hidden local non-admin account 'Net32Share' with the user's chosen password
            CommandResult addRes = CommandRunner.Run("net", string.Format("user {0} \"{1}\" /add /y", DedicatedShareUser, sharePassword));
            if (!addRes.Success)
            {
                // Account already exists -> update password & ensure active
                CommandResult updRes = CommandRunner.Run("net", string.Format("user {0} \"{1}\" /active:yes", DedicatedShareUser, sharePassword));
                if (!updRes.Success)
                {
                    message = "خطا در تنظیم رمز حساب Net32Share:\n" + updRes.StdErr + "\n" + updRes.StdOut;
                    return false;
                }
            }
            CommandRunner.Run("wmic", string.Format("useraccount where name='{0}' set PasswordExpires=FALSE", DedicatedShareUser));

            // Hide Net32Share from the Windows Login Screen so it NEVER clutters startup!
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.CreateSubKey(
                    @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon\SpecialAccounts\UserList"))
                {
                    if (k != null) k.SetValue(DedicatedShareUser, 0, Microsoft.Win32.RegistryValueKind.DWord);
                }
            }
            catch { }

            message = string.Format("✔ رمز اختصاصی اشتراک‌گذاری (حساب مخفی {0}\\{1}) با موفقیت تنظیم شد!\nاز سیستم دیگر کافی است فقط همین رمز را وارد کنید.", Environment.MachineName, DedicatedShareUser);
            return true;
        }

        public static bool CreateShare(string folderPath, string shareName, bool allowWrite, out string message)
        {
            return CreateShare(folderPath, shareName, allowWrite, "", out message);
        }

        public static bool CreateShare(string folderPath, string shareName, bool allowWrite, string sharePassword, out string message)
        {
            message = "";
            if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
            {
                message = "مسیر پوشه انتخاب شده معتبر نیست.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(shareName))
            {
                message = "نام اشتراک (Share Name) را وارد کنید.";
                return false;
            }

            bool hasCustomPass = !string.IsNullOrEmpty(sharePassword);
            if (hasCustomPass)
            {
                string pwdMsg;
                if (!ConfigureDedicatedSharePassword(sharePassword, out pwdMsg))
                {
                    message = pwdMsg;
                    return false;
                }
            }

            string cleanName = shareName.Trim().Replace("\"", "");
            string grantPerm = allowWrite ? "FULL" : "READ";

            // Remove existing share with same name if present
            CommandRunner.Run("net", string.Format("share \"{0}\" /delete /y", cleanName));

            // Create SMB Share granting Everyone (and Net32Share if custom password was set)
            string shareArgs = hasCustomPass
                ? string.Format("share \"{0}\"=\"{1}\" /GRANT:Everyone,{2} /GRANT:{3},{2}", cleanName, folderPath, grantPerm, DedicatedShareUser)
                : string.Format("share \"{0}\"=\"{1}\" /GRANT:Everyone,{2}", cleanName, folderPath, grantPerm);

            CommandResult rShare = CommandRunner.Run("net", shareArgs);
            if (!rShare.Success)
            {
                message = "خطا در ایجاد اشتراک پوشه:\n" + rShare.StdErr + "\n" + rShare.StdOut;
                return false;
            }

            // Set NTFS permissions + enable inheritance + instant SMB visibility
            EnsureInstantShareVisibility();
            CommandRunner.Run("icacls", string.Format("\"{0}\" /inheritance:e /T /C /Q", folderPath), 30000);
            string ntfsPerm = allowWrite ? "(OI)(CI)M" : "(OI)(CI)RX";
            CommandRunner.Run("icacls", string.Format("\"{0}\" /grant *S-1-1-0:{1} /T /C /Q", folderPath, ntfsPerm), 30000);
            if (hasCustomPass)
            {
                CommandRunner.Run("icacls", string.Format("\"{0}\" /grant {1}:{2} /T /C /Q", folderPath, DedicatedShareUser, ntfsPerm), 30000);
            }

            string ip = SystemInfoService.GetPrimaryLocalIp();
            message = hasCustomPass
                ? string.Format("✔ پوشه با رمز اختصاصی شما به اشتراک گذاشته شد!\nمسیر شبکه: \\\\{0}\\{1}\nنام کاربری خودکار: {2}\\{3}\nروی سیستم دیگر فقط همان رمزی که الان وارد کردید را بزنید!", ip, cleanName, Environment.MachineName, DedicatedShareUser)
                : string.Format("پوشه با موفقیت به اشتراک گذاشته شد!\nمسیر دسترسی در شبکه:\n\\\\{0}\\{1}", ip, cleanName);
            CommandRunner.Log("Share created: " + cleanName + " -> " + folderPath);
            return true;
        }

        public static bool RemoveShare(string shareName, out string message)
        {
            CommandResult res = CommandRunner.Run("net", string.Format("share \"{0}\" /delete /y", shareName));
            message = res.Success
                ? "اشتراک «" + shareName + "» با موفقیت حذف شد."
                : "خطا در حذف اشتراک: " + res.StdErr;
            return res.Success;
        }

        public static string NormalizeUncPath(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string s = raw.Trim().Trim('"').Replace('/', '\\');
            while (s.StartsWith("\\\\\\")) s = s.Substring(1);
            if (!s.StartsWith("\\\\")) s = "\\\\" + s.TrimStart('\\');
            return s.TrimEnd('\\');
        }

        public static bool MapNetworkDrive(string driveLetter, string uncPath, string username, string password, out string message)
        {
            message = "";
            if (string.IsNullOrWhiteSpace(driveLetter) || string.IsNullOrWhiteSpace(uncPath))
            {
                message = "حرف درایو و مسیر شبکه را وارد کنید.";
                return false;
            }

            EnsureLinkedConnectionsEnabled();

            string letter = driveLetter.Trim().TrimEnd(':') + ":";
            string cleanUnc = NormalizeUncPath(uncPath);
            string host = ExtractHostFromUnc(cleanUnc);

            // Automatically reuse saved credentials from Secure Connect if fields are left blank!
            string effUser = (username ?? "").Trim();
            string effPass = password ?? "";
            if (string.IsNullOrEmpty(effUser) && !string.IsNullOrEmpty(host) &&
                string.Equals(host, LastConnectedHost, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrEmpty(LastConnectedUser))
            {
                effUser = LastConnectedUser;
                effPass = LastConnectedPass ?? "";
            }

            // Save credential in Windows Credential Manager so BOTH Explorer and elevated processes authenticate seamlessly
            if (!string.IsNullOrEmpty(host) && !string.IsNullOrEmpty(effUser))
            {
                ClearAllCachedCredentials(host);
                RememberPeerCredentials(host, effUser, effPass);
                CommandRunner.Run("cmdkey", string.Format("/add:{0} /user:\"{1}\" /pass:\"{2}\"", host, effUser, effPass));
            }

            // Clean old drive letter & avoid Error 1219 (multiple connections)
            CommandRunner.Run("net", string.Format("use {0} /delete /y", letter));

            // 1. Try mapping using Windows Credential Manager (works cleanly when already authenticated!)
            CommandResult res = CommandRunner.Run("net", string.Format("use {0} \"{1}\" /persistent:yes", letter, cleanUnc));
            if (!res.Success && !string.IsNullOrEmpty(effUser))
            {
                if (!string.IsNullOrEmpty(host))
                {
                    CommandRunner.Run("net", string.Format("use \\\\{0}\\IPC$ /delete /y", host));
                    CommandRunner.Run("net", string.Format("use \\\\{0} /delete /y", host));
                }
                res = CommandRunner.Run("net", string.Format("use {0} \"{1}\" /user:\"{2}\" \"{3}\" /persistent:yes", letter, cleanUnc, effUser, effPass));

                // Smart auto-fallback: if MACHINE\User failed and peer has a MicrosoftAccount\email, try it automatically!
                if (!res.Success && !string.IsNullOrEmpty(LastConnectedAltUser) &&
                    !string.Equals(effUser, LastConnectedAltUser, StringComparison.OrdinalIgnoreCase))
                {
                    ClearAllCachedCredentials(host);
                    effUser = LastConnectedAltUser;
                    RememberPeerCredentials(host, effUser, effPass);
                    CommandRunner.Run("cmdkey", string.Format("/add:{0} /user:\"{1}\" /pass:\"{2}\"", host, effUser, effPass));
                    res = CommandRunner.Run("net", string.Format("use {0} \"{1}\" /user:\"{2}\" \"{3}\" /persistent:yes", letter, cleanUnc, effUser, effPass));
                }
            }

            // 2. Also map in the non-elevated Explorer session via clean temp .cmd (zero quote-escaping bugs!)
            try
            {
                string mapCmd = Path.Combine(Path.GetTempPath(), "net32_map_drive.cmd");
                string cmdContent = "@echo off\r\nnet use " + letter + " /delete /y >nul 2>&1\r\n";
                if (!string.IsNullOrEmpty(effUser))
                {
                    cmdContent += string.Format("cmdkey /add:{0} /user:\"{1}\" /pass:\"{2}\" >nul 2>&1\r\n", host, effUser, effPass);
                }
                cmdContent += string.Format("net use {0} \"{1}\" /persistent:yes >nul 2>&1\r\n", letter, cleanUnc);
                File.WriteAllText(mapCmd, cmdContent, System.Text.Encoding.Default);
                CommandRunner.Run("runas", string.Format("/trustlevel:0x20000 \"cmd /c \\\"{0}\\\"\"", mapCmd), 8000);
                try { File.Delete(mapCmd); } catch { }
            }
            catch { }

            if (res.Success)
            {
                message = string.Format("درایو شبکه {0} با موفقیت به {1} متصل شد!\n(درایو اکنون در This PC در دسترس است)", letter, cleanUnc);
                OpenUncInExplorer(cleanUnc);
                return true;
            }
            message = "اتصال درایو شبکه ناموفق بود:\n" + res.StdErr + "\n" + res.StdOut +
                      "\n💡 نکته: مطمئن شوید نام کاربری و رمز عبور اصلی ویندوز مقابل (نه پین ۴ رقمی) صحیح است و مسیر اشتراک وجود دارد.";
            return false;
        }

        private static string ExtractHostFromUnc(string unc)
        {
            if (string.IsNullOrEmpty(unc) || !unc.StartsWith("\\\\")) return "";
            string rest = unc.Substring(2);
            int slash = rest.IndexOf('\\');
            return slash > 0 ? rest.Substring(0, slash) : rest;
        }

        public static void OpenUncInExplorer(string uncPath)
        {
            try
            {
                Process.Start("explorer.exe", uncPath);
            }
            catch
            {
            }
        }
    }
}
