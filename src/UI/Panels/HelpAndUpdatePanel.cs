using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Net32.Models;
using Net32.Services;

namespace Net32.UI.Panels
{
    public class HelpAndUpdatePanel : DoubleBufferedPanel
    {
        private Label _lblUpdateStatus;
        private Button _btnCheckUpdate;
        private Button _btnInstallUpdate;
        private ProgressBar _updateProgress;
        private RichTextBox _txtGuide;
        private UpdateInfo _lastUpdateInfo;

        public HelpAndUpdatePanel()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Theme.BgMain;
            this.Padding = new Padding(16);
            this.RightToLeft = RightToLeft.Yes;

            BuildUI();
            ShowTopic("win7");
        }

        private void BuildUI()
        {
            // GitHub Auto-Update Card
            Panel updateCard = Theme.CreateCard(14);
            updateCard.Dock = DockStyle.Top;
            updateCard.Height = 148;

            Label lblUpdTitle = new Label
            {
                Text = string.Format("بروزرسانی خودکار از گیت‌هاب  |  نسخه فعلی: v{0}", AppInfo.Version),
                Font = Theme.FontSubtitle,
                ForeColor = Theme.AccentHover,
                Dock = DockStyle.Top,
                Height = 26,
                TextAlign = ContentAlignment.MiddleRight
            };

            _lblUpdateStatus = new Label
            {
                Text = "برای بررسی انتشار نسخه جدید در مخزن گیت‌هاب (separ32/Net32)، روی دکمه بررسی کلیک کنید.",
                Font = Theme.FontBody,
                ForeColor = Theme.TextPrimary,
                Dock = DockStyle.Top,
                Height = 32,
                TextAlign = ContentAlignment.MiddleRight
            };

            FlowLayoutPanel updButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 42,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 4, 0, 0)
            };

            _btnCheckUpdate = Theme.CreateButton("🔄 بررسی بروزرسانی از گیت‌هاب", Theme.Accent, 210, 34);
            _btnCheckUpdate.Click += delegate(object s, EventArgs e) { CheckUpdateAsync(); };

            _btnInstallUpdate = Theme.CreateButton("⬇ دانلود و نصب نسخه جدید", Theme.Accent, 195, 34);
            _btnInstallUpdate.Enabled = false;
            _btnInstallUpdate.Click += delegate(object s, EventArgs e) { InstallUpdateAsync(); };

            Button btnOpenRepo = Theme.CreateButton("🌐 صفحه گیت‌هاب پروژه", Theme.BgCardHover, 165, 34);
            btnOpenRepo.Click += delegate(object s, EventArgs e) { Process.Start(AppInfo.GitHubRepoUrl); };

            updButtons.Controls.Add(_btnCheckUpdate);
            updButtons.Controls.Add(_btnInstallUpdate);
            updButtons.Controls.Add(btnOpenRepo);

            _updateProgress = new ProgressBar { Dock = DockStyle.Bottom, Height = 12, Minimum = 0, Maximum = 100 };

            updateCard.Controls.Add(_updateProgress);
            updateCard.Controls.Add(updButtons);
            updateCard.Controls.Add(_lblUpdateStatus);
            updateCard.Controls.Add(lblUpdTitle);

            // Guide Card
            Panel guideCard = Theme.CreateCard(12);
            guideCard.Dock = DockStyle.Fill;

            FlowLayoutPanel topicBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 42,
                FlowDirection = FlowDirection.RightToLeft
            };

            topicBar.Controls.Add(MakeTopicBtn("ویندوز 7 با 10/11 (24H2)", "win7", Theme.BgCardHover));
            topicBar.Controls.Add(MakeTopicBtn("لن+وایرلس و وایرلس+وایرلس", "wifi", Theme.BgCardHover));
            topicBar.Controls.Add(MakeTopicBtn("اشتراک اینترنت (ICS)", "ics", Theme.Accent));
            topicBar.Controls.Add(MakeTopicBtn("کابل لن مستقیم", "cable", Theme.BgCardHover));
            topicBar.Controls.Add(MakeTopicBtn("خطاهای رایج شبکه", "errors", Theme.BgCardHover));

            _txtGuide = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.BgInput,
                ForeColor = Theme.TextPrimary,
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                Font = Theme.FontBody,
                RightToLeft = RightToLeft.Yes
            };

            guideCard.Controls.Add(_txtGuide);
            guideCard.Controls.Add(topicBar);

            this.Controls.Add(guideCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 12 });
            this.Controls.Add(updateCard);
        }

        private Button MakeTopicBtn(string title, string key, Color color)
        {
            Button b = Theme.CreateButton(title, color, 150, 32);
            b.Margin = new Padding(4);
            b.Click += delegate(object s, EventArgs e) { ShowTopic(key); };
            return b;
        }

        private void ShowTopic(string key)
        {
            if (key == "win7")
            {
                _txtGuide.Text =
                    "📘 راهنمای حل کامل مشکل شبکه بین ویندوز 7 و ویندوز 10/11\r\n" +
                    "════════════════════════════════════════════════════════\r\n\r\n" +
                    "چرا ویندوز 7 و ویندوز 10/11 به راحتی به هم وصل نمی‌شوند؟\r\n" +
                    "1. ویندوز 10 و 11 به صورت پیش‌فرض ورود مهمان بدون رمز (Insecure Guest Auth) را مسدود می‌کنند.\r\n" +
                    "2. در ویندوز 11 نسخه 24H2 الزام SMB Signing (RequireSecuritySignature) باعث خطای «رمز عبور اشتباه» یا 0x80070035 می‌شود.\r\n" +
                    "3. سرویس‌های Function Discovery و lmhosts در ویندوز 10/11 خاموش هستند و سیستم در Network دیده نمی‌شود.\r\n\r\n" +
                    "✅ راه‌حل سریع با Net32:\r\n" +
                    "• نرم‌افزار Net32 را روی هر دو سیستم (هم ویندوز 7 و هم ویندوز 10/11) اجرا کنید.\r\n" +
                    "• در هر دو سیستم وارد تب «چک‌لیست و رفع مشکل» شوید و دکمه «رفع خودکار همه موارد» را بزنید.\r\n" +
                    "• مطمئن شوید نام Workgroup هر دو سیستم یکسان (مثلاً WORKGROUP) است.\r\n" +
                    "• سپس در تب «ارتباط با سیستم مقابل»، روی «تست کامل» بزنید تا پینگ و پورت 445 تایید شود.\r\n" +
                    "• برای دسترسی سریع به فایل‌ها از آدرس \\\\آی‌پی-سیستم-مقابل استفاده کنید (یا مستقیم از طریق ارسال فایل Net32 فایل بفرستید).";
            }
            else if (key == "wifi")
            {
                _txtGuide.Text =
                    "📶 راهنمای ترکیب لن + وایرلس و وایرلس + وایرلس\r\n" +
                    "════════════════════════════════════════════════════════\r\n\r\n" +
                    "1. ترکیب لن + وایرلس (یک سیستم با کابل لن و سیستم دیگر با وای‌فای):\r\n" +
                    "  • اگر هر دو به یک مودم/روتر وصل هستند: مطمئن شوید گزینه AP Isolation یا Client Isolation در پنل مودم خاموش باشد.\r\n" +
                    "  • اگر اینترنت روی وای‌فای لپ‌تاپ است و می‌خواهید با کابل لن به سیستم دوم بدهید: از تب «آی‌پی، وایرلس و ICS»، منبع را Wi-Fi و مقصد را Ethernet انتخاب و ICS را فعال کنید.\r\n" +
                    "  • اگر اینترنت روی کابل لن است و می‌خواهید با وای‌فای شیر کنید: از بخش «هات‌اسپات وایرلس» در همان تب استفاده کنید.\r\n\r\n" +
                    "2. ترکیب وایرلس + وایرلس (هر دو سیستم روی وای‌فای):\r\n" +
                    "  • هر دو سیستم باید به یک SSID (یا هات‌اسپات یکدیگر) متصل باشند و پروفایل وای‌فای هر دو روی Private باشد.\r\n" +
                    "  • اگر سیستم‌ها همدیگر را پینگ نمی‌کنند ولی اینترنت دارند، 90٪ علتش روشن‌بودن AP Isolation در مودم یا فایروال ICMP است.\r\n" +
                    "  • در تب «سرویس‌های شبکه» مطمئن شوید سرویس WlanSvc در حال اجرا است.";
            }
            else if (key == "ics")
            {
                _txtGuide.Text =
                    "🌐 راهنمای گام‌به‌گام اشتراک‌گذاری اینترنت (ICS)\r\n" +
                    "════════════════════════════════════════════════════════\r\n\r\n" +
                    "مرحله 1 — روی سیستم سرور (سیستمی که اینترنت دارد):\r\n" +
                    "1. در ویزارد Net32 نقش «سرور» را انتخاب کنید.\r\n" +
                    "2. وارد تب «آی‌پی و اشتراک اینترنت (ICS)» شوید.\r\n" +
                    "3. در بخش ICS، کارت دارای اینترنت (مثلاً Wi-Fi) و کارت متصل به سیستم دیگر (مثلاً Ethernet) را انتخاب و «فعال‌سازی ICS» را بزنید.\r\n" +
                    "4. ویندوز به صورت خودکار آی‌پی کارت لن سرور را روی 192.168.137.1 تنظیم می‌کند.\r\n\r\n" +
                    "مرحله 2 — روی سیستم کلاینت:\r\n" +
                    "1. وارد تب «آی‌پی و اشتراک اینترنت» شوید.\r\n" +
                    "2. کارت لن را انتخاب کنید و روی «پریست کلاینت (192.168.137.2)» و سپس «اعمال آی‌پی ثابت» بزنید.\r\n" +
                    "3. این کار Gateway را روی 192.168.137.1 و DNS را روی 8.8.8.8 تنظیم می‌کند و اینترنت کلاینت وصل می‌شود!";
            }
            else if (key == "cable")
            {
                _txtGuide.Text =
                    "🔌 راهنمای اتصال مستقیم دو کامپیوتر با کابل لن (بدون مودم)\r\n" +
                    "════════════════════════════════════════════════════════\r\n\r\n" +
                    "وقتی دو سیستم را مستقیم با یک کابل شبکه به هم وصل می‌کنید، مودمی وجود ندارد که آی‌پی بدهد (DHCP نیست).\r\n" +
                    "بنابراین ویندوز آی‌پی 169.254.x.x می‌گیرد و ارتباط برقرار نمی‌شود.\r\n\r\n" +
                    "✅ راه‌حل در 30 ثانیه:\r\n" +
                    "• روی سیستم اول: در تب «آی‌پی و اشتراک اینترنت» کارت Ethernet را انتخاب کرده و «پریست سرور (192.168.137.1)» را اعمال کنید.\r\n" +
                    "• روی سیستم دوم: کارت Ethernet را انتخاب کرده و «پریست کلاینت (192.168.137.2)» را اعمال کنید.\r\n" +
                    "• در تب «چک‌لیست» هر دو سیستم «رفع خودکار همه موارد» را بزنید.\r\n" +
                    "• حالا سرعت انتقال تا 1000 مگابیت بر ثانیه (کابل گیگابیتی) در اختیار شماست!";
            }
            else
            {
                _txtGuide.Text =
                    "⚠ راهنمای رفع خطاهای رایج شبکه ویندوز\r\n" +
                    "════════════════════════════════════════════════════════\r\n\r\n" +
                    "• خطای Request Timed Out در پینگ:\r\n" +
                    "  دلیل: فایروال ویندوز پاسخ ICMP را بسته یا رنج IP دو سیستم متفاوت است.\r\n" +
                    "  راه‌حل: فعال‌سازی «مجوز پاسخ به پینگ» در چک‌لیست Net32.\r\n\r\n" +
                    "• خطای 0x80070035 (The network path was not found):\r\n" +
                    "  دلیل: پورت 445 در فایروال بسته است یا پروفایل شبکه روی Public قرار دارد.\r\n" +
                    "  راه‌حل: اصلاح «پروفایل Private» و «پورت SMB 445» در چک‌لیست.\r\n\r\n" +
                    "• خطای Organization's security policies block unauthenticated guest access:\r\n" +
                    "  دلیل: محدودیت امنیتی ویندوز 10/11 هنگام اتصال به ویندوز 7.\r\n" +
                    "  راه‌حل: اصلاح گزینه «AllowInsecureGuestAuth» در چک‌لیست Net32.\r\n\r\n" +
                    "• خطای Access is Denied هنگام باز کردن پوشه اشتراکی:\r\n" +
                    "  دلیل: مجوز NTFS پوشه برای Everyone تنظیم نشده یا Password Protected Sharing روشن است.\r\n" +
                    "  راه‌حل: پوشه را از طریق تب «اشتراک فایل» در Net32 دوباره به اشتراک بگذارید.";
            }
        }

        public void CheckUpdateAsync()
        {
            _btnCheckUpdate.Enabled = false;
            _btnInstallUpdate.Enabled = false;
            _lblUpdateStatus.Text = "در حال ارتباط با گیت‌هاب (TLS 1.2) و بررسی آخرین نسخه...";
            _lblUpdateStatus.ForeColor = Theme.AccentHover;

            ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateInfo info = UpdateService.CheckForUpdates();
                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        _lastUpdateInfo = info;
                        _btnCheckUpdate.Enabled = true;

                        if (!string.IsNullOrEmpty(info.ErrorMessage))
                        {
                            _lblUpdateStatus.Text = info.ErrorMessage;
                            _lblUpdateStatus.ForeColor = Theme.Warning;
                        }
                        else if (info.UpdateAvailable)
                        {
                            _lblUpdateStatus.Text = string.Format("🎉 نسخه جدید v{0} در گیت‌هاب موجود است! (نسخه فعلی: v{1})", info.LatestVersion, info.CurrentVersion);
                            _lblUpdateStatus.ForeColor = Theme.Success;
                            _btnInstallUpdate.Enabled = !string.IsNullOrEmpty(info.DownloadUrl);
                            if (!string.IsNullOrEmpty(info.ReleaseNotes))
                            {
                                _txtGuide.Text = "تغییرات نسخه جدید v" + info.LatestVersion + ":\r\n\r\n" + info.ReleaseNotes;
                            }
                        }
                        else
                        {
                            _lblUpdateStatus.Text = string.Format("✔ شما از آخرین نسخه Net32 (v{0}) استفاده می‌کنید.", info.CurrentVersion);
                            _lblUpdateStatus.ForeColor = Theme.Success;
                        }
                    });
                }
            });
        }

        private void InstallUpdateAsync()
        {
            if (_lastUpdateInfo == null) return;
            _btnInstallUpdate.Enabled = false;
            _btnCheckUpdate.Enabled = false;
            _lblUpdateStatus.Text = "در حال دانلود نسخه جدید از گیت‌هاب...";

            ThreadPool.QueueUserWorkItem(delegate
            {
                string msg;
                bool ok = UpdateService.DownloadAndApplyUpdate(_lastUpdateInfo, delegate(int pct)
                {
                    if (!this.IsDisposed && this.IsHandleCreated)
                    {
                        this.BeginInvoke((MethodInvoker)delegate
                        {
                            _updateProgress.Value = Math.Min(100, Math.Max(0, pct));
                            _lblUpdateStatus.Text = string.Format("در حال دانلود بروزرسانی: {0}%", pct);
                        });
                    }
                }, out msg);

                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        MessageBox.Show(msg, ok ? "بروزرسانی آماده است" : "خطا", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                        if (ok)
                        {
                            Application.Exit();
                        }
                        else
                        {
                            _btnCheckUpdate.Enabled = true;
                            _btnInstallUpdate.Enabled = true;
                        }
                    });
                }
            });
        }
    }
}
