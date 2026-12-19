using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Net32.Models;
using Net32.Services;
using Net32.UI.Panels;

namespace Net32.UI
{
    public class MainForm : Form
    {
        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HT_CAPTION = 0x2;
        private const int WM_NCHITTEST = 0x84;

        private readonly AppConfig _config;
        private readonly PeerNetworkService _peerService;

        private Panel _contentHost;
        private Panel _sidebar;
        private Label _lblStatusBar;
        private Label _lblHeaderRole;
        private Button _btnWinMax;

        private readonly Dictionary<string, Control> _panels = new Dictionary<string, Control>();
        private readonly Dictionary<string, NavPillButton> _navButtons = new Dictionary<string, NavPillButton>();

        private DashboardPanel _dashboardPanel;
        private TabGroupPanel _connectGroup;
        private TabGroupPanel _checksGroup;
        private TabGroupPanel _toolsGroup;

        private ChecklistPanel _checklistPanel;
        private PeerConnectPanel _peerPanel;
        private IpAndIcsPanel _ipPanel;
        private FileSharePanel _sharePanel;
        private TopologyPlannerPanel _topologyPanel;
        private ServicesManagerPanel _servicesPanel;
        private RepairToolsPanel _repairPanel;
        private TerminalPanel _terminalPanel;
        private MikroTikPanel _mikroTikPanel;
        private HelpAndUpdatePanel _helpPanel;

        public MainForm(AppConfig config) : this(config, null) { }

        public MainForm(AppConfig config, string initialProfilePath)
        {
            _config = config;
            _peerService = new PeerNetworkService(_config);

            this.Text = AppInfo.DisplayName + " v" + AppInfo.Version;
            this.FormBorderStyle = FormBorderStyle.None;
            this.Padding = new Padding(1); // Subtle crisp 1px border frame
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int targetW = Math.Min(Math.Max(1280, (int)(wa.Width * 0.80)), Math.Min(1440, wa.Width - 40));
            int targetH = Math.Min(Math.Max(800, (int)(wa.Height * 0.84)), Math.Min(900, wa.Height - 40));
            this.Size = new Size(targetW, targetH);
            this.MinimumSize = new Size(Math.Min(1100, wa.Width - 40), Math.Min(680, wa.Height - 40));
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Theme.Border;
            this.ForeColor = Theme.TextPrimary;
            this.Font = Theme.FontBody;
            this.Icon = IconGenerator.CreateAppIcon();
            this.MaximizedBounds = wa;

            BuildLayout();
            InitializePanels();

            if (!string.IsNullOrEmpty(initialProfilePath) && File.Exists(initialProfilePath))
            {
                NavigateTo("topology");
                _topologyPanel.LoadProfileFromFile(initialProfilePath);
            }
            else
            {
                NavigateTo("dashboard");
            }

            _peerService.FileReceived += OnPeerFileReceived;
            _peerService.PeerAutoHealed += OnPeerAutoHealed;
            _peerService.Start();

            if (_config.AutoCheckUpdates)
            {
                CheckUpdatesSilently();
            }

            this.FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                _peerService.Stop();
            };
        }

        private void BuildLayout()
        {
            // Sleek Right Sidebar (216px for crisp Vazirmatn readability)
            _sidebar = new DoubleBufferedPanel();
            _sidebar.Dock = DockStyle.Right;
            _sidebar.Width = 216;
            _sidebar.BackColor = Theme.BgSidebar;
            _sidebar.Padding = new Padding(10, 14, 10, 12);

            DoubleBufferedPanel brandBox = new DoubleBufferedPanel { Dock = DockStyle.Top, Height = 72, BackColor = Theme.BgSidebar };
            brandBox.Paint += delegate(object s, PaintEventArgs e)
            {
                IconGenerator.DrawBrandLogo(e.Graphics, new Rectangle(brandBox.Width - 46, 12, 40, 40));
            };

            Label lblBrand = new Label
            {
                Text = "Net32",
                Font = FontLoader.CreateFont(14.5F, FontStyle.Bold),
                ForeColor = Theme.AccentHover,
                BackColor = Color.Transparent,
                Location = new Point(6, 10),
                Size = new Size(122, 28),
                TextAlign = ContentAlignment.MiddleRight
            };
            Label lblBrandSub = new Label
            {
                Text = "دستیار هوشمند شبکه",
                Font = FontLoader.CreateFont(7.8F, FontStyle.Regular),
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Location = new Point(6, 37),
                Size = new Size(122, 20),
                TextAlign = ContentAlignment.MiddleRight
            };
            brandBox.Controls.Add(lblBrand);
            brandBox.Controls.Add(lblBrandSub);

            Panel navStack = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 8, 0, 0) };

            // Only 5 clean, compact tabs!
            AddNavButton(navStack, "help", "📘  راهنما و آپدیت");
            AddNavButton(navStack, "tools", "🛠  ابزارها و ترمینال");
            AddNavButton(navStack, "checks", "✔  چک‌لیست و سرویس‌ها");
            AddNavButton(navStack, "connect", "🔗  ارتباط، فایل و نت");
            AddNavButton(navStack, "dashboard", "🏠  شروع و رفع خودکار");

            Button btnWizard = Theme.CreateButton("🧠 دستیار هوشمند شبکه", Theme.Purple, 178, 36);
            btnWizard.Dock = DockStyle.Bottom;
            btnWizard.Font = Theme.FontBodyBold;
            btnWizard.Click += delegate(object s, EventArgs e) { OpenNetworkAssistant(); };

            _sidebar.Controls.Add(navStack);
            _sidebar.Controls.Add(brandBox);
            _sidebar.Controls.Add(btnWizard);

            // Integrated Frameless Modern Titlebar (Draggable + Min / Max / Close!)
            DoubleBufferedPanel topBar = new DoubleBufferedPanel();
            topBar.Dock = DockStyle.Top;
            topBar.Height = 46;
            topBar.Padding = new Padding(4, 0, 14, 0);
            topBar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (LinearGradientBrush grad = new LinearGradientBrush(
                    topBar.ClientRectangle,
                    Color.FromArgb(14, 21, 38),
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

            MouseEventHandler dragWindow = delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    if (e.Clicks == 2)
                    {
                        ToggleMaximize();
                    }
                    else
                    {
                        ReleaseCapture();
                        SendMessage(this.Handle, WM_NCLBUTTONDOWN, HT_CAPTION, 0);
                    }
                }
            };
            topBar.MouseDown += dragWindow;

            // Window control buttons (Close, Maximize/Restore, Minimize) integrated cleanly on the left!
            Panel winCtrlPanel = new Panel
            {
                Dock = DockStyle.Left,
                Width = 132,
                BackColor = Color.Transparent
            };

            Button btnWinClose = CreateTitlebarButton("✕", true);
            btnWinClose.Dock = DockStyle.Left;
            btnWinClose.Click += delegate { this.Close(); };

            _btnWinMax = CreateTitlebarButton("□", false);
            _btnWinMax.Dock = DockStyle.Left;
            _btnWinMax.Click += delegate { ToggleMaximize(); };

            Button btnWinMin = CreateTitlebarButton("─", false);
            btnWinMin.Dock = DockStyle.Left;
            btnWinMin.Click += delegate { this.WindowState = FormWindowState.Minimized; };

            winCtrlPanel.Controls.Add(btnWinMin);
            winCtrlPanel.Controls.Add(_btnWinMax);
            winCtrlPanel.Controls.Add(btnWinClose);

            _lblHeaderRole = new Label
            {
                Text = FormatHeaderRole(),
                Font = Theme.FontBodyBold,
                ForeColor = Theme.AccentHover,
                BackColor = Color.Transparent,
                Dock = DockStyle.Right,
                AutoSize = false,
                Width = 560,
                TextAlign = ContentAlignment.MiddleRight,
                RightToLeft = RightToLeft.Yes
            };
            _lblHeaderRole.MouseDown += dragWindow;

            Label lblAdminBadge = new Label
            {
                Text = "🛡 Admin  |  v" + AppInfo.Version,
                Font = Theme.FontSmall,
                ForeColor = Theme.Success,
                BackColor = Color.Transparent,
                Dock = DockStyle.Left,
                Width = 160,
                TextAlign = ContentAlignment.MiddleLeft
            };
            lblAdminBadge.MouseDown += dragWindow;

            topBar.Controls.Add(_lblHeaderRole);
            topBar.Controls.Add(lblAdminBadge);
            topBar.Controls.Add(winCtrlPanel);

            // Bottom Status Bar
            Panel statusBar = new Panel();
            statusBar.Dock = DockStyle.Bottom;
            statusBar.Height = 26;
            statusBar.BackColor = Theme.BgSidebar;
            statusBar.Padding = new Padding(12, 0, 12, 0);

            _lblStatusBar = new Label
            {
                Text = "آماده به کار | سرویس شناسایی خودکار Net32 روی شبکه فعال است.",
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

        private Button CreateTitlebarButton(string symbol, bool isClose)
        {
            Button b = new Button
            {
                Text = symbol,
                Width = 44,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.Transparent,
                ForeColor = Theme.TextSecondary,
                Font = new Font("Segoe UI", 10F, FontStyle.Regular),
                Cursor = Cursors.Hand,
                TabStop = false
            };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = isClose ? Theme.Danger : Color.FromArgb(35, 52, 86);
            b.FlatAppearance.MouseDownBackColor = isClose ? Theme.Darken(Theme.Danger, 20) : Color.FromArgb(48, 68, 110);
            b.MouseEnter += delegate { b.ForeColor = Color.White; };
            b.MouseLeave += delegate { b.ForeColor = Theme.TextSecondary; };
            return b;
        }

        private void ToggleMaximize()
        {
            if (this.WindowState == FormWindowState.Maximized)
            {
                this.WindowState = FormWindowState.Normal;
                if (_btnWinMax != null) _btnWinMax.Text = "□";
            }
            else
            {
                this.MaximizedBounds = Screen.FromHandle(this.Handle).WorkingArea;
                this.WindowState = FormWindowState.Maximized;
                if (_btnWinMax != null) _btnWinMax.Text = "❐";
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCHITTEST && this.WindowState == FormWindowState.Normal)
            {
                base.WndProc(ref m);
                Point pt = this.PointToClient(new Point(m.LParam.ToInt32()));
                const int grip = 6;
                if (pt.X <= grip && pt.Y <= grip) { m.Result = (IntPtr)13; return; } // HTTOPLEFT
                if (pt.X >= this.ClientSize.Width - grip && pt.Y <= grip) { m.Result = (IntPtr)14; return; } // HTTOPRIGHT
                if (pt.X <= grip && pt.Y >= this.ClientSize.Height - grip) { m.Result = (IntPtr)16; return; } // HTBOTTOMLEFT
                if (pt.X >= this.ClientSize.Width - grip && pt.Y >= this.ClientSize.Height - grip) { m.Result = (IntPtr)17; return; } // HTBOTTOMRIGHT
                if (pt.X <= grip) { m.Result = (IntPtr)10; return; } // HTLEFT
                if (pt.X >= this.ClientSize.Width - grip) { m.Result = (IntPtr)11; return; } // HTRIGHT
                if (pt.Y <= grip) { m.Result = (IntPtr)12; return; } // HTTOP
                if (pt.Y >= this.ClientSize.Height - grip) { m.Result = (IntPtr)15; return; } // HTBOTTOM
                return;
            }
            base.WndProc(ref m);
        }

        private string FormatHeaderRole()
        {
            return string.Format("{0}  •  {1}",
                AppConfig.GetScenarioTitle(_config.Scenario),
                AppConfig.GetTopologyTitle(_config.Topology));
        }

        private void AddNavButton(Panel parent, string key, string text)
        {
            NavPillButton btn = new NavPillButton();
            btn.Text = text;
            btn.Dock = DockStyle.Top;
            btn.Height = 42;
            btn.Click += delegate(object s, EventArgs e) { NavigateTo(key); };

            _navButtons[key] = btn;
            parent.Controls.Add(btn);
        }

        private void InitializePanels()
        {
            _dashboardPanel = new DashboardPanel(_config, NavigateTo, OpenNetworkAssistant);
            _checklistPanel = new ChecklistPanel(_config);
            _peerPanel = new PeerConnectPanel(_config, _peerService);
            _ipPanel = new IpAndIcsPanel();
            _sharePanel = new FileSharePanel(_peerService);
            _topologyPanel = new TopologyPlannerPanel(_config, _peerService, delegate
            {
                _lblHeaderRole.Text = FormatHeaderRole();
                _dashboardPanel.RefreshSystemSummary();
                _ipPanel.RefreshAdapters();
                _checklistPanel.RunChecksAsync();
            });
            _servicesPanel = new ServicesManagerPanel();
            _repairPanel = new RepairToolsPanel();
            _terminalPanel = new TerminalPanel();
            _mikroTikPanel = new MikroTikPanel();
            _helpPanel = new HelpAndUpdatePanel();

            // Group 1: Connect, Share, Internet & Multi-PC Topology
            _connectGroup = new TabGroupPanel();
            _connectGroup.AddSubTab("peer", "🔗 ارتباط و فایل", _peerPanel);
            _connectGroup.AddSubTab("topology", "🗺 توپولوژی چندسیستمی", _topologyPanel);
            _connectGroup.AddSubTab("share", "📁 اشتراک پوشه", _sharePanel);
            _connectGroup.AddSubTab("ipics", "🌐 آی‌پی، وایرلس و ICS", _ipPanel);

            // Group 2: Checklist & Windows Services
            _checksGroup = new TabGroupPanel();
            _checksGroup.AddSubTab("checklist", "✔ چک‌لیست عیب‌یابی", _checklistPanel);
            _checksGroup.AddSubTab("services", "⚙ 14 سرویس شبکه ویندوز", _servicesPanel);

            // Group 3: Live Terminal, Network Optimizer/Reset & MikroTik
            _toolsGroup = new TabGroupPanel();
            _toolsGroup.AddSubTab("terminal", "⌨ ترمینال زنده شبکه", _terminalPanel);
            _toolsGroup.AddSubTab("repair", "🚀 بهینه‌ساز و ریست", _repairPanel);
            _toolsGroup.AddSubTab("mikrotik", "📡 میکروتیک (پیشرفته)", _mikroTikPanel);

            _panels["dashboard"] = _dashboardPanel;
            _panels["connect"] = _connectGroup;
            _panels["checks"] = _checksGroup;
            _panels["tools"] = _toolsGroup;
            _panels["help"] = _helpPanel;

            foreach (Control c in _panels.Values)
            {
                c.Visible = false;
                _contentHost.Controls.Add(c);
            }
        }

        public void NavigateTo(string key)
        {
            // Support direct deep-links from Dashboard quick buttons
            string mainKey = key;
            if (key == "peer" || key == "topology" || key == "share" || key == "ipics")
            {
                mainKey = "connect";
                _connectGroup.SelectSubTab(key);
            }
            else if (key == "checklist" || key == "services")
            {
                mainKey = "checks";
                _checksGroup.SelectSubTab(key);
            }
            else if (key == "terminal" || key == "repair" || key == "mikrotik")
            {
                mainKey = "tools";
                _toolsGroup.SelectSubTab(key);
            }

            foreach (KeyValuePair<string, Control> kv in _panels)
            {
                kv.Value.Visible = (kv.Key == mainKey);
            }

            foreach (KeyValuePair<string, NavPillButton> kv in _navButtons)
            {
                kv.Value.IsActive = (kv.Key == mainKey);
                kv.Value.Invalidate();
            }

            if (mainKey == "dashboard") _dashboardPanel.RefreshSystemSummary();
            else if (mainKey == "connect")
            {
                _peerPanel.ScanPeers();
                _ipPanel.RefreshAdapters();
                _sharePanel.RefreshShares();
                _topologyPanel.RefreshImportAdapters();
            }
            else if (mainKey == "checks")
            {
                _checklistPanel.EnsureLoaded();
                _servicesPanel.RefreshServicesAsync();
            }
        }

        private void CheckUpdatesSilently()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateInfo info = UpdateService.CheckForUpdates();
                if (info != null && info.UpdateAvailable && !this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        _lblStatusBar.Text = string.Format("🎉 نسخه جدید Net32 v{0} در گیت‌هاب موجود است! از بخش «راهنما و آپدیت» بروزرسانی کنید.", info.LatestVersion);
                        _lblStatusBar.ForeColor = Theme.Success;
                    });
                }
            });
        }

        private void OpenNetworkAssistant()
        {
            using (NetworkAssistantForm assistant = new NetworkAssistantForm(_config))
            {
                if (assistant.ShowDialog(this) == DialogResult.OK)
                {
                    if (assistant.WantsTopologyPlanner)
                    {
                        NavigateTo("topology");
                        return;
                    }
                    _lblHeaderRole.Text = FormatHeaderRole();
                    _dashboardPanel.RefreshSystemSummary();
                    _checklistPanel.RunChecksAsync();
                    _ipPanel.RefreshAdapters();
                }
            }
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

        private void OnPeerAutoHealed(PeerInfo peer, PeerDiagnosticResult diag, int fixedCount)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            this.BeginInvoke((MethodInvoker)delegate
            {
                if (fixedCount > 0)
                {
                    _lblStatusBar.Text = string.Format("🔧 سیستم «{0}» ({1}) خودکار پیدا شد و {2} مشکل شبکه به صورت خودکار فیکس شد!", peer.MachineName, peer.IpAddress, fixedCount);
                    _lblStatusBar.ForeColor = Theme.Success;
                }
                else if (diag != null && diag.PingSuccess && diag.SmbPort445Open)
                {
                    _lblStatusBar.Text = string.Format("🟢 متصل و هماهنگ با «{0}» ({1}) — پینگ {2}ms | اشتراک فایل آماده ✔", peer.MachineName, peer.IpAddress, diag.PingMs);
                    _lblStatusBar.ForeColor = Theme.Success;
                }
                else
                {
                    _lblStatusBar.Text = string.Format("🔗 سیستم «{0}» ({1}) به صورت خودکار شناسایی شد.", peer.MachineName, peer.IpAddress);
                    _lblStatusBar.ForeColor = Theme.AccentHover;
                }
            });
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
