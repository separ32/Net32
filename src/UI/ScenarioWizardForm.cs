using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Net32.Models;
using Net32.Services;

namespace Net32.UI
{
    public class ScenarioWizardForm : Form
    {
        public ScenarioType SelectedScenario { get; private set; }
        public ConnectionTopology SelectedTopology { get; private set; }
        public IpModePreference SelectedIpMode { get; private set; }
        public string PreferredIpPrefix { get; private set; }
        public string PreferredWorkgroup { get; private set; }
        public bool PreferPrivateProfile { get; private set; }
        public bool RunAutoFixNow { get; private set; }

        private ScenarioType _currentChoice;
        private Panel _cardsPanel;
        private ComboBox _cbTopology;
        private ComboBox _cbIpMode;
        private TextBox _txtIpPrefix;
        private TextBox _txtWorkgroup;
        private CheckBox _chkPrivateProfile;
        private CheckBox _chkAutoFix;
        private Button _btnStart;

        public ScenarioWizardForm(AppConfig existing)
        {
            AppConfig cfg = existing ?? new AppConfig();
            _currentChoice = cfg.Scenario == ScenarioType.None ? ScenarioType.FileSharingOnly : cfg.Scenario;
            SelectedScenario = _currentChoice;
            SelectedTopology = cfg.Topology;
            SelectedIpMode = cfg.IpMode;
            PreferredIpPrefix = cfg.PreferredIpPrefix;
            PreferredWorkgroup = cfg.PreferredWorkgroup;
            PreferPrivateProfile = cfg.PreferPrivateProfile;

            this.Text = "ویزارد هوشمند راه‌اندازی Net32 v" + AppInfo.Version;
            this.Size = new Size(820, 710);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Theme.BgMain;
            this.ForeColor = Theme.TextPrimary;
            this.RightToLeft = RightToLeft.Yes;
            this.Icon = IconGenerator.CreateAppIcon();

            BuildUI();
        }

        private void BuildUI()
        {
            // Gradient Header with Vector Network Logo
            DoubleBufferedPanel header = new DoubleBufferedPanel();
            header.Dock = DockStyle.Top;
            header.Height = 96;
            header.Padding = new Padding(20, 14, 86, 10);
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (LinearGradientBrush grad = new LinearGradientBrush(
                    header.ClientRectangle,
                    Color.FromArgb(15, 23, 42),
                    Color.FromArgb(24, 38, 72),
                    0f))
                {
                    e.Graphics.FillRectangle(grad, header.ClientRectangle);
                }
                IconGenerator.DrawBrandLogo(e.Graphics, new Rectangle(header.Width - 72, 20, 54, 54));
            };

            Label lblTitle = new Label();
            lblTitle.Text = "خوش آمدید به Net32 — انتخاب سناریو و پیش‌تنظیمات شبکه";
            lblTitle.Font = Theme.FontTitle;
            lblTitle.ForeColor = Theme.TextPrimary;
            lblTitle.BackColor = Color.Transparent;
            lblTitle.Dock = DockStyle.Top;
            lblTitle.Height = 32;
            lblTitle.TextAlign = ContentAlignment.MiddleRight;

            Label lblSub = new Label();
            lblSub.Text = string.Format("سیستم فعلی: {0}  |  آی‌پی: {1}  |  Workgroup فعلی: {2}",
                SystemInfoService.GetOsFriendlyName(), SystemInfoService.GetPrimaryLocalIp(), SystemInfoService.GetWorkgroup());
            lblSub.Font = Theme.FontSmall;
            lblSub.ForeColor = Theme.AccentHover;
            lblSub.BackColor = Color.Transparent;
            lblSub.Dock = DockStyle.Fill;
            lblSub.TextAlign = ContentAlignment.MiddleRight;

            header.Controls.Add(lblSub);
            header.Controls.Add(lblTitle);

            // Footer
            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = 68;
            footer.BackColor = Theme.BgSidebar;
            footer.Padding = new Padding(20, 14, 20, 14);

            _btnStart = Theme.CreateButton("تایید و شروع (بررسی خودکار) ◀", Theme.Success, 230, 38);
            _btnStart.Dock = DockStyle.Left;
            _btnStart.Click += delegate(object s, EventArgs e)
            {
                SelectedScenario = _currentChoice;
                SelectedTopology = (ConnectionTopology)_cbTopology.SelectedIndex;
                SelectedIpMode = (IpModePreference)_cbIpMode.SelectedIndex;
                PreferredIpPrefix = _txtIpPrefix.Text.Trim();
                PreferredWorkgroup = string.IsNullOrWhiteSpace(_txtWorkgroup.Text) ? "WORKGROUP" : _txtWorkgroup.Text.Trim();
                PreferPrivateProfile = _chkPrivateProfile.Checked;
                RunAutoFixNow = _chkAutoFix.Checked;
                this.DialogResult = DialogResult.OK;
                this.Close();
            };

            _chkAutoFix = new CheckBox();
            _chkAutoFix.Text = "پیش‌فرض همه مشکلات قابل اصلاح (فایروال، پینگ، SMB، سرویس‌ها) خودکار بررسی و رفع شوند";
            _chkAutoFix.Checked = true;
            _chkAutoFix.ForeColor = Theme.TextPrimary;
            _chkAutoFix.Font = Theme.FontSmall;
            _chkAutoFix.Dock = DockStyle.Right;
            _chkAutoFix.Width = 530;
            _chkAutoFix.CheckAlign = ContentAlignment.MiddleRight;
            _chkAutoFix.TextAlign = ContentAlignment.MiddleRight;

            footer.Controls.Add(_btnStart);
            footer.Controls.Add(_chkAutoFix);

            // Pre-flight Network Preferences Card (Topology + IP Mode + Workgroup + Private/Public)
            Panel prefsCard = Theme.CreateAccentCard(12, Theme.Accent);
            prefsCard.Dock = DockStyle.Bottom;
            prefsCard.Height = 148;

            Label lblPrefsTitle = new Label
            {
                Text = "تنظیمات دلخواه شبکه (قبل از اعمال تغییرات):",
                Font = Theme.FontBodyBold,
                ForeColor = Theme.AccentHover,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 22,
                TextAlign = ContentAlignment.MiddleRight
            };

            TableLayoutPanel pGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 3,
                BackColor = Color.Transparent,
                RightToLeft = RightToLeft.Yes
            };
            pGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            pGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

            _cbTopology = Theme.CreateCombo(220);
            _cbTopology.Items.Add("🔌 کابل لن به لن (LAN + LAN)");
            _cbTopology.Items.Add("🔌📶 ترکیب لن و وایرلس (LAN + Wi-Fi)");
            _cbTopology.Items.Add("📶 ترکیب وایرلس و وایرلس (Wi-Fi + Wi-Fi)");
            _cbTopology.SelectedIndex = (int)SelectedTopology;

            _cbIpMode = Theme.CreateCombo(220);
            _cbIpMode.Items.Add("آی‌پی خودکار (DHCP / اتوماتیک روی Workgroup)");
            _cbIpMode.Items.Add("رنج آی‌پی ثابت دستی (Static IP Range)");
            _cbIpMode.SelectedIndex = (int)SelectedIpMode;

            _txtWorkgroup = Theme.CreateInput(string.IsNullOrEmpty(PreferredWorkgroup) ? "WORKGROUP" : PreferredWorkgroup, 140);
            _txtWorkgroup.RightToLeft = RightToLeft.No;

            _txtIpPrefix = Theme.CreateInput(string.IsNullOrEmpty(PreferredIpPrefix) ? "192.168.137" : PreferredIpPrefix, 140);
            _txtIpPrefix.RightToLeft = RightToLeft.No;
            _txtIpPrefix.Enabled = (SelectedIpMode == IpModePreference.StaticRange);

            _cbIpMode.SelectedIndexChanged += delegate(object s, EventArgs e)
            {
                _txtIpPrefix.Enabled = (_cbIpMode.SelectedIndex == 1);
            };

            _chkPrivateProfile = new CheckBox
            {
                Text = "پروفایل شبکه به حالت خصوصی (Private) تنظیم شود (برای اشتراک فایل و دیده‌شدن سیستم‌ها ضروری است)",
                Checked = PreferPrivateProfile,
                ForeColor = Theme.TextPrimary,
                BackColor = Color.Transparent,
                Font = Theme.FontSmall,
                AutoSize = true
            };

            pGrid.Controls.Add(MakePrefLbl("نوع اتصال سیستم‌ها:"), 0, 0);
            pGrid.Controls.Add(_cbTopology, 1, 0);
            pGrid.Controls.Add(MakePrefLbl("نام Workgroup مشترک:"), 2, 0);
            pGrid.Controls.Add(_txtWorkgroup, 3, 0);

            pGrid.Controls.Add(MakePrefLbl("روش آی‌پی‌دهی:"), 0, 1);
            pGrid.Controls.Add(_cbIpMode, 1, 1);
            pGrid.Controls.Add(MakePrefLbl("رنج آی‌پی (مثلاً 192.168.137):"), 2, 1);
            pGrid.Controls.Add(_txtIpPrefix, 3, 1);

            pGrid.Controls.Add(_chkPrivateProfile, 0, 2);
            pGrid.SetColumnSpan(_chkPrivateProfile, 4);

            prefsCard.Controls.Add(pGrid);
            prefsCard.Controls.Add(lblPrefsTitle);

            Panel prefsWrap = new Panel { Dock = DockStyle.Bottom, Height = 160, Padding = new Padding(20, 4, 20, 8), BackColor = Theme.BgMain };
            prefsWrap.Controls.Add(prefsCard);

            // Scenario Cards
            _cardsPanel = new Panel();
            _cardsPanel.Dock = DockStyle.Fill;
            _cardsPanel.Padding = new Padding(20, 10, 20, 4);
            _cardsPanel.AutoScroll = true;

            AddScenarioCard(
                ScenarioType.Server,
                "1. سرور (Server — اشتراک‌گذار اینترنت و فایل)",
                "این سیستم اینترنت دارد (وایرلس یا لن) و اینترنت/فایل را از طریق لن یا هات‌اسپات وایرلس به سیستم‌های دیگر می‌دهد.",
                Theme.Accent);

            AddScenarioCard(
                ScenarioType.Client,
                "2. کلاینت (Client — دریافت‌کننده اینترنت و فایل)",
                "این سیستم از طریق لن یا وایرلس به سرور وصل می‌شود تا اینترنت بگیرد یا به پوشه‌های اشتراکی دسترسی داشته باشد.",
                Theme.Success);

            AddScenarioCard(
                ScenarioType.FileSharingOnly,
                "3. اشتراک‌گذاری فایل در شبکه محلی (LAN / Wi-Fi)",
                "هر دو سیستم به یک مودم یا روتر وصل هستند (لن+لن، لن+وایرلس یا وایرلس+وایرلس) و فقط می‌خواهید بدون خطا فایل تبادل کنید.",
                Theme.Purple);

            AddScenarioCard(
                ScenarioType.DirectCable,
                "4. اتصال مستقیم دو کامپیوتر با کابل لن (بدون مودم)",
                "کابل لن مستقیم بین دو سیستم وصل است؛ رنج آی‌پی ثابت جفت‌شونده (192.168.137.1 و .2) تنظیم می‌شود.",
                Theme.Warning);

            AddScenarioCard(
                ScenarioType.DiagnosticsOnly,
                "5. فقط عیب‌یابی و رفع مشکل شبکه (ویندوز 7 ↔ 10/11)",
                "بررسی و اصلاح خودکار فایروال، پینگ، SMBv2، دسترسی مهمان، NTLMv2 و سرویس‌های شبکه بدون تغییر ساختار آی‌پی.",
                Color.FromArgb(236, 72, 153));

            this.Controls.Add(_cardsPanel);
            this.Controls.Add(prefsWrap);
            this.Controls.Add(header);
            this.Controls.Add(footer);

            RefreshCardSelection();
        }

        private Label MakePrefLbl(string text)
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

        private void AddScenarioCard(ScenarioType type, string title, string desc, Color badgeColor)
        {
            Panel wrapper = new Panel();
            wrapper.Dock = DockStyle.Top;
            wrapper.Height = 72;
            wrapper.Padding = new Padding(0, 0, 0, 8);

            RoundedCard card = new RoundedCard();
            card.Dock = DockStyle.Fill;
            card.CardColor = Theme.BgCard;
            card.BorderColor = Theme.Border;
            card.AccentRightColor = badgeColor;
            card.CornerRadius = 9;
            card.Cursor = Cursors.Hand;
            card.Tag = new object[] { type, badgeColor };
            card.Padding = new Padding(14, 7, 18, 7);

            Label lblTitle = new Label();
            lblTitle.Text = title;
            lblTitle.Font = Theme.FontBodyBold;
            lblTitle.ForeColor = Theme.TextPrimary;
            lblTitle.BackColor = Color.Transparent;
            lblTitle.Dock = DockStyle.Top;
            lblTitle.Height = 22;
            lblTitle.TextAlign = ContentAlignment.MiddleRight;
            lblTitle.Cursor = Cursors.Hand;

            Label lblDesc = new Label();
            lblDesc.Text = desc;
            lblDesc.Font = Theme.FontSmall;
            lblDesc.ForeColor = Theme.TextSecondary;
            lblDesc.BackColor = Color.Transparent;
            lblDesc.Dock = DockStyle.Fill;
            lblDesc.TextAlign = ContentAlignment.TopRight;
            lblDesc.Cursor = Cursors.Hand;

            EventHandler selectHandler = delegate(object s, EventArgs e)
            {
                _currentChoice = type;
                if (type == ScenarioType.DirectCable)
                {
                    _cbTopology.SelectedIndex = 0; // LAN + LAN
                    _cbIpMode.SelectedIndex = 1;   // Static Range
                }
                RefreshCardSelection();
            };

            card.Click += selectHandler;
            lblTitle.Click += selectHandler;
            lblDesc.Click += selectHandler;

            card.Controls.Add(lblDesc);
            card.Controls.Add(lblTitle);
            wrapper.Controls.Add(card);

            _cardsPanel.Controls.Add(wrapper);
            _cardsPanel.Controls.SetChildIndex(wrapper, 0);
        }

        private void RefreshCardSelection()
        {
            foreach (Control wrapper in _cardsPanel.Controls)
            {
                foreach (Control c in wrapper.Controls)
                {
                    RoundedCard rc = c as RoundedCard;
                    if (rc != null && rc.Tag is object[])
                    {
                        object[] info = (object[])rc.Tag;
                        ScenarioType t = (ScenarioType)info[0];
                        Color badge = (Color)info[1];
                        bool sel = (t == _currentChoice);
                        rc.CardColor = sel ? Color.FromArgb(26, 46, 82) : Theme.BgCard;
                        rc.BorderColor = sel ? badge : Theme.Border;
                        rc.Invalidate();
                    }
                }
            }
        }
    }
}
