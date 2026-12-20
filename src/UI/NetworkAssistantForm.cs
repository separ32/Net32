using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Net32.Models;
using Net32.Services;

namespace Net32.UI
{
    public class NetworkAssistantForm : Form
    {
        private readonly AppConfig _config;
        private int _step = 1;

        // Choices collected cleanly in 2 quick steps
        private ScenarioType _goalScenario;
        private ConnectionTopology _topology;
        private IpModePreference _ipMode;
        private bool _isStaticClient;

        private Label _lblStepBadge;
        private Label _lblTitle;
        private Label _lblSubtitle;
        private Panel _bodyHost;
        private Button _btnBack;
        private Button _btnNext;

        // Step 2 controls
        private Panel _staticDetailsBox;
        private TextBox _txtPrefix;
        private ComboBox _cbRoleStatic;
        private ComboBox _cbAdapter;
        private TextBox _txtWorkgroup;
        private Panel _advancedTogglePanel;
        private bool _advancedExpanded;
        private CheckBox _chkFixIp;
        private CheckBox _chkFixWorkgroup;
        private CheckBox _chkFixFirewallSmb;
        private CheckBox _chkFixServices;
        private CheckBox _chkFlushCaches;
        private CheckBox _chkDeepReset;

        // Step 3 live progress
        private ProgressBar _progress;
        private RichTextBox _logBox;
        private bool _running;

        public bool AppliedChanges { get; private set; }
        public bool WantsTopologyPlanner { get; private set; }

        public NetworkAssistantForm(AppConfig config)
        {
            _config = config ?? new AppConfig();
            _goalScenario = _config.Scenario == ScenarioType.None ? ScenarioType.FileSharingOnly : _config.Scenario;
            _topology = _config.Topology;
            _ipMode = _config.IpMode;
            _isStaticClient = (_config.Scenario == ScenarioType.Client);

            this.Text = "دستیار هوشمند شبکه Net32";
            this.AutoScaleMode = AutoScaleMode.None;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            this.Size = new Size(Math.Min(860, wa.Width - 32), Math.Min(660, wa.Height - 32));
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Theme.BgMain;
            this.ForeColor = Theme.TextPrimary;
            this.Font = Theme.FontBody;
            this.RightToLeft = RightToLeft.Yes;
            this.Icon = IconGenerator.CreateAppIcon();

            BuildShell();
            ShowStep(1);
            Theme.ApplyDarkThemeRecursive(this);
        }

        private void BuildShell()
        {
            DoubleBufferedPanel header = new DoubleBufferedPanel();
            header.Dock = DockStyle.Top;
            header.Height = 92;
            header.Padding = new Padding(20, 12, 76, 10);
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (LinearGradientBrush grad = new LinearGradientBrush(
                    header.ClientRectangle,
                    Color.FromArgb(15, 23, 42),
                    Color.FromArgb(24, 42, 78),
                    0f))
                {
                    e.Graphics.FillRectangle(grad, header.ClientRectangle);
                }
                IconGenerator.DrawBrandLogo(e.Graphics, new Rectangle(header.Width - 62, 20, 48, 48));
            };

            _lblStepBadge = new Label
            {
                Text = "گام ۱ از ۳",
                Font = Theme.FontSmall,
                ForeColor = Theme.Success,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 18,
                TextAlign = ContentAlignment.MiddleRight
            };

            _lblTitle = new Label
            {
                Text = "دستیار هوشمند شبکه",
                Font = Theme.FontTitle,
                ForeColor = Theme.TextPrimary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 28,
                TextAlign = ContentAlignment.MiddleRight
            };

            _lblSubtitle = new Label
            {
                Text = "فقط با چند انتخاب ساده، بقیه کارها به صورت خودکار و هوشمند انجام می‌شود.",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight
            };

            header.Controls.Add(_lblSubtitle);
            header.Controls.Add(_lblTitle);
            header.Controls.Add(_lblStepBadge);

            Panel footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 64,
                BackColor = Theme.BgSidebar,
                Padding = new Padding(20, 12, 20, 12)
            };

            _btnNext = Theme.CreateButton("ادامه  ◀", Theme.Accent, 185, 38);
            _btnNext.Dock = DockStyle.Left;
            _btnNext.Click += OnNextClicked;

            _btnBack = Theme.CreateButton("▶  بازگشت", Color.FromArgb(71, 85, 105), 115, 38);
            _btnBack.Dock = DockStyle.Right;
            _btnBack.Click += delegate(object s, EventArgs e)
            {
                if (_running) return;
                if (_step > 1) ShowStep(_step - 1);
            };

            footer.Controls.Add(_btnNext);
            footer.Controls.Add(_btnBack);

            _bodyHost = new DoubleBufferedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.BgMain,
                Padding = new Padding(22, 16, 22, 12)
            };

            this.Controls.Add(_bodyHost);
            this.Controls.Add(header);
            this.Controls.Add(footer);
        }

        private void ShowStep(int step)
        {
            _step = step;
            _bodyHost.Controls.Clear();

            if (step == 1)
            {
                _lblStepBadge.Text = "گام ۱ از ۳ — انتخاب هدف";
                _lblTitle.Text = "الان چه کاری می‌خواهید انجام دهید؟";
                _lblSubtitle.Text = "روی یکی از گزینه‌های زیر کلیک کنید؛ Net32 بقیه تنظیمات فنی را خودکار مدیریت می‌کند.";
                _btnBack.Visible = false;
                _btnNext.Text = "ادامه  ◀";
                _btnNext.Enabled = true;
                BuildStep1();
            }
            else if (step == 2)
            {
                _lblStepBadge.Text = "گام ۲ از ۳ — نوع اتصال و آی‌پی";
                _lblTitle.Text = "سیستم‌ها چطور به هم وصل هستند؟";
                _lblSubtitle.Text = "در حالت پیش‌فرض، Net32 همه اصلاحات لازم را هوشمند تشخیص داده و اعمال می‌کند.";
                _btnBack.Visible = true;
                _btnNext.Text = "⚡ شروع بهینه‌سازی خودکار";
                _btnNext.Enabled = true;
                BuildStep2();
            }
            else
            {
                _lblStepBadge.Text = "گام ۳ از ۳ — تحلیل و اصلاح هوشمند";
                _lblTitle.Text = "در حال هماهنگ‌سازی و رفع مشکلات شبکه...";
                _lblSubtitle.Text = "ابتدا بکاپ گرفته می‌شود، سپس موارد ناهماهنگ به صورت خودکار اصلاح می‌شوند.";
                _btnBack.Visible = false;
                _btnNext.Text = "بستن دستیار ✔";
                _btnNext.Enabled = false;
                BuildStep3AndRun();
            }
        }

        private void BuildStep1()
        {
            Panel stack = new Panel { Dock = DockStyle.Fill, AutoScroll = true };

            AddGoalCard(stack, ScenarioType.DiagnosticsOnly,
                "🔧 شبکه به‌هم ریخته! (هماهنگ‌سازی آی‌پی، Workgroup، پینگ و سرویس‌ها)",
                "اگر رنج آی‌پی خراب شده، Workgroup عوض شده یا سیستم‌ها همدیگر را نمی‌بینند، این گزینه همه را مرتب می‌کند.",
                Theme.Success);

            AddGoalCard(stack, ScenarioType.DirectCable,
                "🔌 اتصال مستقیم دو سیستم با کابل لن (بدون مودم)",
                "آی‌پی ثابت هماهنگ (سرور .1 و کلاینت .2)، فایروال و اشتراک فایل را خودکار تنظیم می‌کند.",
                Theme.Warning);

            AddGoalCard(stack, ScenarioType.Server,
                "🌐 اشتراک‌گذاری اینترنت بین سیستم‌ها (سرور / کلاینت)",
                "سرویس ICS، هات‌اسپات، Gateway/DNS و هماهنگی کامل شبکه را آماده می‌کند.",
                Theme.Purple);

            AddGoalCard(stack, ScenarioType.FileSharingOnly,
                "📁 فقط اشتراک‌گذاری فایل در شبکه محلی",
                "پروفایل Private، SMBv2، رمز اختصاصی اشتراک، رفع باگ ویندوز 11 و سرویس‌های شبکه را خودکار تنظیم می‌کند.",
                Theme.Accent);

            AddGoalCard(stack, ScenarioType.SameWifiRouter,
                "📶 شبکه روی یک مودم / روتر وای‌فای مشترک (اینترنت + اشتراک فایل روی یک SSID)",
                "همه سیستم‌ها به یک وای‌فای/مودم وصل هستند؛ هم اینترنت دارند و هم فایل شیر می‌کنند (DHCP، Private، SMB و چک AP Isolation).",
                Theme.Teal);

            // 5th Unified Card: Multi-PC Topology Planner / Profile Import
            Panel topoWrap = new Panel { Dock = DockStyle.Top, Height = 82, Padding = new Padding(0, 0, 0, 10) };
            RoundedCard topoCard = new RoundedCard
            {
                Dock = DockStyle.Fill,
                CardColor = Color.FromArgb(26, 30, 58),
                BorderColor = Theme.Indigo,
                AccentRightColor = Theme.Indigo,
                CornerRadius = 10,
                Padding = new Padding(14, 9, 18, 9),
                Cursor = Cursors.Hand
            };
            Label tl1 = new Label
            {
                Text = "🗺 طراحی توپولوژی چندسیستمی / ایمپورت فایل تنظیمات (.net32.json)",
                Font = Theme.FontSubtitle,
                ForeColor = Theme.AccentHover,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 26,
                TextAlign = ContentAlignment.MiddleRight,
                Cursor = Cursors.Hand
            };
            Label tl2 = new Label
            {
                Text = "برای شبکه‌های ۲ تا ۵۰ کامپیوتر: فایل اختصاصی هر سیستم را بسازید یا فایل این سیستم را ایمپورت کنید.",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.TopRight,
                Cursor = Cursors.Hand
            };
            EventHandler openTopo = delegate
            {
                WantsTopologyPlanner = true;
                this.DialogResult = DialogResult.OK;
                this.Close();
            };
            topoCard.Click += openTopo;
            tl1.Click += openTopo;
            tl2.Click += openTopo;
            topoCard.Controls.Add(tl2);
            topoCard.Controls.Add(tl1);
            topoWrap.Controls.Add(topoCard);
            stack.Controls.Add(topoWrap);

            _bodyHost.Controls.Add(stack);
        }

        private void AddGoalCard(Panel parent, ScenarioType type, string title, string desc, Color color)
        {
            Panel wrap = new Panel { Dock = DockStyle.Top, Height = 86, Padding = new Padding(0, 0, 0, 10) };
            bool selected = (_goalScenario == type);

            RoundedCard card = new RoundedCard
            {
                Dock = DockStyle.Fill,
                CardColor = selected ? Color.FromArgb(26, 46, 82) : Theme.BgCard,
                BorderColor = selected ? color : Theme.Border,
                AccentRightColor = color,
                CornerRadius = 10,
                Padding = new Padding(14, 10, 18, 10),
                Cursor = Cursors.Hand
            };

            Label l1 = new Label
            {
                Text = title,
                Font = Theme.FontSubtitle,
                ForeColor = Theme.TextPrimary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 26,
                TextAlign = ContentAlignment.MiddleRight,
                Cursor = Cursors.Hand
            };

            Label l2 = new Label
            {
                Text = desc,
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.TopRight,
                Cursor = Cursors.Hand
            };

            EventHandler click = delegate(object s, EventArgs e)
            {
                _goalScenario = type;
                if (type == ScenarioType.DirectCable)
                {
                    _topology = ConnectionTopology.LanToLan;
                    _ipMode = IpModePreference.StaticRange;
                }
                else if (type == ScenarioType.SameWifiRouter)
                {
                    _topology = ConnectionTopology.SameWifiRouter;
                    _ipMode = IpModePreference.AutoDhcp;
                }
                ShowStep(2);
            };

            card.Click += click;
            l1.Click += click;
            l2.Click += click;

            card.Controls.Add(l2);
            card.Controls.Add(l1);
            wrap.Controls.Add(card);
            parent.Controls.Add(wrap);
        }

        private void BuildStep2()
        {
            Panel scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };

            // 1. Connection Topology (4 sleek buttons including Single-SSID Wi-Fi Modem!)
            Panel topoCard = Theme.CreateCard(12);
            topoCard.Dock = DockStyle.Top;
            topoCard.Height = 128;

            Label lblTopo = new Label
            {
                Text = "۱. سیستم‌ها با چه واسطه‌ای وصل هستند؟",
                Font = Theme.FontBodyBold,
                ForeColor = Theme.AccentHover,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 24,
                TextAlign = ContentAlignment.MiddleRight
            };

            FlowLayoutPanel topoBtns = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                WrapContents = true,
                Padding = new Padding(0, 6, 0, 0)
            };

            Button bModem = MakeChoicePill("📡 یک مودم وای‌فای (تک SSID)", _topology == ConnectionTopology.SameWifiRouter);
            Button bLan = MakeChoicePill("🔌 لن به لن (LAN + LAN)", _topology == ConnectionTopology.LanToLan);
            Button bMix = MakeChoicePill("🔌📶 لن و وایرلس (LAN + Wi-Fi)", _topology == ConnectionTopology.LanAndWifi);
            Button bWifi = MakeChoicePill("📶 وایرلس به وایرلس (Wi-Fi + Wi-Fi)", _topology == ConnectionTopology.WifiToWifi);

            Action refreshTopo = delegate
            {
                StylePill(bModem, _topology == ConnectionTopology.SameWifiRouter);
                StylePill(bLan, _topology == ConnectionTopology.LanToLan);
                StylePill(bMix, _topology == ConnectionTopology.LanAndWifi);
                StylePill(bWifi, _topology == ConnectionTopology.WifiToWifi);
            };
            bModem.Click += delegate { _topology = ConnectionTopology.SameWifiRouter; refreshTopo(); };
            bLan.Click += delegate { _topology = ConnectionTopology.LanToLan; refreshTopo(); };
            bMix.Click += delegate { _topology = ConnectionTopology.LanAndWifi; refreshTopo(); };
            bWifi.Click += delegate { _topology = ConnectionTopology.WifiToWifi; refreshTopo(); };

            topoBtns.Controls.Add(bModem);
            topoBtns.Controls.Add(bLan);
            topoBtns.Controls.Add(bMix);
            topoBtns.Controls.Add(bWifi);

            topoCard.Controls.Add(topoBtns);
            topoCard.Controls.Add(lblTopo);

            // 2. IP Mode & Workgroup Card (Clean, hides static inputs unless needed!)
            Panel ipCard = Theme.CreateCard(12);
            ipCard.Dock = DockStyle.Top;
            ipCard.Height = 195;

            Label lblIpQ = new Label
            {
                Text = "۲. روش آی‌پی‌دهی و Workgroup چگونه باشد؟",
                Font = Theme.FontBodyBold,
                ForeColor = Theme.AccentHover,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 24,
                TextAlign = ContentAlignment.MiddleRight
            };

            FlowLayoutPanel ipBtns = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 44,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };

            Button bDhcp = MakeChoicePill("✨ خودکار روی مودم (DHCP — پیشنهادی)", _ipMode == IpModePreference.AutoDhcp);
            bDhcp.Width = 275;
            Button bStatic = MakeChoicePill("🔢 رنج آی‌پی ثابت دستی (مثلاً 192.168.137.x)", _ipMode == IpModePreference.StaticRange);
            bStatic.Width = 285;

            ipBtns.Controls.Add(bDhcp);
            ipBtns.Controls.Add(bStatic);

            // Static IP Details (Only visible when user picks Static!)
            _staticDetailsBox = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = Color.Transparent,
                Visible = (_ipMode == IpModePreference.StaticRange),
                Padding = new Padding(0, 4, 0, 0)
            };

            FlowLayoutPanel staticFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent
            };

            _txtPrefix = Theme.CreateInput(string.IsNullOrEmpty(_config.PreferredIpPrefix) ? "192.168.137" : _config.PreferredIpPrefix, 110);
            _txtPrefix.RightToLeft = RightToLeft.No;

            _cbRoleStatic = Theme.CreateCombo(185);
            _cbRoleStatic.Items.Add("این سیستم سرور است (.1)");
            _cbRoleStatic.Items.Add("این سیستم کلاینت است (.2)");
            _cbRoleStatic.SelectedIndex = _isStaticClient ? 1 : 0;

            _cbAdapter = Theme.CreateCombo(165);
            List<AdapterInfo> adapters = NetworkConfigService.GetNetworkAdapters();
            AdapterInfo primary = DiagnosticsService.FindPrimaryPhysicalAdapter();
            int selIdx = 0;
            for (int i = 0; i < adapters.Count; i++)
            {
                _cbAdapter.Items.Add(adapters[i].Name);
                if (primary != null && adapters[i].Name == primary.Name) selIdx = i;
            }
            if (_cbAdapter.Items.Count > 0) _cbAdapter.SelectedIndex = selIdx;

            staticFlow.Controls.Add(MakeMiniLabel("رنج:"));
            staticFlow.Controls.Add(_txtPrefix);
            staticFlow.Controls.Add(MakeMiniLabel("نقش:"));
            staticFlow.Controls.Add(_cbRoleStatic);
            staticFlow.Controls.Add(MakeMiniLabel("کارت:"));
            staticFlow.Controls.Add(_cbAdapter);
            _staticDetailsBox.Controls.Add(staticFlow);

            bDhcp.Click += delegate
            {
                _ipMode = IpModePreference.AutoDhcp;
                StylePill(bDhcp, true);
                StylePill(bStatic, false);
                _staticDetailsBox.Visible = false;
            };
            bStatic.Click += delegate
            {
                _ipMode = IpModePreference.StaticRange;
                StylePill(bDhcp, false);
                StylePill(bStatic, true);
                _staticDetailsBox.Visible = true;
            };

            // Workgroup simple row
            FlowLayoutPanel wgFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 40,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 6, 0, 0)
            };

            string currentWg = SystemInfoService.GetWorkgroup();
            _txtWorkgroup = Theme.CreateInput(string.IsNullOrEmpty(_config.PreferredWorkgroup) ? "WORKGROUP" : _config.PreferredWorkgroup, 130);
            _txtWorkgroup.RightToLeft = RightToLeft.No;

            wgFlow.Controls.Add(MakeMiniLabel("نام Workgroup مشترک:"));
            wgFlow.Controls.Add(_txtWorkgroup);
            wgFlow.Controls.Add(MakeMiniLabel("(فعلی این سیستم: " + currentWg + ")"));

            ipCard.Controls.Add(wgFlow);
            ipCard.Controls.Add(_staticDetailsBox);
            ipCard.Controls.Add(ipBtns);
            ipCard.Controls.Add(lblIpQ);

            // 3. Collapsible Selective Controls (HIDDEN by default so UI stays super clean!)
            Panel advHeader = new Panel { Dock = DockStyle.Top, Height = 30, BackColor = Color.Transparent };
            LinkLabel lnkAdv = new LinkLabel
            {
                Text = "انتخاب دستی و جداگانه موارد اصلاح (اختیاری — پیش‌فرض همه هوشمند انجام می‌شود) ▾",
                Font = Theme.FontSmall,
                LinkColor = Theme.TextSecondary,
                ActiveLinkColor = Theme.AccentHover,
                Dock = DockStyle.Right,
                AutoSize = true,
                Padding = new Padding(0, 6, 0, 0)
            };
            advHeader.Controls.Add(lnkAdv);

            _advancedTogglePanel = Theme.CreateCard(10);
            _advancedTogglePanel.Dock = DockStyle.Top;
            _advancedTogglePanel.Height = 115;
            _advancedTogglePanel.Visible = false;
            _advancedExpanded = false;

            FlowLayoutPanel chkFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                WrapContents = true
            };

            _chkFixIp = MakeOptCheck("اصلاح خودکار رنج آی‌پی / DHCP", true);
            _chkFixWorkgroup = MakeOptCheck("هماهنگ‌سازی Workgroup", true);
            _chkFixFirewallSmb = MakeOptCheck("فایروال، Private، پینگ و SMB (ویندوز 7 تا 11)", true);
            _chkFixServices = MakeOptCheck("فعال‌سازی سرویس‌های شبکه ویندوز", true);
            _chkFlushCaches = MakeOptCheck("پاک‌سازی کش DNS، ARP و NetBIOS", true);
            _chkDeepReset = MakeOptCheck("ریست عمیق Winsock و TCP/IP (نیازمند ریستارت)", _goalScenario == ScenarioType.DiagnosticsOnly);

            chkFlow.Controls.Add(_chkFixIp);
            chkFlow.Controls.Add(_chkFixWorkgroup);
            chkFlow.Controls.Add(_chkFixFirewallSmb);
            chkFlow.Controls.Add(_chkFixServices);
            chkFlow.Controls.Add(_chkFlushCaches);
            chkFlow.Controls.Add(_chkDeepReset);
            _advancedTogglePanel.Controls.Add(chkFlow);

            lnkAdv.Click += delegate
            {
                _advancedExpanded = !_advancedExpanded;
                _advancedTogglePanel.Visible = _advancedExpanded;
                lnkAdv.Text = _advancedExpanded
                    ? "بستن انتخاب دستی موارد ▴"
                    : "انتخاب دستی و جداگانه موارد اصلاح (اختیاری — پیش‌فرض همه هوشمند انجام می‌شود) ▾";
            };

            scroll.Controls.Add(_advancedTogglePanel);
            scroll.Controls.Add(advHeader);
            scroll.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            scroll.Controls.Add(ipCard);
            scroll.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            scroll.Controls.Add(topoCard);

            _bodyHost.Controls.Add(scroll);
        }

        private Button MakeChoicePill(string text, bool active)
        {
            Button b = new Button
            {
                Text = text,
                Size = new Size(210, 34),
                FlatStyle = FlatStyle.Flat,
                Font = Theme.FontSmall,
                Cursor = Cursors.Hand,
                Margin = new Padding(4),
                RightToLeft = RightToLeft.Yes
            };
            b.FlatAppearance.BorderSize = 1;
            StylePill(b, active);
            return b;
        }

        private void StylePill(Button b, bool active)
        {
            b.BackColor = active ? Theme.Accent : Theme.BgInput;
            b.ForeColor = active ? Color.White : Theme.TextSecondary;
            b.FlatAppearance.BorderColor = active ? Theme.AccentHover : Theme.Border;
            b.Font = active ? Theme.FontBodyBold : Theme.FontSmall;
        }

        private Label MakeMiniLabel(string text)
        {
            return new Label
            {
                Text = text,
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                AutoSize = true,
                Padding = new Padding(4, 6, 4, 0)
            };
        }

        private CheckBox MakeOptCheck(string text, bool isChecked)
        {
            return new CheckBox
            {
                Text = text,
                Checked = isChecked,
                ForeColor = Theme.TextPrimary,
                BackColor = Color.Transparent,
                Font = Theme.FontSmall,
                AutoSize = true,
                Margin = new Padding(8, 4, 8, 4)
            };
        }

        private void OnNextClicked(object sender, EventArgs e)
        {
            if (_step == 1)
            {
                ShowStep(2);
            }
            else if (_step == 2)
            {
                // Save preferences to config
                if (_goalScenario == ScenarioType.DirectCable || _goalScenario == ScenarioType.Server)
                {
                    _config.Scenario = (_ipMode == IpModePreference.StaticRange && _cbRoleStatic.SelectedIndex == 1)
                        ? ScenarioType.Client
                        : _goalScenario;
                }
                else
                {
                    _config.Scenario = _goalScenario;
                }
                _config.Topology = _topology;
                _config.IpMode = _ipMode;
                _config.PreferredIpPrefix = string.IsNullOrWhiteSpace(_txtPrefix.Text) ? "192.168.137" : _txtPrefix.Text.Trim();
                _config.PreferredWorkgroup = string.IsNullOrWhiteSpace(_txtWorkgroup.Text) ? "WORKGROUP" : _txtWorkgroup.Text.Trim();
                _config.PreferPrivateProfile = true;
                _config.FirstRunCompleted = true;
                _config.Save();

                ShowStep(3);
            }
            else
            {
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
        }

        private void BuildStep3AndRun()
        {
            _progress = new ProgressBar
            {
                Dock = DockStyle.Top,
                Height = 16,
                Minimum = 0,
                Maximum = 100
            };

            Panel logCard = Theme.CreateAccentCard(12, Theme.Success);
            logCard.Dock = DockStyle.Fill;

            _logBox = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.BgInput,
                ForeColor = Theme.TextPrimary,
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                Font = Theme.FontBody,
                RightToLeft = RightToLeft.Yes
            };
            logCard.Controls.Add(_logBox);

            _bodyHost.Controls.Add(logCard);
            _bodyHost.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            _bodyHost.Controls.Add(_progress);

            bool doIp = _chkFixIp.Checked;
            bool doWg = _chkFixWorkgroup.Checked;
            bool doFwSmb = _chkFixFirewallSmb.Checked;
            bool doSvc = _chkFixServices.Checked;
            bool doFlush = _chkFlushCaches.Checked;
            bool doDeep = _chkDeepReset.Checked;
            string adapterName = (_ipMode == IpModePreference.StaticRange && _cbAdapter != null && _cbAdapter.SelectedItem != null)
                ? _cbAdapter.SelectedItem.ToString()
                : null;

            _running = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool needsReboot = false;
                int fixedCount = 0;

                try
                {
                    AppendLog("💾 گام ۱: ذخیره بکاپ امن از تنظیمات فعلی شبکه...", 10);
                    string bkp = NetworkConfigService.CreateBackup();
                    AppendLog("✔ بکاپ ذخیره شد: " + System.IO.Path.GetFileName(bkp), 18);

                    AppendLog("🔍 گام ۲: اسکن هوشمند وضعیت فعلی شبکه...", 25);
                    List<CheckItem> items = DiagnosticsService.RunChecklist(_config);

                    if (doIp)
                    {
                        foreach (CheckItem it in items)
                        {
                            if (it.Id == "ip_mode_check" && it.Status != CheckStatus.Ok)
                            {
                                string msg;
                                AppendLog("🔧 اصلاح رنج آی‌پی / DHCP ...", 38);
                                if (DiagnosticsService.FixIpModeMatch(_config, adapterName, out msg))
                                {
                                    fixedCount++;
                                    AppendLog("✔ " + msg, 45);
                                }
                                else
                                {
                                    AppendLog("⚠ " + msg, 45);
                                }
                            }
                        }
                    }

                    if (doWg)
                    {
                        foreach (CheckItem it in items)
                        {
                            if (it.Id == "workgroup" && it.Status != CheckStatus.Ok)
                            {
                                string msg;
                                if (DiagnosticsService.FixCheckItem("workgroup", _config, out msg))
                                {
                                    fixedCount++;
                                    needsReboot = true;
                                    AppendLog("✔ " + msg, 55);
                                }
                            }
                        }
                    }

                    if (doFwSmb)
                    {
                        AppendLog("🔧 بررسی و اصلاح پروفایل Private، فایروال، پینگ، SMBv2، Guest Auth و باگ ویندوز 11...", 65);
                        string[] fwIds = new string[] { "net_profile", "fw_ping", "fw_net32", "fw_smb", "smb2", "guest_auth", "smb_signing", "lm_compat", "guest_share", "netbios" };
                        foreach (CheckItem it in items)
                        {
                            if (it.Status != CheckStatus.Ok && Array.IndexOf(fwIds, it.Id) >= 0)
                            {
                                string msg;
                                if (DiagnosticsService.FixCheckItem(it.Id, _config, out msg))
                                {
                                    fixedCount++;
                                    AppendLog("✔ " + it.Title, 74);
                                }
                            }
                        }
                    }

                    if (doSvc)
                    {
                        AppendLog("🔧 بررسی و اجرای سرویس‌های حیاتی شبکه ویندوز...", 82);
                        string[] svcs = new string[] { "LanmanServer", "LanmanWorkstation", "fdPHost", "FDResPub", "SSDPSRV", "upnphost", "lmhosts", "Dnscache", "Dhcp", "NlaSvc", "netprofm" };
                        int svcOk = 0;
                        foreach (string s in svcs)
                        {
                            if (DiagnosticsService.EnsureServiceRunning(s)) svcOk++;
                        }
                        if (_topology == ConnectionTopology.LanAndWifi || _topology == ConnectionTopology.WifiToWifi || _topology == ConnectionTopology.SameWifiRouter)
                            DiagnosticsService.EnsureServiceRunning("WlanSvc");
                        if (_goalScenario == ScenarioType.Server)
                            DiagnosticsService.EnsureServiceRunning("SharedAccess");
                        AppendLog(string.Format("✔ {0} سرویس حیاتی شبکه بررسی و فعال شدند.", svcOk), 88);
                    }

                    if (doFlush)
                    {
                        AppendLog("🧹 پاک‌سازی کش DNS، جدول ARP و کش نام‌های NetBIOS...", 92);
                        CommandRunner.Run("ipconfig", "/flushdns");
                        CommandRunner.Run("nbtstat", "-R");
                        CommandRunner.Run("netsh", "interface ip delete arpcache");
                    }

                    if (doDeep)
                    {
                        AppendLog("🛠 اجرای ریست عمیق Winsock و TCP/IP...", 96);
                        CommandRunner.Run("netsh", "winsock reset");
                        CommandRunner.Run("netsh", "int ip reset");
                        needsReboot = true;
                    }

                    AppliedChanges = true;
                    AppendLog("", 100);
                    AppendLog("══════════════════════════════════════════════════", 100);
                    AppendLog(string.Format("🎉 بهینه‌سازی هوشمند کامل شد! ({0} مورد ناهماهنگ اصلاح گردید)", fixedCount), 100);
                    if (needsReboot)
                    {
                        AppendLog("🔄 نکته مهم: به دلیل تغییر Workgroup یا ریست Winsock، یک‌بار ویندوز را ریستارت کنید.", 100);
                    }
                    if (_topology == ConnectionTopology.LanAndWifi || _topology == ConnectionTopology.WifiToWifi)
                    {
                        AppendLog("📶 یادآوری وایرلس: اگر بین دو سیستم روی وای‌فای پینگ نداشتید، گزینه AP Isolation را در مودم خاموش کنید.", 100);
                    }
                    AppendLog("💡 اگر سیستم دوم هم Net32 را باز کند، به صورت خودکار همدیگر را پیدا و تست می‌کنند.", 100);
                }
                catch (Exception ex)
                {
                    AppendLog("✖ خطای غیرمنتظره: " + ex.Message, 100);
                }
                finally
                {
                    _running = false;
                    if (!this.IsDisposed && this.IsHandleCreated)
                    {
                        this.BeginInvoke((MethodInvoker)delegate
                        {
                            _lblTitle.Text = "بهینه‌سازی هوشمند با موفقیت پایان یافت ✔";
                            _btnNext.Enabled = true;
                        });
                    }
                }
            });
        }

        private void AppendLog(string line, int progressPct)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            this.BeginInvoke((MethodInvoker)delegate
            {
                _progress.Value = Math.Min(100, Math.Max(0, progressPct));
                if (line != null)
                {
                    _logBox.AppendText(line + Environment.NewLine);
                    _logBox.ScrollToCaret();
                }
            });
        }
    }
}
