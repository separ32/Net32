using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Net32.Models;
using Net32.Services;
using Net32.UI;

namespace Net32
{
    internal static class Program
    {
        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);

        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            UpdateService.EnsureTls12();

            // Check for CLI modes: --apply <json>, --tray (background startup)
            string applyProfilePath = null;
            string initialProfile = null;
            bool startInTray = false;
            if (args != null && args.Length > 0)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i].Equals("--tray", StringComparison.OrdinalIgnoreCase) ||
                        args[i].Equals("--background", StringComparison.OrdinalIgnoreCase))
                    {
                        startInTray = true;
                    }
                    else if ((args[i].Equals("--apply", StringComparison.OrdinalIgnoreCase) ||
                         args[i].Equals("-a", StringComparison.OrdinalIgnoreCase)) && i + 1 < args.Length)
                    {
                        applyProfilePath = args[i + 1];
                        break;
                    }
                }
                if (string.IsNullOrEmpty(applyProfilePath) && !startInTray)
                {
                    initialProfile = args[0];
                }
            }

            // Double-check Administrator privileges (manifest handles UAC, this is a safety fallback)
            if (!SystemInfoService.IsAdministrator())
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = Application.ExecutablePath;
                    psi.Arguments = !string.IsNullOrEmpty(applyProfilePath)
                        ? "--apply \"" + applyProfilePath + "\""
                        : (startInTray ? "--tray" : (string.IsNullOrEmpty(initialProfile) ? "" : "\"" + initialProfile + "\""));
                    psi.UseShellExecute = true;
                    psi.Verb = "runas";
                    Process.Start(psi);
                    return 0;
                }
                catch
                {
                    MessageBox.Show(
                        "نرم‌افزار Net32 برای تغییر تنظیمات شبکه، فایروال و سرویس‌های ویندوز نیاز به دسترسی Administrator دارد.",
                        "نیاز به دسترسی مدیر سیستم",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return 1;
                }
            }

            AppConfig config = AppConfig.Load();

            // Headless CLI execution of .net32.json from CMD / PowerShell / Terminal!
            if (!string.IsNullOrEmpty(applyProfilePath))
            {
                AttachConsole(-1);
                try
                {
                    if (!File.Exists(applyProfilePath))
                    {
                        Console.WriteLine("ERROR: Profile file not found: " + applyProfilePath);
                        return 2;
                    }
                    NodeProfile profile = TopologyService.LoadProfileFile(applyProfilePath);
                    bool needsReboot;
                    string report = TopologyService.ApplyImportedProfile(profile, config, null, null, out needsReboot);
                    Console.WriteLine(report);
                    return 0;
                }
                catch (Exception ex)
                {
                    Console.WriteLine("ERROR: " + ex.Message);
                    return 1;
                }
            }

            if (!config.FirstRunCompleted || config.Scenario == ScenarioType.None)
            {
                config.Scenario = ScenarioType.FileSharingOnly;
                config.FirstRunCompleted = true;
                config.Save();

                // Silently open Net32 peer & ping ports on first launch so auto-discovery works immediately without a popup!
                string dummy;
                DiagnosticsService.FixFirewallNet32Ports(out dummy);
                DiagnosticsService.FixCheckItem("fw_ping", config, out dummy);
            }

            // Single-instance check: if Net32 is already running in Tray, wake it up cleanly!
            bool createdNew;
            using (System.Threading.Mutex mutex = new System.Threading.Mutex(true, "Local\\Net32_SingleInstance_v3", out createdNew))
            {
                if (!createdNew)
                {
                    try
                    {
                        using (System.Threading.EventWaitHandle wake = System.Threading.EventWaitHandle.OpenExisting("Local\\Net32_WakeWindow_v3"))
                        {
                            wake.Set();
                        }
                    }
                    catch { }
                    return 0;
                }

                Application.Run(new MainForm(config, initialProfile, startInTray));
                return 0;
            }
        }
    }
}
