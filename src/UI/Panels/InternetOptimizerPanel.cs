using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Net32.Services;

namespace Net32.UI.Panels
{
    public class InternetOptimizerPanel : DoubleBufferedPanel
    {
        private RichTextBox _txtOutput;
        private Label _lblDesc;

        public InternetOptimizerPanel()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Theme.BgMain;
            this.Padding = new Padding(14);
            this.RightToLeft = RightToLeft.Yes;

            BuildUI();
        }

        private void BuildUI()
        {
            Panel helpBanner = Theme.CreateHelpBanner(
                "بخش اختصاصی بهینه‌سازی سرعت اینترنت (دانلود و آپلود)",
                "این بخش کاملاً مجزا از تنظیمات شبکه محلی (LAN/SMB/Workgroup) است و فقط پارامترهای اینترنت، دانلود و آپلود را بهینه می‌کند.");

            // Dedicated Internet Speed Boost Card
            Panel boostCard = Theme.CreateCard(14);
            boostCard.Dock = DockStyle.Top;
            boostCard.Height = 128;

            Label lblTitle = new Label
            {
                Text = "بهینه‌سازی اختصاصی دانلود و آپلود اینترنت",
                Font = Theme.FontSubtitle,
                ForeColor = Theme.TextPrimary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 24,
                TextAlign = ContentAlignment.MiddleRight
            };

            Label lblSub = new Label
            {
                Text = "آزادسازی پهنای‌باند QoS، فعال‌سازی کنترل ازدحام CUBIC/CTCP، توقف مصرف پس‌زمینه آپدیت P2P ویندوز و بهینه‌سازی دانلود چندرشته‌ای.",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 22,
                TextAlign = ContentAlignment.MiddleRight
            };

            FlowLayoutPanel btnFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                WrapContents = true,
                Padding = new Padding(0, 8, 0, 0)
            };

            btnFlow.Controls.Add(MakeActionBtn(
                "بهینه‌سازی کامل دانلود و آپلود",
                "internetboost",
                Theme.Accent,
                215,
                "تمام تنظیمات تخصصی افزایش سرعت دانلود و آپلود اینترنت (QoS، CUBIC/CTCP، Delivery Optimization، MaxUserPort و Flush DNS) را اعمال می‌کند."));

            btnFlow.Controls.Add(MakeActionBtn(
                "تست بهترین DNS اینترنت",
                "dnsbench",
                Theme.BgCardHover,
                165,
                "سرعت پینگ سرورهای DNS معتبر (Cloudflare، Google، شکن، ۴۰۳، الکترو، رادار) را تست کرده و سریع‌ترین را مشخص می‌کند."));

            btnFlow.Controls.Add(MakeActionBtn(
                "پاک‌سازی کش DNS",
                "flushdns",
                Theme.BgCardHover,
                135,
                "کش حافظه DNS سیستم را خالی می‌کند تا باز شدن سایت‌ها و شروع دانلود سریع‌تر شود."));

            btnFlow.Controls.Add(MakeCustomBtn(
                "تست پینگ اینترنت",
                Theme.BgCardHover,
                135,
                "پینگ زنده به سرورهای 1.1.1.1 و 8.8.8.8 را برای بررسی پایداری اینترنت اندازه‌گیری می‌کند.",
                delegate
                {
                    CommandResult r1 = CommandRunner.Run("ping", "-n 4 1.1.1.1");
                    CommandResult r2 = CommandRunner.Run("ping", "-n 4 8.8.8.8");
                    return "=== تست پینگ 1.1.1.1 (Cloudflare) ===\r\n" + r1.StdOut +
                           "\r\n=== تست پینگ 8.8.8.8 (Google) ===\r\n" + r2.StdOut;
                }));

            btnFlow.Controls.Add(MakeCustomBtn(
                "بازگردانی به پیش‌فرض ویندوز",
                Theme.BgCardHover,
                175,
                "تنظیمات TCP اینترنت و QoS را به حالت استاندارد اولیه ویندوز برمی‌گرداند.",
                delegate
                {
                    CommandRunner.Run("netsh", "int tcp set global autotuninglevel=normal");
                    CommandRunner.Run("netsh", "int tcp set global timestamps=disabled");
                    try
                    {
                        using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Windows\Psched", true))
                        {
                            if (k != null) k.DeleteValue("NonBestEffortLimit", false);
                        }
                        using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", true))
                        {
                            if (k != null) k.DeleteValue("DODownloadMode", false);
                        }
                    }
                    catch { }
                    return "✔ تنظیمات بهینه‌سازی سرعت اینترنت به حالت پیش‌فرض ویندوز بازگردانده شد.";
                }));

            boostCard.Controls.Add(btnFlow);
            boostCard.Controls.Add(lblSub);
            boostCard.Controls.Add(lblTitle);

            // Clean Hover Info Strip
            Panel descStrip = Theme.CreateCard(8);
            descStrip.Dock = DockStyle.Top;
            descStrip.Height = 36;

            _lblDesc = new Label
            {
                Text = "توضیح: ماوس را روی هر دکمه ببرید تا عملکرد دقیق آن نمایش داده شود.",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight
            };
            descStrip.Controls.Add(_lblDesc);

            // Output Log Card
            Panel outCard = Theme.CreateCard(10);
            outCard.Dock = DockStyle.Fill;

            _txtOutput = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.BgInput,
                ForeColor = Theme.TextPrimary,
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                Font = Theme.FontBody,
                RightToLeft = RightToLeft.Yes
            };
            Theme.ApplyDarkScrollbars(_txtOutput);
            _txtOutput.Text = "آماده برای بهینه‌سازی اختصاصی سرعت اینترنت (دانلود و آپلود).\r\nتنظیمات شبکه محلی، Workgroup، فایروال و پوشه‌های اشتراکی در این بخش تغییر نمی‌کنند.";
            outCard.Controls.Add(_txtOutput);

            this.Controls.Add(outCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            this.Controls.Add(descStrip);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            this.Controls.Add(boostCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            this.Controls.Add(helpBanner);
        }

        private Button MakeActionBtn(string text, string actionKey, Color color, int width, string description)
        {
            return MakeCustomBtn(text, color, width, description, delegate
            {
                return NetworkConfigService.RunQuickRepair(actionKey);
            });
        }

        private Button MakeCustomBtn(string text, Color color, int width, string description, Func<string> worker)
        {
            Button btn = Theme.CreateButton(text, color, width, 36);
            btn.Margin = new Padding(4);
            btn.Font = Theme.FontSmall;
            btn.MouseEnter += delegate { _lblDesc.Text = description; };
            btn.Click += delegate
            {
                btn.Enabled = false;
                AppendLog("در حال اجرا: " + text + " ...");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string output = worker();
                    if (!this.IsDisposed && this.IsHandleCreated)
                    {
                        this.BeginInvoke((MethodInvoker)delegate
                        {
                            AppendLog(string.IsNullOrEmpty(output) ? "✔ با موفقیت انجام شد." : output);
                            btn.Enabled = true;
                        });
                    }
                });
            };
            return btn;
        }

        private void AppendLog(string text)
        {
            if (_txtOutput.Text.StartsWith("آماده برای بهینه‌سازی")) _txtOutput.Clear();
            _txtOutput.AppendText(string.Format("[{0:HH:mm:ss}] {1}{2}", DateTime.Now, text, Environment.NewLine));
            _txtOutput.ScrollToCaret();
        }
    }
}
