using System;
using System.Collections.Generic;
using System.IO;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Net32.Models;

namespace Net32.Services
{
    public class SavedMappedDrive
    {
        public string DriveLetter { get; set; }
        public string UncPath { get; set; }
        public string Username { get; set; }
        public string PasswordObf { get; set; }
    }

    public class SavedShareEntry
    {
        public string ShareName { get; set; }
        public string FolderPath { get; set; }
    }

    public class PersistentState
    {
        public List<SavedMappedDrive> MappedDrives { get; set; }
        public List<SavedShareEntry> SharedFolders { get; set; }

        public PersistentState()
        {
            MappedDrives = new List<SavedMappedDrive>();
            SharedFolders = new List<SavedShareEntry>();
        }
    }

    public static class PersistenceService
    {
        public const string ScheduledTaskName = "Net32BackgroundAgent";
        private static readonly object _stateLock = new object();
        private static System.Threading.Timer _keeperTimer;
        private static bool _keeperBusy;

        public static string StateFilePath
        {
            get { return Path.Combine(AppInfo.DataDirectory, "persistent_state.json"); }
        }

        private static string Obfuscate(string plain)
        {
            if (string.IsNullOrEmpty(plain)) return "";
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(plain);
                for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)(bytes[i] ^ 0x5A);
                return Convert.ToBase64String(bytes);
            }
            catch { return ""; }
        }

        private static string Deobfuscate(string obf)
        {
            if (string.IsNullOrEmpty(obf)) return "";
            try
            {
                byte[] bytes = Convert.FromBase64String(obf);
                for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)(bytes[i] ^ 0x5A);
                return Encoding.UTF8.GetString(bytes);
            }
            catch { return ""; }
        }

        public static PersistentState LoadState()
        {
            lock (_stateLock)
            {
                try
                {
                    if (File.Exists(StateFilePath))
                    {
                        string json = File.ReadAllText(StateFilePath, Encoding.UTF8);
                        JavaScriptSerializer ser = new JavaScriptSerializer();
                        PersistentState st = ser.Deserialize<PersistentState>(json);
                        if (st != null)
                        {
                            if (st.MappedDrives == null) st.MappedDrives = new List<SavedMappedDrive>();
                            if (st.SharedFolders == null) st.SharedFolders = new List<SavedShareEntry>();
                            return st;
                        }
                    }
                }
                catch { }
                return new PersistentState();
            }
        }

        public static void SaveState(PersistentState state)
        {
            lock (_stateLock)
            {
                try
                {
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    File.WriteAllText(StateFilePath, ser.Serialize(state), Encoding.UTF8);
                }
                catch { }
            }
        }

        public static void RememberMappedDrive(string driveLetter, string uncPath, string username, string password)
        {
            if (string.IsNullOrWhiteSpace(driveLetter) || string.IsNullOrWhiteSpace(uncPath)) return;
            string dl = driveLetter.Trim().TrimEnd(':').ToUpperInvariant() + ":";
            PersistentState st = LoadState();
            st.MappedDrives.RemoveAll(delegate(SavedMappedDrive d)
            {
                return string.Equals(d.DriveLetter, dl, StringComparison.OrdinalIgnoreCase);
            });
            st.MappedDrives.Add(new SavedMappedDrive
            {
                DriveLetter = dl,
                UncPath = uncPath.Trim(),
                Username = username ?? "",
                PasswordObf = Obfuscate(password ?? "")
            });
            SaveState(st);
        }

        public static void ForgetMappedDrive(string driveLetter)
        {
            if (string.IsNullOrWhiteSpace(driveLetter)) return;
            string dl = driveLetter.Trim().TrimEnd(':').ToUpperInvariant() + ":";
            PersistentState st = LoadState();
            st.MappedDrives.RemoveAll(delegate(SavedMappedDrive d)
            {
                return string.Equals(d.DriveLetter, dl, StringComparison.OrdinalIgnoreCase);
            });
            SaveState(st);
        }

        public static void RememberSharedFolder(string shareName, string folderPath)
        {
            if (string.IsNullOrWhiteSpace(shareName) || string.IsNullOrWhiteSpace(folderPath)) return;
            PersistentState st = LoadState();
            st.SharedFolders.RemoveAll(delegate(SavedShareEntry s)
            {
                return string.Equals(s.ShareName, shareName.Trim(), StringComparison.OrdinalIgnoreCase);
            });
            st.SharedFolders.Add(new SavedShareEntry
            {
                ShareName = shareName.Trim(),
                FolderPath = folderPath.Trim()
            });
            SaveState(st);
        }

        public static void ForgetSharedFolder(string shareName)
        {
            if (string.IsNullOrWhiteSpace(shareName)) return;
            PersistentState st = LoadState();
            st.SharedFolders.RemoveAll(delegate(SavedShareEntry s)
            {
                return string.Equals(s.ShareName, shareName.Trim(), StringComparison.OrdinalIgnoreCase);
            });
            SaveState(st);
        }

        public static void StartBackgroundKeeper()
        {
            if (_keeperTimer != null) return;
            // First check after 6 seconds (gives Wi-Fi time to connect at boot), then every 45 seconds
            _keeperTimer = new System.Threading.Timer(delegate { EnsureAllPersistentResources(); }, null, 6000, 45000);
            try
            {
                NetworkChange.NetworkAvailabilityChanged += delegate(object s, NetworkAvailabilityEventArgs e)
                {
                    if (e.IsAvailable)
                    {
                        ThreadPool.QueueUserWorkItem(delegate
                        {
                            Thread.Sleep(2500);
                            EnsureAllPersistentResources();
                        });
                    }
                };
            }
            catch { }
        }

        public static void StopBackgroundKeeper()
        {
            try
            {
                if (_keeperTimer != null)
                {
                    _keeperTimer.Dispose();
                    _keeperTimer = null;
                }
            }
            catch { }
        }

        public static string EnsureAllPersistentResources()
        {
            if (_keeperBusy) return "بررسی پایداری در حال اجرا است.";
            _keeperBusy = true;
            StringBuilder sb = new StringBuilder();
            try
            {
                PersistentState st = LoadState();

                // 1. Ensure saved shared folders remain shared
                if (st.SharedFolders.Count > 0)
                {
                    List<ShareInfo> activeShares = ShareService.GetShares();
                    foreach (SavedShareEntry saved in st.SharedFolders)
                    {
                        if (!Directory.Exists(saved.FolderPath)) continue;
                        bool found = false;
                        foreach (ShareInfo sh in activeShares)
                        {
                            if (string.Equals(sh.Name, saved.ShareName, StringComparison.OrdinalIgnoreCase))
                            {
                                found = true;
                                break;
                            }
                        }
                        if (!found)
                        {
                            string dummy;
                            if (ShareService.CreateShare(saved.FolderPath, saved.ShareName, true, "", out dummy))
                            {
                                sb.AppendLine("✔ پوشه اشتراکی بازیابی شد: " + saved.ShareName);
                            }
                        }
                    }
                }

                // 2. Ensure saved mapped network drives stay connected (fixes red-X after reboot/Wi-Fi drop!)
                foreach (SavedMappedDrive drv in st.MappedDrives)
                {
                    string root = drv.DriveLetter + "\\";
                    if (Directory.Exists(root)) continue;

                    string dummy;
                    string pwd = Deobfuscate(drv.PasswordObf);
                    if (ShareService.MapNetworkDrive(drv.DriveLetter, drv.UncPath, drv.Username, pwd, out dummy))
                    {
                        sb.AppendLine(string.Format("✔ درایو شبکه {0} ({1}) خودکار متصل شد.", drv.DriveLetter, drv.UncPath));
                    }
                }
            }
            catch { }
            finally
            {
                _keeperBusy = false;
            }
            return sb.Length > 0 ? sb.ToString().Trim() : "تمام اشتراک‌ها و درایوهای ذخیره‌شده پایدار و متصل هستند.";
        }

        // ============================================================
        // Windows Auto-Start with Admin Rights (No UAC prompt on boot!)
        // ============================================================

        public static bool IsAutoStartEnabled()
        {
            try
            {
                CommandResult r = CommandRunner.Run("schtasks", "/Query /TN \"" + ScheduledTaskName + "\"", 4000);
                return r.ExitCode == 0;
            }
            catch { return false; }
        }

        public static bool SetAutoStartEnabled(bool enable, string exePath, out string message)
        {
            if (!enable)
            {
                CommandRunner.Run("schtasks", "/Delete /TN \"" + ScheduledTaskName + "\" /F", 5000);
                message = "اجرای خودکار Net32 در پس‌زمینه ویندوز غیرفعال شد.";
                return true;
            }

            if (string.IsNullOrWhiteSpace(exePath))
                exePath = System.Windows.Forms.Application.ExecutablePath;

            // Create an elevated ONLOGON task so Net32 starts silently in Tray with Admin rights (zero UAC popup!)
            string args = string.Format(
                "/Create /TN \"{0}\" /TR \"\\\"{1}\\\" --tray\" /SC ONLOGON /RL HIGHEST /F",
                ScheduledTaskName,
                exePath);
            CommandResult r = CommandRunner.Run("schtasks", args, 8000);
            if (r.ExitCode == 0)
            {
                message = "اجرای خودکار Net32 در پس‌زمینه ویندوز (بدون پنجره UAC) فعال شد.";
                return true;
            }
            message = "خطا در ثبت Task اجرای خودکار: " + (string.IsNullOrWhiteSpace(r.StdErr) ? r.StdOut : r.StdErr);
            return false;
        }
    }
}
