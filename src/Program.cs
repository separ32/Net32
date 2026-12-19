using System;
using System.Diagnostics;
using System.Windows.Forms;
using Net32.Models;
using Net32.Services;
using Net32.UI;

namespace Net32
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            UpdateService.EnsureTls12();
            string initialProfile = (args != null && args.Length > 0) ? args[0] : null;

            // Double-check Administrator privileges (manifest handles UAC, this is a safety fallback)
            if (!SystemInfoService.IsAdministrator())
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = Application.ExecutablePath;
                    psi.Arguments = string.IsNullOrEmpty(initialProfile) ? "" : "\"" + initialProfile + "\"";
                    psi.UseShellExecute = true;
                    psi.Verb = "runas";
                    Process.Start(psi);
                    return;
                }
                catch
                {
                    MessageBox.Show(
                        "نرم‌افزار Net32 برای تغییر تنظیمات شبکه، فایروال و سرویس‌های ویندوز نیاز به دسترسی Administrator دارد.",
                        "نیاز به دسترسی مدیر سیستم",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }
            }

            AppConfig config = AppConfig.Load();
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

            Application.Run(new MainForm(config, initialProfile));
        }
    }
}
