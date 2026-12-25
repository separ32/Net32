using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Net32 Setup — نصب‌کننده رسمی Net32")]
[assembly: AssemblyProduct("Net32")]
[assembly: AssemblyCompany("separ32")]
[assembly: AssemblyVersion("3.1.0.0")]
[assembly: AssemblyFileVersion("3.1.0.0")]

namespace Net32Setup
{
    internal static class Program
    {
        public const string Version = "3.1.0";
        public const string TaskName = "Net32BackgroundAgent";
        public const string UninstallRegKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Net32";

        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool uninstallMode = false;
            if (args != null)
            {
                foreach (string a in args)
                {
                    if (a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase) ||
                        a.Equals("/uninstall", StringComparison.OrdinalIgnoreCase))
                    {
                        uninstallMode = true;
                        break;
                    }
                }
            }

            if (uninstallMode)
            {
                RunUninstallUi();
                return 0;
            }

            Application.Run(new InstallerForm());
            return 0;
        }

        private static void RunUninstallUi()
        {
            DialogResult dr = MessageBox.Show(
                "آیا مطمئن هستید که می‌خواهید نرم‌افزار Net32 و سرویس پس‌زمینه آن را از سیستم حذف کنید؟",
                "حذف Net32",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (dr != DialogResult.Yes) return;

            try
            {
                KillRunningNet32();
                RunCmd("schtasks", "/Delete /TN \"" + TaskName + "\" /F");

                string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "Net32.lnk");
                string userDesktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Net32.lnk");
                string startMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "Net32");

                try { if (File.Exists(desktopLnk)) File.Delete(desktopLnk); } catch { }
                try { if (File.Exists(userDesktopLnk)) File.Delete(userDesktopLnk); } catch { }
                try { if (Directory.Exists(startMenuDir)) Directory.Delete(startMenuDir, true); } catch { }

                try { Registry.LocalMachine.DeleteSubKeyTree(UninstallRegKey, false); } catch { }

                string installDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Net32");
                string exeFile = Path.Combine(installDir, "Net32.exe");
                try { if (File.Exists(exeFile)) File.Delete(exeFile); } catch { }

                // Self-delete uninstaller copy after exit
                string self = Application.ExecutablePath;
                if (self.StartsWith(installDir, StringComparison.OrdinalIgnoreCase))
                {
                    ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/C ping 127.0.0.1 -n 3 > nul & rmdir /S /Q \"" + installDir + "\"");
                    psi.CreateNoWindow = true;
                    psi.UseShellExecute = false;
                    Process.Start(psi);
                }

                MessageBox.Show("نرم‌افزار Net32 و سرویس پس‌زمینه آن با موفقیت حذف شدند.", "حذف کامل شد", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("خطا هنگام حذف: " + ex.Message, "خطا", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public static void KillRunningNet32()
        {
            try
            {
                foreach (Process p in Process.GetProcessesByName("Net32"))
                {
                    try { p.Kill(); p.WaitForExit(2000); } catch { }
                }
            }
            catch { }
        }

        public static void RunCmd(string file, string args)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(file, args);
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                using (Process p = Process.Start(psi))
                {
                    if (p != null) p.WaitForExit(8000);
                }
            }
            catch { }
        }

        public static void CreateShortcut(string shortcutPath, string targetPath, string description)
        {
            string ps = string.Format(
                "$ws = New-Object -ComObject WScript.Shell; " +
                "$s = $ws.CreateShortcut('{0}'); " +
                "$s.TargetPath = '{1}'; " +
                "$s.WorkingDirectory = '{2}'; " +
                "$s.Description = '{3}'; " +
                "$s.Save()",
                shortcutPath.Replace("'", "''"),
                targetPath.Replace("'", "''"),
                Path.GetDirectoryName(targetPath).Replace("'", "''"),
                description.Replace("'", "''"));
            RunCmd("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + ps + "\"");
        }
    }

    public class InstallerForm : Form
    {
        private TextBox _txtPath;
        private CheckBox _chkDesktop;
        private CheckBox _chkAutoStart;
        private CheckBox _chkLaunchNow;
        private ProgressBar _progress;
        private Label _lblStatus;
        private Button _btnInstall;

        public InstallerForm()
        {
            this.Text = "نصب Net32 v" + Program.Version;
            this.AutoScaleMode = AutoScaleMode.None;
            this.Size = new Size(520, 390);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Color.FromArgb(13, 13, 15);
            this.ForeColor = Color.FromArgb(244, 244, 245);
            this.Font = new Font("Tahoma", 9.2F);
            this.RightToLeft = RightToLeft.Yes;
            this.RightToLeftLayout = true;

            BuildUI();
        }

        private void BuildUI()
        {
            Panel header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 72,
                BackColor = Color.FromArgb(18, 18, 21),
                Padding = new Padding(18, 12, 18, 10)
            };

            Label lblTitle = new Label
            {
                Text = "نصب‌کننده رسمی Net32  —  نسخه " + Program.Version,
                Font = new Font("Tahoma", 11.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(244, 244, 245),
                Dock = DockStyle.Top,
                Height = 26
            };

            Label lblSub = new Label
            {
                Text = "نصب روی سیستم همراه با سرویس پس‌زمینه پایداری اشتراک فایل و درایوهای شبکه",
                Font = new Font("Tahoma", 8.5F),
                ForeColor = Color.FromArgb(161, 161, 170),
                Dock = DockStyle.Fill
            };

            header.Controls.Add(lblSub);
            header.Controls.Add(lblTitle);

            Panel body = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 16, 20, 16)
            };

            Label lblPath = new Label
            {
                Text = "مسیر نصب:",
                ForeColor = Color.FromArgb(161, 161, 170),
                Location = new Point(20, 16),
                AutoSize = true
            };

            string defaultDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Net32");
            _txtPath = new TextBox
            {
                Text = defaultDir,
                BackColor = Color.FromArgb(24, 24, 27),
                ForeColor = Color.FromArgb(244, 244, 245),
                BorderStyle = BorderStyle.FixedSingle,
                Location = new Point(20, 40),
                Width = 460,
                RightToLeft = RightToLeft.No
            };

            _chkAutoStart = new CheckBox
            {
                Text = "فعال‌سازی سرویس پس‌زمینه و اجرای خودکار همراه با ویندوز (پایداری دائمی درایوها بدون UAC)",
                Checked = true,
                AutoSize = true,
                Location = new Point(20, 82),
                ForeColor = Color.FromArgb(244, 244, 245)
            };

            _chkDesktop = new CheckBox
            {
                Text = "ایجاد شورتکات روی دسکتاپ و منوی استارت",
                Checked = true,
                AutoSize = true,
                Location = new Point(20, 114),
                ForeColor = Color.FromArgb(244, 244, 245)
            };

            _chkLaunchNow = new CheckBox
            {
                Text = "اجرای Net32 بلافاصله پس از پایان نصب",
                Checked = true,
                AutoSize = true,
                Location = new Point(20, 146),
                ForeColor = Color.FromArgb(244, 244, 245)
            };

            _progress = new ProgressBar
            {
                Location = new Point(20, 192),
                Width = 460,
                Height = 16,
                Minimum = 0,
                Maximum = 100
            };

            _lblStatus = new Label
            {
                Text = "آماده نصب. روی دکمه «نصب Net32» کلیک کنید.",
                ForeColor = Color.FromArgb(161, 161, 170),
                Location = new Point(20, 218),
                Size = new Size(460, 24)
            };

            _btnInstall = new Button
            {
                Text = "نصب Net32",
                BackColor = Color.FromArgb(59, 130, 246),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Tahoma", 9.5F, FontStyle.Bold),
                Size = new Size(150, 36),
                Location = new Point(20, 250),
                Cursor = Cursors.Hand
            };
            _btnInstall.FlatAppearance.BorderSize = 0;
            _btnInstall.Click += OnInstallClicked;

            body.Controls.Add(_btnInstall);
            body.Controls.Add(_lblStatus);
            body.Controls.Add(_progress);
            body.Controls.Add(_chkLaunchNow);
            body.Controls.Add(_chkDesktop);
            body.Controls.Add(_chkAutoStart);
            body.Controls.Add(_txtPath);
            body.Controls.Add(lblPath);

            this.Controls.Add(body);
            this.Controls.Add(header);
        }

        private void SetStatus(string text, int pct)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            this.BeginInvoke((MethodInvoker)delegate
            {
                _lblStatus.Text = text;
                _progress.Value = Math.Min(100, Math.Max(0, pct));
            });
        }

        private void OnInstallClicked(object sender, EventArgs e)
        {
            string targetDir = _txtPath.Text.Trim();
            if (string.IsNullOrEmpty(targetDir)) return;

            bool wantAutoStart = _chkAutoStart.Checked;
            bool wantDesktop = _chkDesktop.Checked;
            bool wantLaunch = _chkLaunchNow.Checked;

            _btnInstall.Enabled = false;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    SetStatus("در حال بستن نسخه‌های در حال اجرا...", 15);
                    Program.KillRunningNet32();
                    Thread.Sleep(400);

                    SetStatus("در حال کپی فایل اجرایی Net32...", 35);
                    if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);

                    string targetExe = Path.Combine(targetDir, "Net32.exe");
                    using (Stream res = Assembly.GetExecutingAssembly().GetManifestResourceStream("Net32.exe"))
                    {
                        if (res == null) throw new Exception("فایل Net32.exe داخل نصب‌کننده یافت نشد.");
                        using (FileStream fs = new FileStream(targetExe, FileMode.Create, FileAccess.Write))
                        {
                            res.CopyTo(fs);
                        }
                    }

                    // Copy uninstaller executable into Program Files\Net32\Uninstall.exe
                    string uninstExe = Path.Combine(targetDir, "Uninstall.exe");
                    try { File.Copy(Application.ExecutablePath, uninstExe, true); } catch { }

                    SetStatus("در حال ساخت شورتکات‌ها...", 60);
                    string startMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "Net32");
                    if (!Directory.Exists(startMenuDir)) Directory.CreateDirectory(startMenuDir);
                    Program.CreateShortcut(Path.Combine(startMenuDir, "Net32.lnk"), targetExe, "دستیار هوشمند شبکه محلی Net32");

                    if (wantDesktop)
                    {
                        string desk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "Net32.lnk");
                        Program.CreateShortcut(desk, targetExe, "دستیار هوشمند شبکه محلی Net32");
                    }

                    SetStatus("در حال ثبت در لیست برنامه‌های ویندوز (Control Panel)...", 75);
                    using (RegistryKey key = Registry.LocalMachine.CreateSubKey(Program.UninstallRegKey))
                    {
                        if (key != null)
                        {
                            key.SetValue("DisplayName", "Net32 — دستیار هوشمند شبکه محلی");
                            key.SetValue("DisplayVersion", Program.Version);
                            key.SetValue("Publisher", "separ32");
                            key.SetValue("InstallLocation", targetDir);
                            key.SetValue("DisplayIcon", targetExe);
                            key.SetValue("UninstallString", "\"" + uninstExe + "\" --uninstall");
                            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                        }
                    }

                    if (wantAutoStart)
                    {
                        SetStatus("در حال ثبت سرویس پس‌زمینه و اجرای خودکار با ویندوز...", 90);
                        string taskArgs = string.Format(
                            "/Create /TN \"{0}\" /TR \"\\\"{1}\\\" --tray\" /SC ONLOGON /RL HIGHEST /F",
                            Program.TaskName,
                            targetExe);
                        Program.RunCmd("schtasks", taskArgs);
                    }

                    SetStatus("نصب با موفقیت کامل شد!", 100);
                    if (wantLaunch)
                    {
                        Process.Start(targetExe);
                    }

                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        MessageBox.Show(
                            "نصب Net32 v" + Program.Version + " با موفقیت انجام شد!\n\nبرنامه در پس‌زمینه (کنار ساعت ویندوز) فعال می‌ماند تا اشتراک‌ها و درایوهای شما همیشه پایدار بمانند.",
                            "نصب کامل شد",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                        this.Close();
                    });
                }
                catch (Exception ex)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        _btnInstall.Enabled = true;
                        _lblStatus.Text = "خطا در نصب: " + ex.Message;
                        MessageBox.Show("خطا در نصب: " + ex.Message, "خطا", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    });
                }
            });
        }
    }
}
