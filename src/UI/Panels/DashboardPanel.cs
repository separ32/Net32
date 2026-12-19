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
        private readonly Action _onConfigChanged;

        private Label _lblKpiOs;
        private Label _lblKpiIp;
        private Label _lblKpiWg;
        private Label _lblKpiNet;

        // Hardware-Aware Smart Advisor inputs
        private string _hardware = "modem";   // modem | switch | mikrotik | direct
        private string _pcCount = "2";        // 2 | 3_5 | 6_15 | 15plus
        private string _goal = "default";     // default | net_and_file | file_only | net_only

        private ComboBox _cbHardware;
        private ComboBox _cbPcCount;
        private ComboBox _cbGoal;

        private Label _lblAdvisorTitle;
        private Label _lblAdvisorTip;
        private FlowLayoutPanel _dynamicToolbar;
        private Button _btnPrimaryOptimize;
        private RichTextBox _txtSimpleReport;

        public DashboardPanel(AppConfig config, Action<string> navigate, Action openWizard, Action onConfigChanged)
        {
            _config = config;
            _navigate = navigate;
            _openWizard = openWizard;
            _onConfigChanged = onConfigChanged;

            this.Dock = DockStyle.Fill;
            this.BackColor = Theme.BgMain;
            this.Padding = new Padding(16);
            this.AutoScroll = true;
            this.RightToLeft = RightToLeft.Yes;
            Theme.ApplyDarkScrollbars(this);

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

            // 2. Smart Hardware-Aware Questionnaire Strip (3 clean custom dropdowns — NO modal wizard trap!)
            Panel advisorInputCard = Theme.CreateAccentCard(12, Theme.Accent);
            advisorInputCard.Dock = DockStyle.Top;
            advisorInputCard.Height = 98;

            Label lblQTitle = new Label
            {
                Text = "🧠 مشاور هوشمند بر اساس سخت‌افزار شما (انتخاب کنید تا فقط ابزارها و پیشنهادهای مرتبط نشان داده شوند)",
                Font = Theme.FontBodyBold,
                ForeColor = Theme.AccentHover,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 24,
                TextAlign = ContentAlignment.MiddleRight
            };

            FlowLayoutPanel qFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                WrapContents = true,
                Padding = new Padding(0, 8, 0, 0)
            };

            _cbHardware = Theme.CreateCombo(220);
            _cbHardware.Items.Add("📡 یک مودم خانگی / وای‌فای (تک SSID)");
            _cbHardware.Items.Add("🔀 سوئیچ شبکه (Switch / Hub)");
            _cbHardware.Items.Add("🧭 روتر میکروتیک (MikroTik)");
            _cbHardware.Items.Add("🔌 فقط کابل مستقیم (بدون مودم)");
            _cbHardware.SelectedIndex = (_config.Scenario == ScenarioType.DirectCable) ? 3 : 0;
            _cbHardware.SelectedIndexChanged += delegate { OnAdvisorInputsChanged(true); };

            _cbPcCount = Theme.CreateCombo(135);
            _cbPcCount.Items.Add("۲ سیستم");
            _cbPcCount.Items.Add("۳ تا ۵ سیستم");
            _cbPcCount.Items.Add("۶ تا ۱۵ سیستم");
            _cbPcCount.Items.Add("بیش از ۱۵ سیستم");
            _cbPcCount.SelectedIndex = 0;
            _cbPcCount.SelectedIndexChanged += delegate { OnAdvisorInputsChanged(true); };

            _cbGoal = Theme.CreateCombo(225);
            _cbGoal.Items.Add("⚡ بهینه‌ساز و تعمیر خودکار (پیش‌فرض)");
            _cbGoal.Items.Add("📶 هم اینترنت و هم اشتراک فایل");
            _cbGoal.Items.Add("📁 فقط اشتراک‌گذاری فایل");
            _cbGoal.Items.Add("🌐 فقط اشتراک‌گذاری اینترنت");
            if (_config.Scenario == ScenarioType.SameWifiRouter) _cbGoal.SelectedIndex = 1;
            else if (_config.Scenario == ScenarioType.FileSharingOnly) _cbGoal.SelectedIndex = 2;
            else if (_config.Scenario == ScenarioType.Server) _cbGoal.SelectedIndex = 3;
            else _cbGoal.SelectedIndex = 0;
            _cbGoal.SelectedIndexChanged += delegate { OnAdvisorInputsChanged(true); };

            qFlow.Controls.Add(MakeFieldLabel("سخت‌افزار:"));
            qFlow.Controls.Add(_cbHardware);
            qFlow.Controls.Add(MakeFieldLabel("تعداد:"));
            qFlow.Controls.Add(_cbPcCount);
            qFlow.Controls.Add(MakeFieldLabel("هدف:"));
            qFlow.Controls.Add(_cbGoal);

            advisorInputCard.Controls.Add(qFlow);
            advisorInputCard.Controls.Add(lblQTitle);

            // 3. Adaptive Advisor + Dynamic Toolbar + Default Network Optimizer Card
            Panel mainCard = Theme.CreateAccentCard(14, Theme.Success);
            mainCard.Dock = DockStyle.Fill;

            Panel headerWrap = new Panel { Dock = DockStyle.Top, Height = 112, BackColor = Color.Transparent };

            _lblAdvisorTitle = new Label
            {
                Text = "",
                Font = Theme.FontSubtitle,
                ForeColor = Theme.Success,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 26,
                TextAlign = ContentAlignment.MiddleRight
            };

            _lblAdvisorTip = new Label
            {
                Text = "",
                Font = Theme.FontSmall,
                ForeColor = Theme.Warning,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 32,
                TextAlign = ContentAlignment.MiddleRight
            };

            _dynamicToolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                WrapContents = true,
                Padding = new Padding(0, 6, 0, 0)
            };

            headerWrap.Controls.Add(_dynamicToolbar);
            headerWrap.Controls.Add(_lblAdvisorTip);
            headerWrap.Controls.Add(_lblAdvisorTitle);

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
            Theme.ApplyDarkScrollbars(_txtSimpleReport);

            mainCard.Controls.Add(_txtSimpleReport);
            mainCard.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8, BackColor = Color.Transparent });
            mainCard.Controls.Add(headerWrap);

            this.Controls.Add(mainCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            this.Controls.Add(advisorInputCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            this.Controls.Add(kpiRow);

            OnAdvisorInputsChanged(false);
        }

        private Label MakeFieldLabel(string text)
        {
            return new Label
            {
                Text = text,
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                AutoSize = true,
                Padding = new Padding(4, 7, 6, 0)
            };
        }

        public void SelectGoalPreset(string goalPreset)
        {
            if (goalPreset == "same_wifi")
            {
                _cbHardware.SelectedIndex = 0;
                _cbGoal.SelectedIndex = 1;
            }
            else if (goalPreset == "file_only")
            {
                _cbGoal.SelectedIndex = 2;
            }
            else if (goalPreset == "net_only")
            {
                _cbGoal.SelectedIndex = 3;
            }
            else if (goalPreset == "multi_pc")
            {
                _cbHardware.SelectedIndex = 1;
                _cbPcCount.SelectedIndex = 2;
            }
            else
            {
                _cbGoal.SelectedIndex = 0;
            }
        }

        private void OnAdvisorInputsChanged(bool saveConfig)
        {
            if (_cbHardware == null || _cbPcCount == null || _cbGoal == null) return;

            int hw = _cbHardware.SelectedIndex;
            int pc = _cbPcCount.SelectedIndex;
            int gl = _cbGoal.SelectedIndex;

            _hardware = (hw == 0) ? "modem" : (hw == 1 ? "switch" : (hw == 2 ? "mikrotik" : "direct"));
            _pcCount = (pc == 0) ? "2" : (pc == 1 ? "3_5" : (pc == 2 ? "6_15" : "15plus"));
            _goal = (gl == 0) ? "default" : (gl == 1 ? "net_and_file" : (gl == 2 ? "file_only" : "net_only"));

            if (saveConfig)
            {
                if (_hardware == "direct")
                {
                    _config.Scenario = ScenarioType.DirectCable;
                    _config.Topology = ConnectionTopology.LanToLan;
                    _config.IpMode = IpModePreference.StaticRange;
                }
                else if (_hardware == "modem" && _goal == "net_and_file")
                {
                    _config.Scenario = ScenarioType.SameWifiRouter;
                    _config.Topology = ConnectionTopology.SameWifiRouter;
                    _config.IpMode = IpModePreference.AutoDhcp;
                }
                else if (_goal == "file_only")
                {
                    _config.Scenario = ScenarioType.FileSharingOnly;
                }
                else if (_goal == "net_only")
                {
                    _config.Scenario = ScenarioType.Server;
                }
                else
                {
                    _config.Scenario = ScenarioType.DiagnosticsOnly;
                }
                _config.PreferPrivateProfile = true;
                _config.Save();
                if (_onConfigChanged != null) _onConfigChanged();
            }

            // Build Smart Hardware-Aware Advice & Adaptive Toolbar (hide everything irrelevant!)
            _dynamicToolbar.Controls.Clear();

            string primaryText = "🚀 اجرای بهینه‌ساز و رفع خودکار پیش‌فرض";
            if (_hardware == "modem" && _goal == "net_and_file") primaryText = "⚡ آماده‌سازی خودکار روی همین مودم / SSID";
            else if (_goal == "file_only") primaryText = "⚡ رفع خودکار مشکلات اشتراک فایل";
            else if (_goal == "net_only") primaryText = "⚡ آماده‌سازی خودکار ICS و بهینه‌سازی";

            _btnPrimaryOptimize = Theme.CreateButton(primaryText, Theme.Success, 265, 38);
            _btnPrimaryOptimize.Margin = new Padding(4, 2, 0, 2);
            _btnPrimaryOptimize.Click += delegate { RunSimpleAutoFixAndOptimizeAsync(); };
            _dynamicToolbar.Controls.Add(_btnPrimaryOptimize);

            StringBuilder guide = new StringBuilder();
            string tip = "";

            if (_hardware == "modem")
            {
                _lblAdvisorTitle.Text = "📡 برنامه پیشنهادی برای مودم خانگی / وای‌فای مشترک (تک SSID)";
                _lblAdvisorTitle.ForeColor = Theme.Teal;

                if (pc >= 2)
                {
                    tip = "💡 توصیه سرعت: برای ۶ سیستم یا بیشتر روی یک مودم خانگی، اضافه کردن یک سوئیچ گیگابیت سرعت انتقال فایل را چندین برابر می‌کند — ولی اگر ندارید، همین الان با همین مودم هم می‌توانید ادامه دهید.";
                }
                else
                {
                    tip = "✔ سخت‌افزار شما برای این تعداد سیستم کاملاً مناسب است؛ تنظیمات اضافی سوئیچ و میکروتیک برای سادگی مخفی شدند.";
                }

                guide.AppendLine("📋 نقشه کار پیشنهادی برای مودم وای‌فای / خانگی شما:");
                guide.AppendLine("  1. آی‌پی روی حالت خودکار (DHCP مودم) باقی می‌ماند تا اینترنت هیچ سیستمی قطع نشود.");
                guide.AppendLine("  2. روی دکمه سبز بزنید تا پروفایل وای‌فای به Private، فایروال، SMB و بهینه‌ساز سرعت خودکار تنظیم شوند.");
                guide.AppendLine("  3. اگر سیستم‌ها روی وای‌فای همدیگر را ندیدند، گزینه AP Isolation / Client Isolation را در پنل مودم خاموش کنید.");

                if (_goal == "file_only" || _goal == "net_and_file" || _goal == "default")
                    AddToolbarLink("📁 اشتراک پوشه و درایو شبکه", Theme.Accent, "share");
                if (_goal == "net_only")
                    AddToolbarLink("🌐 تنظیمات وایرلس و هات‌اسپات", Theme.Purple, "ipics");
                if (pc >= 1)
                    AddToolbarLink("🗺 تنظیم هماهنگ چند سیستم", Theme.Indigo, "topology");
            }
            else if (_hardware == "switch")
            {
                _lblAdvisorTitle.Text = "🔀 برنامه پیشنهادی برای شبکه با سوئیچ (LAN پرسرعت)";
                _lblAdvisorTitle.ForeColor = Theme.AccentHover;

                if (pc >= 3)
                    tip = "💡 توصیه زیرساخت: برای بیش از ۱۵ سیستم روی سوئیچ، استفاده از کابل Cat6 و سوئیچ گیگابیت (1000Mbps) به همراه رنج آی‌پی ثابت توصیه می‌شود.";
                else
                    tip = "✔ عالی! با سوئیچ می‌توانید انتقال فایل پایدار و پرسرعت بدون افت وای‌فای داشته باشید.";

                guide.AppendLine("📋 نقشه کار پیشنهادی برای شبکه با سوئیچ شما:");
                guide.AppendLine("  1. روی دکمه سبز بزنید تا بهینه‌ساز سرعت (TCP/RSS/Nagle)، فایروال و سرویس‌های SMB روی این سیستم فعال شوند.");
                guide.AppendLine("  2. برای هماهنگی سریع همه سیستم‌ها، از بخش «توپولوژی چندسیستمی» فایل اجرایی (.exe) هر کامپیوتر را بسازید.");
                guide.AppendLine("  3. اگر افت سرعت داشتید، در بخش توپولوژی وضعیت سرعت لینک (100Mbps در برابر 1Gbps) و استاندارد کابل Cat5e/Cat6 بررسی می‌شود.");

                AddToolbarLink("🗺 طراح توپولوژی و ساخت EXE کلاینت", Theme.Indigo, "topology");
                if (_goal != "net_only") AddToolbarLink("📁 اشتراک پوشه و درایو", Theme.Accent, "share");
                if (_goal == "net_only" || _goal == "net_and_file") AddToolbarLink("🌐 تنظیم آی‌پی و ICS", Theme.Purple, "ipics");
            }
            else if (_hardware == "mikrotik")
            {
                _lblAdvisorTitle.Text = "🧭 برنامه پیشنهادی برای شبکه حرفه‌ای با روتر میکروتیک";
                _lblAdvisorTitle.ForeColor = Theme.Purple;
                tip = "✔ ابزار مدیریت مستقیم MikroTik API (پورت 8728) به همراه بررسی DHCP Leases و فایروال برای شما آماده است.";

                guide.AppendLine("📋 نقشه کار پیشنهادی برای شبکه میکروتیک شما:");
                guide.AppendLine("  1. ابتدا با دکمه سبز این سیستم ویندوزی را برای شبکه و سرعت بهینه کنید.");
                guide.AppendLine("  2. از دکمه میکروتیک مستقیم به روتر وصل شوید تا اینترفیس‌ها، آی‌پی‌ها، DHCP Leases و قوانین فایروال را چک کنید.");
                guide.AppendLine("  3. در صورت نیاز به اعمال آی‌پی ثابت و Workgroup روی سیستم‌های کلاینت، از طراح توپولوژی استفاده کنید.");

                AddToolbarLink("📡 اتصال به روتر میکروتیک", Theme.Purple, "mikrotik");
                if (pc >= 1) AddToolbarLink("🗺 توپولوژی چندسیستمی", Theme.Indigo, "topology");
                if (_goal != "net_only") AddToolbarLink("📁 اشتراک پوشه", Theme.Accent, "share");
            }
            else // direct cable
            {
                _lblAdvisorTitle.Text = "🔌 برنامه پیشنهادی برای اتصال مستقیم با کابل لن (بدون مودم)";
                _lblAdvisorTitle.ForeColor = Theme.Warning;

                if (pc >= 1)
                    tip = "⚠ نکته: با کابل مستقیم فقط ۲ سیستم به هم وصل می‌شوند. برای ۳ سیستم یا بیشتر نیاز به یک سوئیچ یا مودم دارید (فعلاً می‌توانید بین دو سیستم اصلی ارتباط بگیرید).";
                else
                    tip = "✔ برای اتصال مستقیم دو کامپیوتر، سیستم اول آی‌پی 192.168.137.1 و سیستم دوم 192.168.137.2 می‌گیرد.";

                guide.AppendLine("📋 نقشه کار پیشنهادی برای اتصال مستقیم دو سیستم با کابل لن:");
                guide.AppendLine("  1. کابل لن را مستقیم بین دو کامپیوتر وصل کنید (کارت‌های شبکه جدید نیاز به کابل کراس ندارند).");
                guide.AppendLine("  2. از بخش «آی‌پی و ICS» روی سیستم اول نقش سرور (.1) و روی سیستم دوم نقش کلاینت (.2) را ست کنید.");
                guide.AppendLine("  3. سپس دکمه سبز را روی هر دو سیستم بزنید تا فایروال، پینگ و اشتراک فایل فوری باز شوند.");

                AddToolbarLink("🌐 تنظیم آی‌پی مستقیم (.1 / .2)", Theme.Warning, "ipics");
                if (_goal != "net_only") AddToolbarLink("📁 اشتراک پوشه و درایو", Theme.Accent, "share");
            }

            guide.AppendLine();
            guide.AppendLine("🔎 نکته کاربران حرفه‌ای: همه تب‌های تخصصی در منوی کناری و کادر جستجوی بالای برنامه همیشه مستقیماً در دسترس هستند.");

            _lblAdvisorTip.Text = tip;
            _txtSimpleReport.Text = guide.ToString();
        }

        private void AddToolbarLink(string text, Color color, string targetKey)
        {
            Button btn = Theme.CreateButton(text, color, 200, 38);
            btn.Margin = new Padding(4, 2, 6, 2);
            btn.Font = Theme.FontSmall;
            btn.Click += delegate { if (_navigate != null) _navigate(targetKey); };
            _dynamicToolbar.Controls.Add(btn);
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

        public void RefreshSystemSummary()
        {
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

        private void RunSimpleAutoFixAndOptimizeAsync()
        {
            _btnPrimaryOptimize.Enabled = false;
            _txtSimpleReport.Text = "در حال بکاپ‌گیری، بررسی هوشمند، رفع مشکلات و بهینه‌سازی سرعت شبکه...\r\n";

            ThreadPool.QueueUserWorkItem(delegate
            {
                StringBuilder sb = new StringBuilder();
                try
                {
                    string backupPath = NetworkConfigService.CreateBackup();
                    sb.AppendLine("💾 بکاپ امن ذخیره شد: " + System.IO.Path.GetFileName(backupPath));
                }
                catch { }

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
                                manualNotes.Add(item.Title + " ← به انتخاب شما تغییر داده نشد.");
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

                // Auto-start essential Windows networking services
                string[] essentialServices = new string[] { "LanmanServer", "LanmanWorkstation", "fdPHost", "FDResPub", "SSDPSRV", "upnphost", "lmhosts", "Dnscache", "Dhcp", "NlaSvc", "netprofm" };
                int svcOk = 0;
                foreach (string svc in essentialServices)
                {
                    if (DiagnosticsService.EnsureServiceRunning(svc)) svcOk++;
                }
                if (_hardware == "modem" || _config.Topology == ConnectionTopology.SameWifiRouter || _config.Topology == ConnectionTopology.LanAndWifi || _config.Topology == ConnectionTopology.WifiToWifi)
                {
                    DiagnosticsService.EnsureServiceRunning("WlanSvc");
                }
                if (_goal == "net_only" || _config.Scenario == ScenarioType.Server)
                {
                    DiagnosticsService.EnsureServiceRunning("SharedAccess");
                }

                // Default Network Speed & Ping Optimizer!
                NetworkConfigService.RunQuickRepair("optimize");
                CommandRunner.Run("ipconfig", "/flushdns");
                CommandRunner.Run("nbtstat", "-R");
                sb.AppendLine(string.Format("🚀 بهینه‌ساز سرعت و پینگ (TCP/RSS/Nagle) اعمال شد | {0} سرویس شبکه فعال و کش‌ها پاک‌سازی شدند.", svcOk));

                if (_hardware == "modem")
                {
                    manualNotes.Add("نکته مودم وای‌فای: اگر سیستم‌ها روی یک SSID همدیگر را ندیدند، گزینه AP Isolation / Client Isolation را در تنظیمات مودم خاموش کنید.");
                }
                manualNotes.Add("یادآوری: برای شناسایی خودکار و انتقال فایل مستقیم، Net32 را روی سیستم مقابل هم اجرا کنید.");

                sb.AppendLine();
                sb.AppendLine(string.Format("📊 خلاصه نتیجه: {0} مورد از قبل سالم بود | {1} مورد به صورت خودکار اصلاح شد.", alreadyOk, fixedCount));

                if (manualNotes.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("💡 موارد نیازمند توجه شما:");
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
                        _btnPrimaryOptimize.Enabled = true;
                        RefreshSystemSummary();
                    });
                }
            });
        }
    }
}
