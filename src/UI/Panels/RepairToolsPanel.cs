using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Net32.Services;

namespace Net32.UI.Panels
{
    public class RepairToolsPanel : DoubleBufferedPanel
    {
        private TextBox _txtWorkgroup;
        private RichTextBox _txtOutput;
        private Label _lblToolDesc;

        public RepairToolsPanel()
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
                "بهینه‌ساز شبکه، اسکنر دستگاه‌ها، تست DNS و مجموعه کامل ریست شبکه",
                "ماوس را روی هر ابزار ببرید تا توضیح دقیق کاربرد آن نمایش داده شود. قبل از تغییرات سنگین می‌توانید با یک کلیک بکاپ بگیرید.");

            // Top: Optimizer + Discovery + Backup + Workgroup
            Panel topCard = Theme.CreateAccentCard(12, Theme.Success);
            topCard.Dock = DockStyle.Top;
            topCard.Height = 104;

            Label lblTopTitle = new Label
            {
                Text = "🚀 ابزارهای بهینه‌سازی، اسکن و مدیریت سریع",
                Font = Theme.FontBodyBold,
                ForeColor = Theme.Success,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 22,
                TextAlign = ContentAlignment.MiddleRight
            };

            FlowLayoutPanel topFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 6, 0, 0)
            };

            topFlow.Controls.Add(MakeRepairBtn(
                "🚀 بهینه‌ساز سرعت و پینگ",
                "optimize",
                Theme.Success,
                "TCP Auto-Tuning، RSS و الگوریتم Nagle را بهینه می‌کند و محدودیت سرعت شبکه ویندوز (NetworkThrottlingIndex) را برمی‌دارد."));

            topFlow.Controls.Add(MakeRepairBtn(
                "⚡ تست بهترین DNS",
                "dnsbench",
                Theme.Teal,
                "سرعت پینگ سرورهای DNS معتبر (Cloudflare، Google، شکن، ۴۰۳، الکترو، رادار) را تست و سریع‌ترین را معرفی می‌کند."));

            topFlow.Controls.Add(MakeRepairBtn(
                "🔎 اسکنر دستگاه‌های شبکه",
                "lanscan",
                Theme.Indigo,
                "تمام کامپیوترها، گوشی‌ها و مودم‌های متصل به شبکه محلی شما را همراه با آی‌پی، نام و پینگ پیدا می‌کند."));

            topFlow.Controls.Add(MakeRepairBtn(
                "🔌 بررسی پورت‌های باز",
                "ports",
                Theme.Purple,
                "وضعیت پورت اشتراک فایل (SMB 445)، پورت‌های Net32 و لیست اتصال‌های فعال TCP را نشان می‌دهد."));

            Button btnBackup = Theme.CreateButton("💾 بکاپ شبکه", Color.FromArgb(71, 85, 105), 115, 36);
            btnBackup.Margin = new Padding(4);
            AttachHoverDesc(btnBackup, "از تمام تنظیمات فعلی آی‌پی، کارت‌های شبکه، Workgroup و پوشه‌های اشتراکی فایل بکاپ JSON می‌گیرد.");
            btnBackup.Click += delegate
            {
                string path = NetworkConfigService.CreateBackup();
                AppendLog("✔ فایل بکاپ با موفقیت ذخیره شد:\n" + path);
            };
            topFlow.Controls.Add(btnBackup);

            topCard.Controls.Add(topFlow);
            topCard.Controls.Add(lblTopTitle);

            // Middle: Full Reset Suite & Workgroup
            Panel toolsCard = Theme.CreateAccentCard(12, Theme.Warning);
            toolsCard.Dock = DockStyle.Top;
            toolsCard.Height = 166;

            Label lblTools = new Label
            {
                Text = "🛠 ابزارهای تعمیر، ریست کامل شبکه (ipconfig / netsh / nbtstat) و تغییر Workgroup",
                Font = Theme.FontBodyBold,
                ForeColor = Theme.AccentHover,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 22,
                TextAlign = ContentAlignment.MiddleRight
            };

            FlowLayoutPanel toolsFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                WrapContents = true,
                Padding = new Padding(0, 6, 0, 0)
            };

            toolsFlow.Controls.Add(MakeRepairBtn("⚡ ریست کامل و جامع شبکه", "fullreset", Theme.Danger,
                "اجرای یکجای تمام دستورات تعمیر شبکه (Flush/Register DNS + NetBIOS + ARP + Winsock + TCP/IP + Renew IP)."));
            toolsFlow.Controls.Add(MakeRepairBtn("پاک‌سازی DNS (flushdns)", "flushdns", Theme.Accent,
                "کش حافظه DNS را خالی می‌کند؛ بسیار مؤثر برای حل مشکل بازنشدن سایت‌ها یا تغییر DNS."));
            toolsFlow.Controls.Add(MakeRepairBtn("ثبت DNS (registerdns)", "registerdns", Theme.Accent,
                "نام این کامپیوتر را مجدداً در شبکه و سرور DNS ثبت می‌کند."));
            toolsFlow.Controls.Add(MakeRepairBtn("تجدید آی‌پی (Renew IP)", "renewip", Theme.Accent,
                "آی‌پی فعلی را آزاد کرده (release) و یک آی‌پی تازه از مودم یا روتر می‌گیرد (renew)."));
            toolsFlow.Controls.Add(MakeRepairBtn("ریست کش NetBIOS", "nbtstat", Theme.Indigo,
                "جدول نام کامپیوترهای شبکه (nbtstat -R / -RR) را تازه می‌کند؛ کلیدی برای دیده‌شدن سیستم‌های ویندوز ۷ تا ۱۱."));
            toolsFlow.Controls.Add(MakeRepairBtn("پاک‌سازی ARP", "cleararp", Theme.Accent,
                "جدول حافظه آدرس‌های سخت‌افزاری (MAC) دستگاه‌های شبکه را پاک‌سازی می‌کند."));
            toolsFlow.Controls.Add(MakeRepairBtn("ریستارت سرویس‌ها", "restartservices", Theme.Success,
                "همه ۱۱ سرویس کلیدی شبکه ویندوز را بررسی و مجدداً راه‌اندازی می‌کند."));
            toolsFlow.Controls.Add(MakeRepairBtn("ریست Winsock / TCP-IP", "tcpip", Theme.Warning,
                "پشته شبکه TCP/IP و Winsock ویندوز را به تنظیمات کارخانه برمی‌گرداند (نیازمند ریستارت)."));

            // Compact inline Workgroup changer + shortcuts
            _txtWorkgroup = Theme.CreateInput(SystemInfoService.GetWorkgroup(), 105);
            _txtWorkgroup.RightToLeft = RightToLeft.No;
            _txtWorkgroup.Margin = new Padding(4, 8, 4, 4);

            Button btnSetWg = Theme.CreateButton("اعمال Workgroup", Color.FromArgb(51, 65, 85), 125, 34);
            btnSetWg.Margin = new Padding(4);
            AttachHoverDesc(btnSetWg, "نام گروه کاری (Workgroup) ویندوز را برای هماهنگی با سایر کامپیوترهای شبکه تغییر می‌دهد.");
            btnSetWg.Click += delegate
            {
                string msg;
                bool ok = NetworkConfigService.SetWorkgroup(_txtWorkgroup.Text.Trim(), out msg);
                AppendLog((ok ? "✔ " : "✖ ") + msg);
                MessageBox.Show(msg, "Workgroup", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            };

            Button btnNcpa = Theme.CreateButton("کارت‌های شبکه ویندوز", Color.FromArgb(51, 65, 85), 145, 34);
            btnNcpa.Margin = new Padding(4);
            AttachHoverDesc(btnNcpa, "پنجره استاندارد Network Connections ویندوز (ncpa.cpl) را باز می‌کند.");
            btnNcpa.Click += delegate { Process.Start("ncpa.cpl"); };

            toolsFlow.Controls.Add(_txtWorkgroup);
            toolsFlow.Controls.Add(btnSetWg);
            toolsFlow.Controls.Add(btnNcpa);

            toolsCard.Controls.Add(toolsFlow);
            toolsCard.Controls.Add(lblTools);

            // Live Hover Description Strip
            Panel descStrip = Theme.CreateCard(8);
            descStrip.Dock = DockStyle.Top;
            descStrip.Height = 40;

            _lblToolDesc = new Label
            {
                Text = "💡 توضیح ابزار: ماوس را روی هر دکمه ببرید تا عملکرد دقیق آن اینجا نمایش داده شود.",
                Font = Theme.FontSmall,
                ForeColor = Theme.AccentHover,
                BackColor = Color.Transparent,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight
            };
            descStrip.Controls.Add(_lblToolDesc);

            // Output Card
            Panel outCard = Theme.CreateCard(10);
            outCard.Dock = DockStyle.Fill;

            _txtOutput = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.BgInput,
                ForeColor = Color.FromArgb(226, 232, 240),
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                Font = Theme.FontMono
            };
            outCard.Controls.Add(_txtOutput);

            this.Controls.Add(outCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            this.Controls.Add(descStrip);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            this.Controls.Add(toolsCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            this.Controls.Add(topCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            this.Controls.Add(helpBanner);
        }

        private void AttachHoverDesc(Control c, string description)
        {
            c.MouseEnter += delegate
            {
                _lblToolDesc.Text = "💡 " + description;
            };
        }

        private Button MakeRepairBtn(string text, string actionKey, Color color, string description)
        {
            Button btn = Theme.CreateButton(text, color, 168, 36);
            btn.Margin = new Padding(4);
            btn.Font = Theme.FontSmall;
            AttachHoverDesc(btn, description);
            btn.Click += delegate
            {
                btn.Enabled = false;
                AppendLog("▶ در حال اجرا: " + text + " ...");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string output = NetworkConfigService.RunQuickRepair(actionKey);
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
            _txtOutput.AppendText(string.Format("[{0:HH:mm:ss}] {1}{2}", DateTime.Now, text, Environment.NewLine));
            _txtOutput.ScrollToCaret();
        }
    }
}
