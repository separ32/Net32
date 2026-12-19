using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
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
        private RepairToolsPanel _repairPanel;
        private HelpAndUpdatePanel _helpPanel;

        public MainForm(AppConfig config)
        {
            _config = config;
            _peerService = new PeerNetworkService(_config);

            this.Text = AppInfo.DisplayName + " v" + AppInfo.Version;
            this.Size = new Size(1080, 720);
            this.MinimumSize = new Size(940, 620);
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
            _sidebar = new Panel();
            _sidebar.Dock = DockStyle.Right;
            _sidebar.Width = 230;
            _sidebar.BackColor = Theme.BgSidebar;
            _sidebar.Padding = new Padding(10, 14, 10, 10);

            Panel brandBox = new Panel { Dock = DockStyle.Top, Height = 72 };
            Label lblBrand = new Label
            {
                Text = "Net32",
                Font = new Font("Tahoma", 18F, FontStyle.Bold),
                ForeColor = Theme.AccentHover,
                Dock = DockStyle.Top,
                Height = 36,
                TextAlign = ContentAlignment.MiddleCenter
            };
            Label lblBrandSub = new Label
            {
                Text = "دستیار هوشمند شبکه محلی (Win 7-11)",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                Dock = DockStyle.Top,
                Height = 22,
                TextAlign = ContentAlignment.MiddleCenter
            };
            brandBox.Controls.Add(lblBrandSub);
            brandBox.Controls.Add(lblBrand);

            Panel navStack = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 10, 0, 0) };

            AddNavButton(navStack, "help", "📘  راهنما و بروزرسانی");
            AddNavButton(navStack, "repair", "🛠  تعمیر و پشتیبان‌گیری");
            AddNavButton(navStack, "share", "📁  اشتراک‌گذاری پوشه");
            AddNavButton(navStack, "ipics", "🌐  آی‌پی و اشتراک اینترنت");
            AddNavButton(navStack, "peer", "🔗  ارتباط با سیستم مقابل");
            AddNavButton(navStack, "checklist", "✔  چک‌لیست و رفع مشکل");
            AddNavButton(navStack, "dashboard", "🏠  داشبورد و وضعیت");

            Button btnWizard = Theme.CreateButton("⚙ تغییر سناریو (ویزارد)", Theme.Purple, 200, 36);
            btnWizard.Dock = DockStyle.Bottom;
            btnWizard.Click += delegate(object s, EventArgs e) { OpenScenarioWizard(); };

            _sidebar.Controls.Add(navStack);
            _sidebar.Controls.Add(brandBox);
            _sidebar.Controls.Add(btnWizard);

            // Top Header
            Panel topBar = new Panel();
            topBar.Dock = DockStyle.Top;
            topBar.Height = 46;
            topBar.BackColor = Color.FromArgb(20, 30, 48);
            topBar.Padding = new Padding(16, 0, 16, 0);

            _lblHeaderRole = new Label
            {
                Text = "نقش فعال: " + AppConfig.GetScenarioTitle(_config.Scenario),
                Font = Theme.FontBodyBold,
                ForeColor = Theme.AccentHover,
                Dock = DockStyle.Right,
                AutoSize = false,
                Width = 480,
                TextAlign = ContentAlignment.MiddleRight,
                RightToLeft = RightToLeft.Yes
            };

            Label lblAdminBadge = new Label
            {
                Text = "🛡 Administrator | v" + AppInfo.Version,
                Font = Theme.FontSmall,
                ForeColor = Theme.Success,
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
                Text = "آماده به کار | سرویس شناسایی خودکار Net32 روی پورت 43232-43234 فعال است.",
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
            btn.Padding = new Padding(0, 0, 10, 0);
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
            _repairPanel = new RepairToolsPanel();
            _helpPanel = new HelpAndUpdatePanel();

            _panels["dashboard"] = _dashboardPanel;
            _panels["checklist"] = _checklistPanel;
            _panels["peer"] = _peerPanel;
            _panels["ipics"] = _ipPanel;
            _panels["share"] = _sharePanel;
            _panels["repair"] = _repairPanel;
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
            else if (key == "peer") _peerPanel.ScanPeers();
        }

        private void OpenScenarioWizard()
        {
            using (ScenarioWizardForm wiz = new ScenarioWizardForm(_config.Scenario))
            {
                if (wiz.ShowDialog(this) == DialogResult.OK)
                {
                    _config.Scenario = wiz.SelectedScenario;
                    _config.FirstRunCompleted = true;
                    _config.Save();

                    _lblHeaderRole.Text = "نقش فعال: " + AppConfig.GetScenarioTitle(_config.Scenario);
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
