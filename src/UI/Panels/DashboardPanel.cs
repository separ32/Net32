using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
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
        private Label _lblTopology;
        private Label _lblIpMode;
        private Label _lblKpiOs;
        private Label _lblKpiIp;
        private Label _lblKpiWg;
        private Label _lblKpiNet;

        private RichTextBox _txtSimpleReport;
        private Button _btnSimpleAutoFix;

        public DashboardPanel(AppConfig config, Action<string> navigate, Action openWizard)
        {
            _config = config;
            _navigate = navigate;
            _openWizard = openWizard;

            this.Dock = DockStyle.Fill;
            this.BackColor = Theme.BgMain;
            this.Padding = new Padding(16);
            this.AutoScroll = true;
            this.RightToLeft = RightToLeft.Yes;

            BuildUI();
            this.HandleCreated += delegate(object s, EventArgs e) { RefreshSystemSummary(); };
        }

        private void BuildUI()
        {
            // 1. KPI Summary Strip (4 sleek cards)
            TableLayoutPanel kpiRow = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 82,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = Theme.BgMain,
                RightToLeft = RightToLeft.Yes
            };
            for (int i = 0; i < 4; i++) kpiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));

            kpiRow.Controls.Add(BuildKpiCard("سیستم‌عامل", "...", Theme.Accent, out _lblKpiOs), 0, 0);
            kpiRow.Controls.Add(BuildKpiCard("آی‌پی محلی", "...", Theme.Purple, out _lblKpiIp), 1, 0);
            kpiRow.Controls.Add(BuildKpiCard("Workgroup", "...", Theme.Warning, out _lblKpiWg), 2, 0);
            kpiRow.Controls.Add(BuildKpiCard("وضعیت اینترنت", "در حال بررسی...", Theme.Success, out _lblKpiNet), 3, 0);

            // 2. Active Scenario + Topology + IP Mode Banner Card (Assistant button lives cleanly in Sidebar only!)
            Panel scenarioCard = Theme.CreateAccentCard(14, Theme.Accent);
            scenarioCard.Dock = DockStyle.Top;
            scenarioCard.Height = 104;

            Label lblHintAssist = new Label
            {
                Text = "✨ برای تنظیم قدم‌به‌قدم از «دستیار هوشمند» در منوی کناری استفاده کنید",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Location = new Point(16, 38),
                Size = new Size(340, 26),
                TextAlign = ContentAlignment.MiddleLeft,
                Anchor = AnchorStyles.Left | AnchorStyles.Top
            };

            _lblScenario = new Label
            {
                Text = "سناریو: ...",
                Font = Theme.FontSubtitle,
                ForeColor = Theme.TextPrimary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 26,
                TextAlign = ContentAlignment.MiddleRight
            };

            _lblTopology = new Label
            {
                Text = "نوع اتصال: ...",
                Font = Theme.FontSmall,
                ForeColor = Theme.AccentHover,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 22,
                TextAlign = ContentAlignment.MiddleRight
            };

            _lblIpMode = new Label
            {
                Text = "حالت آی‌پی: ...",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 22,
                TextAlign = ContentAlignment.MiddleRight
            };

            scenarioCard.Controls.Add(_lblIpMode);
            scenarioCard.Controls.Add(_lblTopology);
            scenarioCard.Controls.Add(_lblScenario);
            scenarioCard.Controls.Add(lblHintAssist);
            lblHintAssist.BringToFront();

            // 3. Simple Mode One-Click Auto-Check & Auto-Fix Card
            Panel simpleCard = Theme.CreateAccentCard(14, Theme.Success);
            simpleCard.Dock = DockStyle.Top;
            simpleCard.Height = 235;

            Panel simpleHeader = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = Color.Transparent };

            Label lblSimpleTitle = new Label
            {
                Text = "✨ حالت ساده و خودکار (بررسی، بکاپ، اصلاح خودکار + اعلام موارد دستی)",
                Font = Theme.FontSubtitle,
                ForeColor = Theme.Success,
                BackColor = Color.Transparent,
                Dock = DockStyle.Right,
                Width = 520,
                TextAlign = ContentAlignment.MiddleRight
            };

            _btnSimpleAutoFix = Theme.CreateButton("⚡ بررسی و رفع خودکار همه موارد", Theme.Success, 225, 36);
            _btnSimpleAutoFix.Dock = DockStyle.Left;
            _btnSimpleAutoFix.Click += delegate(object s, EventArgs e) { RunSimpleAutoFixAsync(); };

            simpleHeader.Controls.Add(_btnSimpleAutoFix);
            simpleHeader.Controls.Add(lblSimpleTitle);

            _txtSimpleReport = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.BgInput,
                ForeColor = Theme.TextPrimary,
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                Font = Theme.FontBody,
                RightToLeft = RightToLeft.Yes
            };
            _txtSimpleReport.Text =
                "در حالت ساده، کافی است دکمه «بررسی و رفع خودکار همه موارد» را بزنید:\r\n" +
                "  1. ابتدا یک بکاپ امن از تنظیمات فعلی شبکه ذخیره می‌شود.\r\n" +
                "  2. تمام تنظیمات شبکه (پروفایل Private، فایروال، پینگ، SMBv2، دسترسی مهمان ویندوز 7↔11، NTLMv2، سرویس‌ها، وایرلس و Workgroup) خودکار بررسی و اصلاح می‌شوند.\r\n" +
                "  3. اگر موردی نیاز به اقدام دستی شما داشته باشد (مثل خاموش کردن AP Isolation مودم یا اجرای برنامه روی سیستم دوم)، به صورت واضح به شما اعلام می‌شود.";

            simpleCard.Controls.Add(_txtSimpleReport);
            simpleCard.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 6, BackColor = Color.Transparent });
            simpleCard.Controls.Add(simpleHeader);

            // 4. Quick Actions Grid
            Panel actionsCard = Theme.CreateCard(12);
            actionsCard.Dock = DockStyle.Top;
            actionsCard.Height = 148;

            Label lblActHeader = new Label
            {
                Text = "دسترسی سریع به بخش‌های تخصصی",
                Font = Theme.FontBodyBold,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 24,
                TextAlign = ContentAlignment.MiddleRight
            };

            FlowLayoutPanel flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                WrapContents = true,
                Padding = new Padding(0, 6, 0, 0)
            };

            flow.Controls.Add(CreateQuickActionButton("🗺 طراحی توپولوژی چندسیستمی و ایمپورت", Theme.Purple, "topology"));
            flow.Controls.Add(CreateQuickActionButton("🔗 ارتباط، ارسال فایل و تست پینگ/نت", Theme.Accent, "peer"));
            flow.Controls.Add(CreateQuickActionButton("📁 اشتراک‌گذاری پوشه و آی‌پی/ICS", Theme.Warning, "share"));
            flow.Controls.Add(CreateQuickActionButton("✔ چک‌لیست و 14 سرویس ویندوز", Theme.Success, "checklist"));
            flow.Controls.Add(CreateQuickActionButton("⌨ ترمینال زنده و ریست شبکه", Theme.Indigo, "terminal"));
            flow.Controls.Add(CreateQuickActionButton("📘 راهنما و آپدیت گیت‌هاب", Color.FromArgb(71, 85, 105), "help"));

            actionsCard.Controls.Add(flow);
            actionsCard.Controls.Add(lblActHeader);

            this.Controls.Add(actionsCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            this.Controls.Add(simpleCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            this.Controls.Add(scenarioCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            this.Controls.Add(kpiRow);
        }

        private Panel BuildKpiCard(string title, string value, Color accent, out Label valueLabel)
        {
            Panel wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4, 0, 4, 0), BackColor = Theme.BgMain };
            Panel card = Theme.CreateAccentCard(10, accent);
            card.Dock = DockStyle.Fill;

            Label lblT = new Label
            {
                Text = title,
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 18,
                TextAlign = ContentAlignment.MiddleRight
            };

            valueLabel = new Label
            {
                Text = value,
                Font = Theme.FontBodyBold,
                ForeColor = Theme.TextPrimary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight
            };

            card.Controls.Add(valueLabel);
            card.Controls.Add(lblT);
            wrap.Controls.Add(card);
            return wrap;
        }

        private Button CreateQuickActionButton(string text, Color color, string targetTab)
        {
            Button btn = Theme.CreateButton(text, color, 245, 42);
            btn.Margin = new Padding(4);
            btn.Click += delegate(object s, EventArgs e)
            {
                if (_navigate != null) _navigate(targetTab);
            };
            return btn;
        }

        public void RefreshSystemSummary()
        {
            _lblScenario.Text = "سناریوی فعال: " + AppConfig.GetScenarioTitle(_config.Scenario);
            _lblTopology.Text = "ترکیب شبکه: " + AppConfig.GetTopologyTitle(_config.Topology) +
                "  |  پروفایل: " + (_config.PreferPrivateProfile ? "خصوصی (Private)" : "حفظ حالت فعلی");
            _lblIpMode.Text = "آی‌پی‌دهی: " + AppConfig.GetIpModeTitle(_config.IpMode, _config.PreferredIpPrefix) +
                "  |  Workgroup هدف: " + _config.PreferredWorkgroup;

            string os = SystemInfoService.GetOsFriendlyName();
            int idxParen = os.IndexOf('(');
            _lblKpiOs.Text = idxParen > 0 ? os.Substring(0, idxParen).Trim() : os;
            _lblKpiIp.Text = SystemInfoService.GetPrimaryLocalIp();
            _lblKpiWg.Text = SystemInfoService.GetWorkgroup();
            _lblKpiNet.Text = "در حال بررسی...";
            _lblKpiNet.ForeColor = Theme.TextSecondary;

            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = SystemInfoService.CheckInternetAccess();
                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        _lblKpiNet.Text = ok ? "متصل ✔" : "قطع ✖";
                        _lblKpiNet.ForeColor = ok ? Theme.Success : Theme.Danger;
                    });
                }
            });
        }

        private void RunSimpleAutoFixAsync()
        {
            _btnSimpleAutoFix.Enabled = false;
            _txtSimpleReport.Text = "در حال بکاپ‌گیری، بررسی کامل سیستم و اصلاح خودکار مشکلات...\r\n";

            ThreadPool.QueueUserWorkItem(delegate
            {
                StringBuilder sb = new StringBuilder();
                try
                {
                    string backupPath = NetworkConfigService.CreateBackup();
                    sb.AppendLine("💾 بکاپ امن ذخیره شد: " + System.IO.Path.GetFileName(backupPath));
                }
                catch
                {
                }

                List<CheckItem> items = DiagnosticsService.RunChecklist(_config);
                int alreadyOk = 0;
                int fixedCount = 0;
                List<string> manualNotes = new List<string>();

                foreach (CheckItem item in items)
                {
                    if (item.Status == CheckStatus.Ok)
                    {
                        alreadyOk++;
                    }
                    else if (item.CanAutoFix)
                    {
                        if (item.Id == "ip_mode_check")
                        {
                            DialogResult askIp = DialogResult.No;
                            if (!this.IsDisposed && this.IsHandleCreated)
                            {
                                this.Invoke((MethodInvoker)delegate
                                {
                                    askIp = MessageBox.Show(
                                        "ناهماهنگی در آی‌پی کارت شبکه شناسایی شد:\n" + item.StatusDetail + "\n\nآیا آی‌پی کارت شبکه به صورت خودکار هماهنگ و اصلاح شود؟",
                                        "تایید اصلاح خودکار آی‌پی",
                                        MessageBoxButtons.YesNo,
                                        MessageBoxIcon.Question);
                                });
                            }
                            if (askIp != DialogResult.Yes)
                            {
                                manualNotes.Add(item.Title + " ← به انتخاب شما تغییر داده نشد (از دکمه دستیار هوشمند یا تب آی‌پی قابل اصلاح است).");
                                continue;
                            }
                        }

                        string msg;
                        if (DiagnosticsService.FixCheckItem(item.Id, _config, out msg))
                        {
                            fixedCount++;
                            sb.AppendLine("✔ اصلاح خودکار انجام شد: " + item.Title);
                        }
                        else
                        {
                            manualNotes.Add(item.Title + " ← " + msg);
                        }
                    }
                    else
                    {
                        manualNotes.Add(item.Title + " (" + item.StatusDetail + ") ← " + item.HelpTip);
                    }
                }

                // Also auto-start essential services and refresh DNS/NetBIOS caches!
                string[] essentialServices = new string[] { "LanmanServer", "LanmanWorkstation", "fdPHost", "FDResPub", "SSDPSRV", "upnphost", "lmhosts", "Dnscache", "Dhcp", "NlaSvc", "netprofm" };
                int svcOk = 0;
                foreach (string svc in essentialServices)
                {
                    if (DiagnosticsService.EnsureServiceRunning(svc)) svcOk++;
                }
                CommandRunner.Run("ipconfig", "/flushdns");
                CommandRunner.Run("nbtstat", "-R");
                sb.AppendLine(string.Format("✔ سرویس‌های شبکه بررسی/فعال شدند ({0} سرویس) و کش DNS/NetBIOS پاک‌سازی شد.", svcOk));

                // Add topology-specific manual reminders ONLY when relevant
                if (_config.Topology == ConnectionTopology.LanAndWifi || _config.Topology == ConnectionTopology.WifiToWifi)
                {
                    manualNotes.Add("نکته وایرلس: اگر سیستم‌ها از طریق مودم وای‌فای وصل هستند، مطمئن شوید گزینه AP Isolation / Client Isolation در تنظیمات مودم خاموش باشد.");
                }
                manualNotes.Add("یادآوری: نرم‌افزار Net32 را روی سیستم مقابل هم اجرا کنید تا تست پینگ، نت و ارسال فایل دوطرفه تایید شود.");

                sb.AppendLine();
                sb.AppendLine(string.Format("📊 خلاصه نتیجه: {0} مورد از قبل سالم بود | {1} مورد به صورت خودکار اصلاح شد.", alreadyOk, fixedCount));

                if (manualNotes.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("💡 موارد نیازمند توجه یا بررسی دستی شما:");
                    foreach (string note in manualNotes)
                    {
                        sb.AppendLine("  • " + note);
                    }
                }

                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        _txtSimpleReport.Text = sb.ToString();
                        _btnSimpleAutoFix.Enabled = true;
                        RefreshSystemSummary();
                    });
                }
            });
        }
    }
}
