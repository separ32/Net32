using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Net32.Models;
using Net32.Services;

namespace Net32.UI.Panels
{
    public class DashboardPanel : DoubleBufferedPanel
    {
        private readonly AppConfig _config;
        private readonly Action<string> _navigate;
        private readonly Action _openWizard;

        private Label _lblScenario;
        private Label _lblOs;
        private Label _lblIp;
        private Label _lblWorkgroup;
        private Label _lblInternet;
        private Label _lblAdmin;
        private Label _lblWin7Tip;

        public DashboardPanel(AppConfig config, Action<string> navigate, Action openWizard)
        {
            _config = config;
            _navigate = navigate;
            _openWizard = openWizard;

            this.Dock = DockStyle.Fill;
            this.BackColor = Theme.BgMain;
            this.Padding = new Padding(18);
            this.AutoScroll = true;
            this.RightToLeft = RightToLeft.Yes;

            BuildUI();
            RefreshSystemSummary();
        }

        private void BuildUI()
        {
            Panel helpBanner = Theme.CreateHelpBanner(
                "نقطه شروع کار با Net32",
                "برای بهترین نتیجه، نرم‌افزار Net32 را روی هر دو سیستم نصب و اجرا کنید. ابتدا چک‌لیست رفع مشکل را بزنید و سپس از بخش «ارتباط با سیستم مقابل» پینگ، اینترنت و فایل را تست کنید.");

            // Scenario Card
            Panel scenarioCard = Theme.CreateCard(16);
            scenarioCard.Dock = DockStyle.Top;
            scenarioCard.Height = 90;

            Button btnChangeWizard = Theme.CreateButton("تغییر سناریو (ویزارد)", Theme.Accent, 175, 38);
            btnChangeWizard.Location = new Point(16, 26);
            btnChangeWizard.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            btnChangeWizard.Click += delegate(object s, EventArgs e) { if (_openWizard != null) _openWizard(); };

            Label lblScenHeader = new Label();
            lblScenHeader.Text = "سناریوی فعال این سیستم:";
            lblScenHeader.Font = Theme.FontSmall;
            lblScenHeader.ForeColor = Theme.TextSecondary;
            lblScenHeader.Dock = DockStyle.Top;
            lblScenHeader.Height = 22;
            lblScenHeader.TextAlign = ContentAlignment.MiddleRight;

            _lblScenario = new Label();
            _lblScenario.Text = AppConfig.GetScenarioTitle(_config.Scenario);
            _lblScenario.Font = Theme.FontTitle;
            _lblScenario.ForeColor = Theme.AccentHover;
            _lblScenario.Dock = DockStyle.Top;
            _lblScenario.Height = 34;
            _lblScenario.TextAlign = ContentAlignment.MiddleRight;

            scenarioCard.Controls.Add(_lblScenario);
            scenarioCard.Controls.Add(lblScenHeader);
            scenarioCard.Controls.Add(btnChangeWizard);
            btnChangeWizard.BringToFront();

            // Spacer
            Panel sp1 = new Panel { Dock = DockStyle.Top, Height = 12 };

            // System Info Card
            Panel sysCard = Theme.CreateCard(16);
            sysCard.Dock = DockStyle.Top;
            sysCard.Height = 160;

            Label lblSysHeader = new Label();
            lblSysHeader.Text = "مشخصات شبکه و سیستم فعلی";
            lblSysHeader.Font = Theme.FontSubtitle;
            lblSysHeader.ForeColor = Theme.TextPrimary;
            lblSysHeader.Dock = DockStyle.Top;
            lblSysHeader.Height = 28;
            lblSysHeader.TextAlign = ContentAlignment.MiddleRight;

            TableLayoutPanel infoGrid = new TableLayoutPanel();
            infoGrid.Dock = DockStyle.Fill;
            infoGrid.ColumnCount = 2;
            infoGrid.RowCount = 3;
            infoGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            infoGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            infoGrid.RightToLeft = RightToLeft.Yes;

            _lblOs = CreateInfoLabel("سیستم‌عامل: ...");
            _lblIp = CreateInfoLabel("آی‌پی شبکه محلی: ...");
            _lblWorkgroup = CreateInfoLabel("گروه کاری (Workgroup): ...");
            _lblInternet = CreateInfoLabel("وضعیت اینترنت: در حال بررسی...");
            _lblAdmin = CreateInfoLabel("سطح دسترسی: ...");
            _lblWin7Tip = CreateInfoLabel("سرویس ارتباط Net32: فعال (پورت 43232-43234)");
            _lblWin7Tip.ForeColor = Theme.Success;

            infoGrid.Controls.Add(_lblOs, 0, 0);
            infoGrid.Controls.Add(_lblIp, 1, 0);
            infoGrid.Controls.Add(_lblWorkgroup, 0, 1);
            infoGrid.Controls.Add(_lblInternet, 1, 1);
            infoGrid.Controls.Add(_lblAdmin, 0, 2);
            infoGrid.Controls.Add(_lblWin7Tip, 1, 2);

            sysCard.Controls.Add(infoGrid);
            sysCard.Controls.Add(lblSysHeader);

            Panel sp2 = new Panel { Dock = DockStyle.Top, Height = 12 };

            // Quick Actions Card
            Panel actionsCard = Theme.CreateCard(16);
            actionsCard.Dock = DockStyle.Top;
            actionsCard.Height = 210;

            Label lblActHeader = new Label();
            lblActHeader.Text = "دسترسی سریع به ابزارهای اصلی";
            lblActHeader.Font = Theme.FontSubtitle;
            lblActHeader.ForeColor = Theme.TextPrimary;
            lblActHeader.Dock = DockStyle.Top;
            lblActHeader.Height = 30;
            lblActHeader.TextAlign = ContentAlignment.MiddleRight;

            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Dock = DockStyle.Fill;
            flow.FlowDirection = FlowDirection.RightToLeft;
            flow.WrapContents = true;
            flow.Padding = new Padding(0, 8, 0, 0);

            flow.Controls.Add(CreateQuickActionButton("✔ چک‌لیست و رفع مشکل ویندوز 7 تا 11", Theme.Success, "checklist"));
            flow.Controls.Add(CreateQuickActionButton("🔗 ارتباط با سیستم مقابل (پینگ/نت/فایل)", Theme.Accent, "peer"));
            flow.Controls.Add(CreateQuickActionButton("🌐 تنظیم آی‌پی و اشتراک اینترنت (ICS)", Theme.Purple, "ipics"));
            flow.Controls.Add(CreateQuickActionButton("📁 اشتراک‌گذاری سریع پوشه", Theme.Warning, "share"));
            flow.Controls.Add(CreateQuickActionButton("🛠 تعمیر شبکه و پشتیبان‌گیری", Color.FromArgb(71, 85, 105), "repair"));
            flow.Controls.Add(CreateQuickActionButton("📘 راهنمای جامع و بروزرسانی گیت‌هاب", Color.FromArgb(30, 64, 175), "help"));

            actionsCard.Controls.Add(flow);
            actionsCard.Controls.Add(lblActHeader);

            Panel sp0 = new Panel { Dock = DockStyle.Top, Height = 12 };

            this.Controls.Add(actionsCard);
            this.Controls.Add(sp2);
            this.Controls.Add(sysCard);
            this.Controls.Add(sp1);
            this.Controls.Add(scenarioCard);
            this.Controls.Add(sp0);
            this.Controls.Add(helpBanner);
        }

        private Label CreateInfoLabel(string text)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Font = Theme.FontBody;
            lbl.ForeColor = Theme.TextPrimary;
            lbl.Dock = DockStyle.Fill;
            lbl.TextAlign = ContentAlignment.MiddleRight;
            lbl.RightToLeft = RightToLeft.Yes;
            return lbl;
        }

        private Button CreateQuickActionButton(string text, Color color, string targetTab)
        {
            Button btn = Theme.CreateButton(text, color, 260, 56);
            btn.Margin = new Padding(6);
            btn.Click += delegate(object s, EventArgs e)
            {
                if (_navigate != null) _navigate(targetTab);
            };
            return btn;
        }

        public void RefreshSystemSummary()
        {
            _lblScenario.Text = AppConfig.GetScenarioTitle(_config.Scenario);
            _lblOs.Text = "سیستم‌عامل: " + SystemInfoService.GetOsFriendlyName();
            _lblIp.Text = "آی‌پی شبکه محلی: " + SystemInfoService.GetPrimaryLocalIp();
            _lblWorkgroup.Text = "گروه کاری (Workgroup): " + SystemInfoService.GetWorkgroup();
            _lblAdmin.Text = "سطح دسترسی: " + (SystemInfoService.IsAdministrator() ? "Administrator (تایید شده ✔)" : "محدود");
            _lblAdmin.ForeColor = SystemInfoService.IsAdministrator() ? Theme.Success : Theme.Danger;
            _lblInternet.Text = "وضعیت اینترنت: در حال بررسی...";
            _lblInternet.ForeColor = Theme.TextSecondary;

            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = SystemInfoService.CheckInternetAccess();
                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        _lblInternet.Text = "وضعیت اینترنت: " + (ok ? "متصل ✔" : "قطع ✖");
                        _lblInternet.ForeColor = ok ? Theme.Success : Theme.Danger;
                    });
                }
            });
        }
    }
}
