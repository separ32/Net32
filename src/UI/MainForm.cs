using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using Net32.Models;
using Net32.Services;
using Net32.UI.Panels;

namespace Net32.UI
{
    public class MainForm : Form
    {
        private readonly AppConfig _config;
        private readonly PeerNetworkService _peerService;

        private Panel _contentHost;
        private Panel _sidebar;
        private Label _lblStatusBar;
        private Label _lblHeaderRole;

        private readonly Dictionary<string, Control> _panels = new Dictionary<string, Control>();
        private readonly Dictionary<string, Button> _navButtons = new Dictionary<string, Button>();

        private DashboardPanel _dashboardPanel;
        private ChecklistPanel _checklistPanel;
        private PeerConnectPanel _peerPanel;
        private IpAndIcsPanel _ipPanel;
        private FileSharePanel _sharePanel;
        private ServicesManagerPanel _servicesPanel;
        private RepairToolsPanel _repairPanel;
        private TerminalPanel _terminalPanel;
        private HelpAndUpdatePanel _helpPanel;

        public MainForm(AppConfig config)
        {
            _config = config;
            _peerService = new PeerNetworkService(_config);

            this.Text = AppInfo.DisplayName + " v" + AppInfo.Version;
            this.Size = new Size(1120, 740);
            this.MinimumSize = new Size(960, 640);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Theme.BgMain;
            this.ForeColor = Theme.TextPrimary;
            this.Icon = IconGenerator.CreateAppIcon();

            BuildLayout();
            InitializePanels();
            NavigateTo("dashboard");

            _peerService.FileReceived += OnPeerFileReceived;
            _peerService.Start();

            this.FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                _peerService.Stop();
            };
        }

        private void BuildLayout()
        {
            // Right Sidebar
            _sidebar = new DoubleBufferedPanel();
            _sidebar.Dock = DockStyle.Right;
            _sidebar.Width = 238;
            _sidebar.BackColor = Theme.BgSidebar;
            _sidebar.Padding = new Padding(10, 14, 10, 12);

            DoubleBufferedPanel brandBox = new DoubleBufferedPanel { Dock = DockStyle.Top, Height = 86, BackColor = Theme.BgSidebar };
            brandBox.Paint += delegate(object s, PaintEventArgs e)
            {
                IconGenerator.DrawBrandLogo(e.Graphics, new Rectangle(brandBox.Width - 54, 14, 46, 46));
            };

            Label lblBrand = new Label
            {
                Text = "Net32",
                Font = new Font("Tahoma", 16.5F, FontStyle.Bold),
                ForeColor = Theme.AccentHover,
                BackColor = Color.Transparent,
                Location = new Point(10, 14),
                Size = new Size(146, 30),
                TextAlign = ContentAlignment.MiddleRight
            };
            Label lblBrandSub = new Label
            {
                Text = "دستیار شبکه (Win 7 - 11)",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Location = new Point(10, 44),
                Size = new Size(146, 20),
                TextAlign = ContentAlignment.MiddleRight
            };
            brandBox.Controls.Add(lblBrand);
            brandBox.Controls.Add(lblBrandSub);

            Panel navStack = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 0) };

            AddNavButton(navStack, "help", "📘  راهنما و بروزرسانی");
            AddNavButton(navStack, "terminal", "⌨  ترمینال زنده شبکه");
            AddNavButton(navStack, "repair", "🛠  ریست شبکه و بکاپ");
            AddNavButton(navStack, "services", "⚙  سرویس‌های ویندوز");
            AddNavButton(navStack, "share", "📁  اشتراک‌گذاری پوشه");
            AddNavButton(navStack, "ipics", "🌐  آی‌پی، وایرلس و ICS");
            AddNavButton(navStack, "peer", "🔗  ارتباط با سیستم مقابل");
            AddNavButton(navStack, "checklist", "✔  چک‌لیست و رفع مشکل");
            AddNavButton(navStack, "dashboard", "🏠  داشبورد (حالت ساده)");

            Button btnWizard = Theme.CreateButton("⚙ ویزارد سناریو و تنظیمات", Theme.Purple, 214, 38);
            btnWizard.Dock = DockStyle.Bottom;
            btnWizard.Click += delegate(object s, EventArgs e) { OpenScenarioWizard(); };

            _sidebar.Controls.Add(navStack);
            _sidebar.Controls.Add(brandBox);
            _sidebar.Controls.Add(btnWizard);

            // Top Gradient Header
            DoubleBufferedPanel topBar = new DoubleBufferedPanel();
            topBar.Dock = DockStyle.Top;
            topBar.Height = 48;
            topBar.Padding = new Padding(16, 0, 16, 0);
            topBar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (LinearGradientBrush grad = new LinearGradientBrush(
                    topBar.ClientRectangle,
                    Color.FromArgb(15, 23, 42),
                    Color.FromArgb(24, 38, 70),
                    0f))
                {
                    e.Graphics.FillRectangle(grad, topBar.ClientRectangle);
                }
                using (Pen line = new Pen(Theme.Border, 1))
                {
                    e.Graphics.DrawLine(line, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
                }
            };

            _lblHeaderRole = new Label
            {
                Text = FormatHeaderRole(),
                Font = Theme.FontBodyBold,
                ForeColor = Theme.AccentHover,
                BackColor = Color.Transparent,
                Dock = DockStyle.Right,
                AutoSize = false,
                Width = 600,
                TextAlign = ContentAlignment.MiddleRight,
                RightToLeft = RightToLeft.Yes
            };

            Label lblAdminBadge = new Label
            {
                Text = "🛡 Administrator  |  v" + AppInfo.Version,
                Font = Theme.FontSmall,
                ForeColor = Theme.Success,
                BackColor = Color.Transparent,
                Dock = DockStyle.Left,
                Width = 220,
                TextAlign = ContentAlignment.MiddleLeft
            };

            topBar.Controls.Add(_lblHeaderRole);
            topBar.Controls.Add(lblAdminBadge);

            // Bottom Status Bar
            Panel statusBar = new Panel();
            statusBar.Dock = DockStyle.Bottom;
            statusBar.Height = 28;
            statusBar.BackColor = Theme.BgSidebar;
            statusBar.Padding = new Padding(12, 0, 12, 0);

            _lblStatusBar = new Label
            {
                Text = "آماده به کار | سرویس شناسایی خودکار Net32 (لن و وایرلس) روی پورت 43232-43234 فعال است.",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight,
                RightToLeft = RightToLeft.Yes
            };
            statusBar.Controls.Add(_lblStatusBar);

            // Content Host
            _contentHost = new DoubleBufferedPanel();
            _contentHost.Dock = DockStyle.Fill;
            _contentHost.BackColor = Theme.BgMain;

            this.Controls.Add(_contentHost);
            this.Controls.Add(topBar);
            this.Controls.Add(statusBar);
            this.Controls.Add(_sidebar);
        }

        private string FormatHeaderRole()
        {
            return string.Format("{0}  •  {1}",
                AppConfig.GetScenarioTitle(_config.Scenario),
                AppConfig.GetTopologyTitle(_config.Topology));
        }

        private void AddNavButton(Panel parent, string key, string text)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Dock = DockStyle.Top;
            btn.Height = 44;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.BackColor = Theme.BgSidebar;
            btn.ForeColor = Theme.TextPrimary;
            btn.Font = Theme.FontBodyBold;
            btn.TextAlign = ContentAlignment.MiddleRight;
            btn.Padding = new Padding(0, 0, 12, 0);
            btn.RightToLeft = RightToLeft.Yes;
            btn.Cursor = Cursors.Hand;
            btn.Click += delegate(object s, EventArgs e) { NavigateTo(key); };

            _navButtons[key] = btn;
            parent.Controls.Add(btn);
        }

        private void InitializePanels()
        {
            _dashboardPanel = new DashboardPanel(_config, NavigateTo, OpenScenarioWizard);
            _checklistPanel = new ChecklistPanel(_config);
            _peerPanel = new PeerConnectPanel(_config, _peerService);
            _ipPanel = new IpAndIcsPanel();
            _sharePanel = new FileSharePanel();
            _servicesPanel = new ServicesManagerPanel();
            _repairPanel = new RepairToolsPanel();
            _terminalPanel = new TerminalPanel();
            _helpPanel = new HelpAndUpdatePanel();

            _panels["dashboard"] = _dashboardPanel;
            _panels["checklist"] = _checklistPanel;
            _panels["peer"] = _peerPanel;
            _panels["ipics"] = _ipPanel;
            _panels["share"] = _sharePanel;
            _panels["services"] = _servicesPanel;
            _panels["repair"] = _repairPanel;
            _panels["terminal"] = _terminalPanel;
            _panels["help"] = _helpPanel;

            foreach (Control c in _panels.Values)
            {
                c.Visible = false;
                _contentHost.Controls.Add(c);
            }
        }

        public void NavigateTo(string key)
        {
            foreach (KeyValuePair<string, Control> kv in _panels)
            {
                kv.Value.Visible = (kv.Key == key);
            }

            foreach (KeyValuePair<string, Button> kv in _navButtons)
            {
                bool active = (kv.Key == key);
                kv.Value.BackColor = active ? Theme.Accent : Theme.BgSidebar;
                kv.Value.ForeColor = Color.White;
            }

            if (key == "dashboard") _dashboardPanel.RefreshSystemSummary();
            else if (key == "ipics") _ipPanel.RefreshAdapters();
            else if (key == "share") _sharePanel.RefreshShares();
            else if (key == "services") _servicesPanel.RefreshServicesAsync();
            else if (key == "peer") _peerPanel.ScanPeers();
        }

        private void OpenScenarioWizard()
        {
            using (ScenarioWizardForm wiz = new ScenarioWizardForm(_config))
            {
                if (wiz.ShowDialog(this) == DialogResult.OK)
                {
                    _config.Scenario = wiz.SelectedScenario;
                    _config.Topology = wiz.SelectedTopology;
                    _config.IpMode = wiz.SelectedIpMode;
                    _config.PreferredIpPrefix = wiz.PreferredIpPrefix;
                    _config.PreferredWorkgroup = wiz.PreferredWorkgroup;
                    _config.PreferPrivateProfile = wiz.PreferPrivateProfile;
                    _config.FirstRunCompleted = true;
                    _config.Save();

                    _lblHeaderRole.Text = FormatHeaderRole();
                    _dashboardPanel.RefreshSystemSummary();
                    _checklistPanel.RunChecksAsync();
                }
            }
        }

        private void OnPeerFileReceived(string senderName, string filePath, long bytes)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            this.BeginInvoke((MethodInvoker)delegate
            {
                _lblStatusBar.Text = string.Format("فایل جدید از {0} دریافت شد: {1}", senderName, Path.GetFileName(filePath));
                DialogResult dr = MessageBox.Show(
                    string.Format("یک فایل جدید از سیستم «{0}» دریافت و ذخیره شد:\n\n{1}\n\nآیا پوشه فایل باز شود؟", senderName, filePath),
                    "دریافت فایل مستقیم (Net32)",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information);

                if (dr == DialogResult.Yes)
                {
                    Process.Start("explorer.exe", "/select,\"" + filePath + "\"");
                }
            });
        }
    }
}
