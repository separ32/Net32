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

        public static bool CreateShare(string folderPath, string shareName, bool allowWrite, out string message)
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

            string cleanName = shareName.Trim().Replace("\"", "");
            string grantPerm = allowWrite ? "FULL" : "READ";

            // Remove existing share with same name if present
            CommandRunner.Run("net", string.Format("share \"{0}\" /delete /y", cleanName));

            // Create SMB Share with Everyone permission (SID-independent via Everyone, also handle icacls via *S-1-1-0 for all Windows languages!)
            CommandResult rShare = CommandRunner.Run("net", string.Format("share \"{0}\"=\"{1}\" /GRANT:Everyone,{2}", cleanName, folderPath, grantPerm));
            if (!rShare.Success)
            {
                message = "خطا در ایجاد اشتراک پوشه:\n" + rShare.StdErr + "\n" + rShare.StdOut;
                return false;
            }

            // Set NTFS permissions using universal SID *S-1-1-0 (Everyone) so it works on all Windows languages!
            string ntfsPerm = allowWrite ? "(OI)(CI)M" : "(OI)(CI)RX";
            CommandRunner.Run("icacls", string.Format("\"{0}\" /grant *S-1-1-0:{1} /T /C", folderPath, ntfsPerm), 30000);

            string ip = SystemInfoService.GetPrimaryLocalIp();
            message = string.Format("پوشه با موفقیت به اشتراک گذاشته شد!\nمسیر دسترسی در شبکه:\n\\\\{0}\\{1}", ip, cleanName);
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

        public static bool MapNetworkDrive(string driveLetter, string uncPath, string username, string password, out string message)
        {
            message = "";
            if (string.IsNullOrWhiteSpace(driveLetter) || string.IsNullOrWhiteSpace(uncPath))
            {
                message = "حرف درایو و مسیر شبکه را وارد کنید.";
                return false;
            }

            string letter = driveLetter.Trim().TrimEnd(':') + ":";
            CommandRunner.Run("net", string.Format("use {0} /delete /y", letter));

            string args;
            if (!string.IsNullOrWhiteSpace(username))
            {
                args = string.Format("use {0} \"{1}\" /user:\"{2}\" \"{3}\" /persistent:yes", letter, uncPath.Trim(), username.Trim(), password ?? "");
            }
            else
            {
                args = string.Format("use {0} \"{1}\" /persistent:yes", letter, uncPath.Trim());
            }

            CommandResult res = CommandRunner.Run("net", args);
            if (res.Success)
            {
                message = string.Format("درایو شبکه {0} با موفقیت به {1} متصل شد.", letter, uncPath);
                return true;
            }
            message = "اتصال درایو شبکه ناموفق بود:\n" + res.StdErr + "\n" + res.StdOut;
            return false;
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
