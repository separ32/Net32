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
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            UpdateService.EnsureTls12();

            // Double-check Administrator privileges (manifest handles UAC, this is a safety fallback)
            if (!SystemInfoService.IsAdministrator())
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = Application.ExecutablePath;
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

            // Show Scenario Selection Wizard on first launch
            if (!config.FirstRunCompleted || config.Scenario == ScenarioType.None)
            {
                using (ScenarioWizardForm wizard = new ScenarioWizardForm(config))
                {
                    if (wizard.ShowDialog() == DialogResult.OK)
                    {
                        config.Scenario = wizard.SelectedScenario;
                        config.Topology = wizard.SelectedTopology;
                        config.IpMode = wizard.SelectedIpMode;
                        config.PreferredIpPrefix = wizard.PreferredIpPrefix;
                        config.PreferredWorkgroup = wizard.PreferredWorkgroup;
                        config.PreferPrivateProfile = wizard.PreferPrivateProfile;
                        config.FirstRunCompleted = true;
                        config.Save();

                        if (wizard.RunAutoFixNow)
                        {
                            string dummy;
                            DiagnosticsService.FixFirewallNet32Ports(out dummy);
                            DiagnosticsService.FixCheckItem("fw_ping", config.PreferredWorkgroup, out dummy);
                            DiagnosticsService.FixCheckItem("fw_smb", config.PreferredWorkgroup, out dummy);
                            DiagnosticsService.FixCheckItem("core_services", config.PreferredWorkgroup, out dummy);
                            DiagnosticsService.FixCheckItem("smb2", config.PreferredWorkgroup, out dummy);
                            if (!SystemInfoService.IsWindows7())
                            {
                                DiagnosticsService.FixCheckItem("guest_auth", config.PreferredWorkgroup, out dummy);
                                DiagnosticsService.FixCheckItem("smb_signing", config.PreferredWorkgroup, out dummy);
                            }
                            if (config.PreferPrivateProfile)
                            {
                                DiagnosticsService.FixCheckItem("net_profile", config.PreferredWorkgroup, out dummy);
                            }
                        }
                    }
                    else
                    {
                        return;
                    }
                }
            }

            Application.Run(new MainForm(config));
        }
    }
}
