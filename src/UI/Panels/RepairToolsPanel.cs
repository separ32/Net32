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

        public RepairToolsPanel()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Theme.BgMain;
            this.Padding = new Padding(16);
            this.RightToLeft = RightToLeft.Yes;

            BuildUI();
        }

        private void BuildUI()
        {
            Panel helpBanner = Theme.CreateHelpBanner(
                "ابزارهای تعمیر شبکه، تغییر Workgroup و پشتیبان‌گیری",
                "قبل از تغییرات سنگین می‌توانید از تنظیمات فعلی شبکه بکاپ بگیرید. ابزارهای زیر مشکلات کش DNS، آی‌پی، ARP و سرویس‌های ویندوز را در چند ثانیه برطرف می‌کنند.");

            // Backup & Workgroup Card
            Panel topCard = Theme.CreateCard(14);
            topCard.Dock = DockStyle.Top;
            topCard.Height = 96;

            FlowLayoutPanel topFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 12, 0, 0)
            };

            Button btnBackup = Theme.CreateButton("💾 بکاپ تنظیمات شبکه", Theme.Success, 175, 36);
            btnBackup.Click += delegate(object s, EventArgs e)
            {
                string path = NetworkConfigService.CreateBackup();
                AppendLog("✔ فایل بکاپ با موفقیت ذخیره شد:\n" + path);
            };

            Button btnOpenBackup = Theme.CreateButton("📂 پوشه بکاپ‌ها", Color.FromArgb(71, 85, 105), 130, 36);
            btnOpenBackup.Click += delegate(object s, EventArgs e)
            {
                Process.Start("explorer.exe", AppInfo.BackupDirectory);
            };

            Label lblWg = new Label
            {
                Text = "تغییر Workgroup:",
                Font = Theme.FontBodyBold,
                ForeColor = Theme.TextPrimary,
                AutoSize = true,
                Padding = new Padding(12, 8, 6, 0)
            };

            _txtWorkgroup = Theme.CreateInput(SystemInfoService.GetWorkgroup(), 130);
            _txtWorkgroup.RightToLeft = RightToLeft.No;

            Button btnSetWg = Theme.CreateButton("اعمال Workgroup", Theme.Accent, 135, 36);
            btnSetWg.Click += delegate(object s, EventArgs e)
            {
                string msg;
                bool ok = NetworkConfigService.SetWorkgroup(_txtWorkgroup.Text.Trim(), out msg);
                AppendLog((ok ? "✔ " : "✖ ") + msg);
                MessageBox.Show(msg, "Workgroup", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            };

            topFlow.Controls.Add(btnBackup);
            topFlow.Controls.Add(btnOpenBackup);
            topFlow.Controls.Add(lblWg);
            topFlow.Controls.Add(_txtWorkgroup);
            topFlow.Controls.Add(btnSetWg);

            topCard.Controls.Add(topFlow);

            // Quick Repair Buttons Card
            Panel toolsCard = Theme.CreateAccentCard(14, Theme.Warning);
            toolsCard.Dock = DockStyle.Top;
            toolsCard.Height = 190;

            Label lblTools = new Label
            {
                Text = "مجموعه کامل دستورات ipconfig / netsh / nbtstat و ریست شبکه",
                Font = Theme.FontSubtitle,
                ForeColor = Theme.AccentHover,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 26,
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

            toolsFlow.Controls.Add(MakeRepairBtn("⚡ ریست کامل و جامع شبکه", "fullreset", Theme.Purple));
            toolsFlow.Controls.Add(MakeRepairBtn("نمایش کامل (ipconfig /all)", "ipconfigall", Theme.Accent));
            toolsFlow.Controls.Add(MakeRepairBtn("پاک‌سازی کش DNS (flushdns)", "flushdns", Theme.Accent));
            toolsFlow.Controls.Add(MakeRepairBtn("ثبت مجدد DNS (registerdns)", "registerdns", Theme.Accent));
            toolsFlow.Controls.Add(MakeRepairBtn("تجدید آی‌پی (release/renew)", "renewip", Theme.Accent));
            toolsFlow.Controls.Add(MakeRepairBtn("ریست کش NetBIOS (nbtstat)", "nbtstat", Theme.Indigo));
            toolsFlow.Controls.Add(MakeRepairBtn("پاک‌سازی جدول ARP", "cleararp", Theme.Accent));
            toolsFlow.Controls.Add(MakeRepairBtn("ریستارت همه سرویس‌های شبکه", "restartservices", Theme.Success));
            toolsFlow.Controls.Add(MakeRepairBtn("ریست Winsock", "winsock", Theme.Warning));
            toolsFlow.Controls.Add(MakeRepairBtn("ریست کامل TCP/IP (v4/v6)", "tcpip", Theme.Danger));

            Button btnNcpa = Theme.CreateButton("باز کردن Network Connections", Color.FromArgb(71, 85, 105), 195, 36);
            btnNcpa.Margin = new Padding(4);
            btnNcpa.Click += delegate(object s, EventArgs e) { Process.Start("ncpa.cpl"); };
            toolsFlow.Controls.Add(btnNcpa);

            toolsCard.Controls.Add(toolsFlow);
            toolsCard.Controls.Add(lblTools);

            // Log Output Card
            Panel outCard = Theme.CreateCard(10);
            outCard.Dock = DockStyle.Fill;

            Label lblOut = new Label
            {
                Text = "خروجی اجرای دستورات:",
                Font = Theme.FontBodyBold,
                ForeColor = Theme.TextSecondary,
                Dock = DockStyle.Top,
                Height = 24,
                TextAlign = ContentAlignment.MiddleRight
            };

            _txtOutput = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.BgInput,
                ForeColor = Theme.TextPrimary,
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                Font = Theme.FontMono
            };

            outCard.Controls.Add(_txtOutput);
            outCard.Controls.Add(lblOut);

            this.Controls.Add(outCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            this.Controls.Add(toolsCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            this.Controls.Add(topCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            this.Controls.Add(helpBanner);
        }

        private Button MakeRepairBtn(string text, string actionKey, Color color)
        {
            Button btn = Theme.CreateButton(text, color, 195, 36);
            btn.Margin = new Padding(4);
            btn.Click += delegate(object s, EventArgs e)
            {
                btn.Enabled = false;
                AppendLog("در حال اجرا: " + text + " ...");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string output = NetworkConfigService.RunQuickRepair(actionKey);
                    if (!this.IsDisposed && this.IsHandleCreated)
                    {
                        this.BeginInvoke((MethodInvoker)delegate
                        {
                            AppendLog(string.IsNullOrEmpty(output) ? "✔ انجام شد." : output);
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
