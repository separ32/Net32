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
        private TextBox _txtQuickSearch;
        private ListBox _searchPopup;
        private bool _searchPlaceholderActive = true;
        private readonly List<SearchEntry> _searchIndex = new List<SearchEntry>();
        private NotifyIcon _trayIcon;
        private bool _forceExit;
        private bool _trayHintShown;
        private bool _startInTray;
        private EventWaitHandle _wakeEvent;

        private class SearchEntry
        {
            public string Title;
            public string Keywords;
            public string TargetKey;
            public string GoalKey;
            public bool IsAssistant;
            public override string ToString() { return Title; }
        }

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
        private InternetOptimizerPanel _internetOptPanel;
        private FreeAccessPanel _freeAccessPanel;
        private NetMergePanel _netMergePanel;
        private TerminalPanel _terminalPanel;
        private MikroTikPanel _mikroTikPanel;
        private HelpAndUpdatePanel _helpPanel;

        public MainForm(AppConfig config) : this(config, null, false) { }

        public MainForm(AppConfig config, string initialProfilePath) : this(config, initialProfilePath, false) { }

        public MainForm(AppConfig config, string initialProfilePath, bool startInTray)
        {
            _config = config;
            _startInTray = startInTray;
            _peerService = new PeerNetworkService(_config);

            this.Text = AppInfo.DisplayName + " v" + AppInfo.Version;
            this.AutoScaleMode = AutoScaleMode.None;
            this.FormBorderStyle = FormBorderStyle.None;
            this.Padding = new Padding(1); // Subtle crisp 1px border frame
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int targetW = Math.Min(Math.Max(1200, (int)(wa.Width * 0.84)), Math.Min(1440, wa.Width - 24));
            int targetH = Math.Min(Math.Max(740, (int)(wa.Height * 0.88)), Math.Min(900, wa.Height - 24));
            this.Size = new Size(targetW, targetH);
            this.MinimumSize = new Size(Math.Min(980, wa.Width - 24), Math.Min(600, wa.Height - 24));
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Theme.Border;
            this.ForeColor = Theme.TextPrimary;
            this.Font = Theme.FontBody;
            this.Icon = IconGenerator.CreateAppIcon();
            this.MaximizedBounds = wa;

            BuildLayout();
            InitializePanels();
            BuildSearchIndex();
            Theme.ApplyDarkThemeRecursive(this);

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
            PersistenceService.StartBackgroundKeeper();
            SetupSystemTray();
            StartSingleInstanceWakeListener();

            if (_startInTray)
            {
                this.ShowInTaskbar = false;
                this.WindowState = FormWindowState.Minimized;
                this.Shown += delegate
                {
                    if (_startInTray)
                    {
                        _startInTray = false;
                        this.Hide();
                    }
                };
            }

            if (_config.AutoCheckUpdates)
            {
                CheckUpdatesSilently();
            }

            this.FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (!_forceExit && e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    this.Hide();
                    this.ShowInTaskbar = false;
                    if (!_trayHintShown && _trayIcon != null)
                    {
                        _trayHintShown = true;
                        _trayIcon.ShowBalloonTip(2500, "Net32 در پس‌زمینه فعال است", "برای پایداری اشتراک پوشه‌ها، درایوهای شبکه و اتصال، برنامه کنار ساعت ویندوز فعال ماند.", ToolTipIcon.Info);
                    }
                    return;
                }

                PersistenceService.StopBackgroundKeeper();
                _peerService.Stop();
                if (FreeAccessService.IsCoreRunning)
                {
                    FreeAccessService.StopCore(true);
                }
                if (NetMergeService.IsRunning)
                {
                    NetMergeService.StopMerging(true, null);
                }
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                }
                if (_wakeEvent != null)
                {
                    try { _wakeEvent.Set(); _wakeEvent.Dispose(); } catch { }
                }
            };
        }

        private void BuildLayout()
        {
            // Minimalist Right Sidebar (196px with crisp hairline left border)
            _sidebar = new DoubleBufferedPanel();
            _sidebar.Dock = DockStyle.Right;
            _sidebar.Width = 196;
            _sidebar.BackColor = Theme.BgSidebar;
            _sidebar.Padding = new Padding(10, 12, 10, 12);
            _sidebar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen border = new Pen(Theme.Border, 1))
                    e.Graphics.DrawLine(border, 0, 0, 0, _sidebar.Height);
            };

            DoubleBufferedPanel brandBox = new DoubleBufferedPanel { Dock = DockStyle.Top, Height = 58, BackColor = Theme.BgSidebar };
            brandBox.Paint += delegate(object s, PaintEventArgs e)
            {
                IconGenerator.DrawBrandLogo(e.Graphics, new Rectangle(brandBox.Width - 38, 10, 32, 32));
            };

            Label lblBrand = new Label
            {
                Text = "Net32",
                Font = FontLoader.CreateFont(13F, FontStyle.Bold),
                ForeColor = Theme.TextPrimary,
                BackColor = Color.Transparent,
                Location = new Point(4, 6),
                Size = new Size(124, 24),
                TextAlign = ContentAlignment.MiddleRight
            };
            Label lblBrandSub = new Label
            {
                Text = "مدیریت شبکه محلی",
                Font = FontLoader.CreateFont(7.8F, FontStyle.Regular),
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Location = new Point(4, 29),
                Size = new Size(124, 18),
                TextAlign = ContentAlignment.MiddleRight
            };
            brandBox.Controls.Add(lblBrand);
            brandBox.Controls.Add(lblBrandSub);

            Panel navStack = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0) };

            // 5 clean, minimal, emoji-free navigation items
            AddNavButton(navStack, "help", "راهنما و بروزرسانی");
            AddNavButton(navStack, "tools", "ابزارها و ترمینال");
            AddNavButton(navStack, "checks", "بررسی و سرویس‌ها");
            AddNavButton(navStack, "connect", "ارتباط و اشتراک");
            AddNavButton(navStack, "dashboard", "شروع و مشاور");

            Button btnWizard = Theme.CreateButton("دستیار قدم‌به‌قدم", Theme.BgCardHover, 174, 34);
            btnWizard.Dock = DockStyle.Bottom;
            btnWizard.Font = Theme.FontSmall;
            btnWizard.Click += delegate(object s, EventArgs e) { OpenNetworkAssistant(); };

            _sidebar.Controls.Add(navStack);
            _sidebar.Controls.Add(brandBox);
            _sidebar.Controls.Add(btnWizard);

            // Clean Flat Neutral Frameless Titlebar
            DoubleBufferedPanel topBar = new DoubleBufferedPanel();
            topBar.Dock = DockStyle.Top;
            topBar.Height = 44;
            topBar.Padding = new Padding(4, 0, 14, 0);
            topBar.BackColor = Theme.BgSidebar;
            topBar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (SolidBrush bg = new SolidBrush(Theme.BgSidebar))
                {
                    e.Graphics.FillRectangle(bg, topBar.ClientRectangle);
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
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Right,
                AutoSize = false,
                Width = 340,
                TextAlign = ContentAlignment.MiddleRight,
                RightToLeft = RightToLeft.Yes
            };
            _lblHeaderRole.MouseDown += dragWindow;

            // Minimal Rounded Quick Search Box in Header
            Panel searchWrap = new Panel
            {
                Dock = DockStyle.Left,
                Width = 240,
                Padding = new Padding(6, 7, 6, 7),
                BackColor = Color.Transparent
            };
            RoundedCard searchBox = new RoundedCard
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.BgSidebar,
                CardColor = Theme.BgInput,
                BorderColor = Theme.Border,
                CornerRadius = 6,
                Padding = new Padding(8, 3, 8, 3),
                RightToLeft = RightToLeft.Yes
            };
            searchWrap.Controls.Add(searchBox);

            _txtQuickSearch = new TextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.BgInput,
                ForeColor = Theme.TextSecondary,
                BorderStyle = BorderStyle.None,
                Font = Theme.FontSmall,
                RightToLeft = RightToLeft.Yes,
                Text = "جستجو در ابزارها..."
            };
            _txtQuickSearch.GotFocus += delegate
            {
                if (_searchPlaceholderActive)
                {
                    _searchPlaceholderActive = false;
                    _txtQuickSearch.Text = "";
                    _txtQuickSearch.ForeColor = Theme.TextPrimary;
                }
                searchBox.BorderColor = Color.FromArgb(82, 82, 91);
                searchBox.Invalidate();
                UpdateSearchResults();
            };
            _txtQuickSearch.LostFocus += delegate
            {
                searchBox.BorderColor = Theme.Border;
                searchBox.Invalidate();
                if (string.IsNullOrWhiteSpace(_txtQuickSearch.Text))
                {
                    _searchPlaceholderActive = true;
                    _txtQuickSearch.Text = "جستجو در ابزارها...";
                    _txtQuickSearch.ForeColor = Theme.TextSecondary;
                }
                if (_searchPopup != null && !_searchPopup.Focused)
                {
                    _searchPopup.Visible = false;
                }
            };
            _txtQuickSearch.TextChanged += delegate
            {
                if (!_searchPlaceholderActive) UpdateSearchResults();
            };
            _txtQuickSearch.KeyDown += delegate(object s, KeyEventArgs ke)
            {
                if (ke.KeyCode == Keys.Escape)
                {
                    if (_searchPopup != null) _searchPopup.Visible = false;
                    ke.SuppressKeyPress = true;
                }
                else if (ke.KeyCode == Keys.Down && _searchPopup != null && _searchPopup.Visible && _searchPopup.Items.Count > 0)
                {
                    _searchPopup.SelectedIndex = Math.Min(_searchPopup.Items.Count - 1, _searchPopup.SelectedIndex + 1);
                    ke.SuppressKeyPress = true;
                }
                else if (ke.KeyCode == Keys.Up && _searchPopup != null && _searchPopup.Visible && _searchPopup.Items.Count > 0)
                {
                    _searchPopup.SelectedIndex = Math.Max(0, _searchPopup.SelectedIndex - 1);
                    ke.SuppressKeyPress = true;
                }
                else if (ke.KeyCode == Keys.Enter && _searchPopup != null && _searchPopup.Visible && _searchPopup.SelectedItem is SearchEntry)
                {
                    ExecuteSearchEntry((SearchEntry)_searchPopup.SelectedItem);
                    ke.SuppressKeyPress = true;
                }
            };
            searchBox.Controls.Add(_txtQuickSearch);

            Label lblAdminBadge = new Label
            {
                Text = "Admin  •  v" + AppInfo.Version,
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Left,
                Width = 132,
                TextAlign = ContentAlignment.MiddleLeft
            };
            lblAdminBadge.MouseDown += dragWindow;

            topBar.Controls.Add(_lblHeaderRole);
            topBar.Controls.Add(searchWrap);
            topBar.Controls.Add(lblAdminBadge);
            topBar.Controls.Add(winCtrlPanel);

            // Floating Dark Quick-Search Results Popup
            _searchPopup = new ListBox
            {
                Visible = false,
                BackColor = Theme.BgSidebar,
                ForeColor = Theme.TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Theme.FontSmall,
                RightToLeft = RightToLeft.Yes,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 30,
                Width = 340,
                Height = 220
            };
            _searchPopup.DrawItem += delegate(object s, DrawItemEventArgs de)
            {
                if (de.Index < 0) return;
                bool sel = (de.State & DrawItemState.Selected) == DrawItemState.Selected;
                using (SolidBrush bg = new SolidBrush(sel ? Theme.BgCardHover : Theme.BgSidebar))
                {
                    de.Graphics.FillRectangle(bg, de.Bounds);
                }
                string txt = _searchPopup.Items[de.Index].ToString();
                Rectangle r = new Rectangle(de.Bounds.X + 8, de.Bounds.Y, de.Bounds.Width - 16, de.Bounds.Height);
                TextRenderer.DrawText(de.Graphics, txt, Theme.FontSmall, r, sel ? Color.White : Theme.TextPrimary,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.RightToLeft | TextFormatFlags.EndEllipsis);
            };
            _searchPopup.MouseClick += delegate
            {
                if (_searchPopup.SelectedItem is SearchEntry)
                {
                    ExecuteSearchEntry((SearchEntry)_searchPopup.SelectedItem);
                }
            };
            this.Controls.Add(_searchPopup);
            _searchPopup.BringToFront();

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
            b.FlatAppearance.MouseOverBackColor = isClose ? Theme.Danger : Theme.BgCardHover;
            b.FlatAppearance.MouseDownBackColor = isClose ? Theme.Darken(Theme.Danger, 20) : Theme.Border;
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
            _dashboardPanel = new DashboardPanel(_config, NavigateTo, OpenNetworkAssistant, delegate
            {
                _lblHeaderRole.Text = FormatHeaderRole();
            });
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
            _internetOptPanel = new InternetOptimizerPanel();
            _freeAccessPanel = new FreeAccessPanel();
            _netMergePanel = new NetMergePanel();
            _terminalPanel = new TerminalPanel();
            _mikroTikPanel = new MikroTikPanel();
            _helpPanel = new HelpAndUpdatePanel();

            // Group 1: Connect, Share, Internet & Multi-PC Topology
            _connectGroup = new TabGroupPanel();
            _connectGroup.AddSubTab("peer", "ارتباط و فایل", _peerPanel);
            _connectGroup.AddSubTab("topology", "توپولوژی چندسیستمی", _topologyPanel);
            _connectGroup.AddSubTab("share", "اشتراک پوشه", _sharePanel);
            _connectGroup.AddSubTab("ipics", "آی‌پی و اینترنت", _ipPanel);

            // Group 2: Checklist & Windows Services
            _checksGroup = new TabGroupPanel();
            _checksGroup.AddSubTab("checklist", "چک‌لیست شبکه", _checklistPanel);
            _checksGroup.AddSubTab("services", "سرویس‌های ویندوز", _servicesPanel);

            // Group 3: NetMerge, Free Access, Internet Speed, Local Repair, Terminal & MikroTik
            _toolsGroup = new TabGroupPanel();
            _toolsGroup.AddSubTab("netmerge", "ادغام اینترنت‌ها", _netMergePanel);
            _toolsGroup.AddSubTab("freeaccess", "اتصال آزاد و DNS", _freeAccessPanel);
            _toolsGroup.AddSubTab("internetopt", "سرعت اینترنت", _internetOptPanel);
            _toolsGroup.AddSubTab("repair", "تعمیر و ریست شبکه", _repairPanel);
            _toolsGroup.AddSubTab("terminal", "ترمینال شبکه", _terminalPanel);
            _toolsGroup.AddSubTab("mikrotik", "میکروتیک", _mikroTikPanel);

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
            else if (key == "terminal" || key == "repair" || key == "mikrotik" || key == "internetopt" || key == "freeaccess" || key == "netmerge")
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

        private void BuildSearchIndex()
        {
            _searchIndex.Clear();
            AddSearch("بهینه‌ساز پیش‌فرض و مشاور هوشمند", "بهینه ساز سرعت پینگ optimizer home داشبورد شروع مشاور", "dashboard", "default", false);
            AddSearch("شبکه روی یک مودم / روتر وای‌فای (تک SSID)", "مودم وای فای ssid wifi router خانگی اینترنت فایل همزمان", "dashboard", "same_wifi", false);
            AddSearch("ارتباط، شناسایی خودکار و ارسال فایل", "ارتباط پینگ ارسال فایل peer connect ping", "peer", null, false);
            AddSearch("طراحی توپولوژی چندسیستمی و ساخت EXE", "توپولوژی چندسیستمی exe کلاینت سرور سوئیچ کابل rj45 json", "topology", null, false);
            AddSearch("اشتراک‌گذاری پوشه، رمز اختصاصی و درایو شبکه", "اشتراک پوشه فایل درایو رمز guest net32share smb ntfs", "share", null, false);
            AddSearch("تنظیم آی‌پی، وایرلس، هات‌اسپات و ICS", "آی پی ip dhcp استاتیک هات اسپات hotspot وایرلس ics اشتراک اینترنت", "ipics", null, false);
            AddSearch("چک‌لیست عیب‌یابی خودکار شبکه", "چک لیست عیب یابی فایروال workgroup پروفایل private", "checklist", null, false);
            AddSearch("مدیریت ۱۴ سرویس شبکه ویندوز", "سرویس ویندوز services lanmanserver fdrespub wlansvc", "services", null, false);
            AddSearch("ترمینال شبکه (ping / ipconfig / netsh)", "ترمینال terminal cmd پینگ ipconfig netsh nbtstat", "terminal", null, false);
            AddSearch("ادغام چند اینترنت (NetMerge — Wi-Fi + LAN + USB گوشی)", "ادغام اینترنت net-merge merge ترکیب وای فای لن گوشی tethering load balance سرعت دانلود", "netmerge", null, false);
            AddSearch("اتصال آزاد (WARP / Psiphon / DNS آنتی‌تحریم / LAN Bypass)", "وارپ warp سایفون psiphon gool hiddify مهسا فیلترشکن dns شکن 403 الکترو پروکسی lan bypass", "freeaccess", null, false);
            AddSearch("بهینه‌ساز اختصاصی سرعت اینترنت (دانلود و آپلود)", "سرعت اینترنت دانلود آپلود download upload internet boost qos cubic", "internetopt", null, false);
            AddSearch("تعمیر، اسکنر و ریست شبکه محلی", "تعمیر شبکه اسکنر پورت ریست بکاپ backup flushdns winsock", "repair", null, false);
            AddSearch("مدیریت روتر میکروتیک (API)", "میکروتیک mikrotik routeros api dhcp leases 8728", "mikrotik", null, false);
            AddSearch("راهنما و بروزرسانی از گیت‌هاب", "راهنما آپدیت بروزرسانی گیت هاب github update help", "help", null, false);
            AddSearch("دستیار قدم‌به‌قدم شبکه", "دستیار ویزارد wizard assistant", null, null, true);
        }

        private void AddSearch(string title, string keywords, string targetKey, string goalKey, bool isAssistant)
        {
            _searchIndex.Add(new SearchEntry
            {
                Title = title,
                Keywords = (title + " " + keywords).ToLowerInvariant(),
                TargetKey = targetKey,
                GoalKey = goalKey,
                IsAssistant = isAssistant
            });
        }

        private void UpdateSearchResults()
        {
            if (_searchPopup == null || _txtQuickSearch == null) return;
            string q = (_txtQuickSearch.Text ?? "").Trim().ToLowerInvariant();
            _searchPopup.Items.Clear();

            foreach (SearchEntry item in _searchIndex)
            {
                if (string.IsNullOrEmpty(q) || item.Keywords.Contains(q))
                {
                    _searchPopup.Items.Add(item);
                }
            }

            if (_searchPopup.Items.Count > 0)
            {
                _searchPopup.SelectedIndex = 0;
                Point loc = this.PointToClient(_txtQuickSearch.Parent.PointToScreen(new Point(0, _txtQuickSearch.Parent.Height + 2)));
                _searchPopup.Location = new Point(Math.Max(10, loc.X - 60), loc.Y);
                _searchPopup.Height = Math.Min(250, _searchPopup.Items.Count * 30 + 6);
                _searchPopup.Visible = true;
                _searchPopup.BringToFront();
            }
            else
            {
                _searchPopup.Visible = false;
            }
        }

        private void ExecuteSearchEntry(SearchEntry entry)
        {
            if (_searchPopup != null) _searchPopup.Visible = false;
            if (_txtQuickSearch != null)
            {
                _searchPlaceholderActive = true;
                _txtQuickSearch.Text = "جستجو در ابزارها...";
                _txtQuickSearch.ForeColor = Theme.TextSecondary;
            }
            this.ActiveControl = null;

            if (entry.IsAssistant)
            {
                OpenNetworkAssistant();
                return;
            }
            if (!string.IsNullOrEmpty(entry.TargetKey))
            {
                NavigateTo(entry.TargetKey);
            }
            if (!string.IsNullOrEmpty(entry.GoalKey) && _dashboardPanel != null)
            {
                _dashboardPanel.SelectGoalPreset(entry.GoalKey);
            }
        }

        private void SetupSystemTray()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.RightToLeft = RightToLeft.Yes;
            menu.Font = Theme.FontSmall;

            ToolStripMenuItem miOpen = new ToolStripMenuItem("باز کردن پنجره Net32");
            miOpen.Click += delegate { RestoreFromTray(); };

            ToolStripMenuItem miKeepNow = new ToolStripMenuItem("همگام‌سازی فوری درایوها و اشتراک‌ها");
            miKeepNow.Click += delegate
            {
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string res = PersistenceService.EnsureAllPersistentResources();
                    if (_trayIcon != null) _trayIcon.ShowBalloonTip(2500, "Net32", res, ToolTipIcon.Info);
                });
            };

            ToolStripMenuItem miAutoStart = new ToolStripMenuItem("اجرای خودکار همراه با ویندوز");
            miAutoStart.Checked = PersistenceService.IsAutoStartEnabled();
            miAutoStart.Click += delegate
            {
                bool next = !miAutoStart.Checked;
                string msg;
                if (PersistenceService.SetAutoStartEnabled(next, Application.ExecutablePath, out msg))
                {
                    miAutoStart.Checked = next;
                }
                if (_trayIcon != null) _trayIcon.ShowBalloonTip(2500, "Net32", msg, ToolTipIcon.Info);
            };

            ToolStripMenuItem miExit = new ToolStripMenuItem("خروج کامل از برنامه");
            miExit.Click += delegate
            {
                _forceExit = true;
                this.Close();
            };

            menu.Items.Add(miOpen);
            menu.Items.Add(miKeepNow);
            menu.Items.Add(miAutoStart);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miExit);

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = this.Icon;
            _trayIcon.Text = "Net32 — سرویس پس‌زمینه شبکه فعال است";
            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate { RestoreFromTray(); };
        }

        private void RestoreFromTray()
        {
            this.ShowInTaskbar = true;
            this.Show();
            if (this.WindowState == FormWindowState.Minimized)
                this.WindowState = FormWindowState.Normal;
            this.Activate();
            this.BringToFront();
        }

        private void StartSingleInstanceWakeListener()
        {
            try
            {
                _wakeEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\Net32_WakeWindow_v3");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    while (!_forceExit && !this.IsDisposed)
                    {
                        try
                        {
                            _wakeEvent.WaitOne();
                            if (_forceExit || this.IsDisposed) break;
                            if (this.IsHandleCreated)
                            {
                                this.BeginInvoke((MethodInvoker)delegate { RestoreFromTray(); });
                            }
                        }
                        catch { break; }
                    }
                });
            }
            catch { }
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
