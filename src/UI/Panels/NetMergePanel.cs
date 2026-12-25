using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Net32.Services;

namespace Net32.UI.Panels
{
    public class NetMergePanel : DoubleBufferedPanel
    {
        private Label _lblTotalDown;
        private Label _lblTotalUp;
        private Label _lblTotalConns;
        private Label _lblState;

        private DataGridView _gridAdapters;
        private Button _btnToggleMerge;
        private CheckBox _chkAutoProxy;
        private RichTextBox _txtLog;
        private System.Windows.Forms.Timer _liveTimer;
        private List<MergeAdapterInfo> _currentList = new List<MergeAdapterInfo>();

        public NetMergePanel()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Theme.BgMain;
            this.Padding = new Padding(14);
            this.RightToLeft = RightToLeft.Yes;

            BuildUI();

            _liveTimer = new System.Windows.Forms.Timer();
            _liveTimer.Interval = 1200;
            _liveTimer.Tick += delegate
            {
                if (this.Visible) RefreshGridAndStats();
            };

            this.VisibleChanged += delegate
            {
                if (this.Visible)
                {
                    RefreshGridAndStats();
                    _liveTimer.Start();
                }
                else
                {
                    _liveTimer.Stop();
                }
            };
        }

        private void BuildUI()
        {
            Panel helpBanner = Theme.CreateHelpBanner(
                "ادغام چند اتصال اینترنت (NetMerge — Wi-Fi + LAN + USB گوشی)",
                "تمام اینترنت‌های متصل به سیستم را همزمان با توزیع بار (Load Balancing) ترکیب می‌کند تا سرعت دانلودهای چندرشته‌ای و مرورگر جمع شود؛ همراه با حفظ شبکه محلی.");

            // 1. Live Combined Speed KPI Row
            TableLayoutPanel kpiRow = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 76,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = Theme.BgMain,
                RightToLeft = RightToLeft.Yes
            };
            for (int i = 0; i < 4; i++) kpiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));

            kpiRow.Controls.Add(BuildStatCard("مجموع سرعت دانلود", "0.0 Mbps", out _lblTotalDown), 0, 0);
            kpiRow.Controls.Add(BuildStatCard("مجموع سرعت آپلود", "0.0 Mbps", out _lblTotalUp), 1, 0);
            kpiRow.Controls.Add(BuildStatCard("تعداد اتصال‌های توزیع‌شده", "0", out _lblTotalConns), 2, 0);
            kpiRow.Controls.Add(BuildStatCard("وضعیت ادغام", "متوقف", out _lblState), 3, 0);

            // 2. Controls Bar Card
            Panel ctrlCard = Theme.CreateCard(12);
            ctrlCard.Dock = DockStyle.Top;
            ctrlCard.Height = 96;

            FlowLayoutPanel btnRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 44,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                WrapContents = true
            };

            _btnToggleMerge = Theme.CreateButton("شروع ادغام اینترنت‌ها", Theme.Accent, 185, 36);
            _btnToggleMerge.Margin = new Padding(4, 2, 0, 2);
            _btnToggleMerge.Click += OnToggleMergeClicked;

            Button btnRefresh = Theme.CreateButton("بروزرسانی کارت‌ها", Theme.BgCardHover, 135, 36);
            btnRefresh.Margin = new Padding(4, 2, 4, 2);
            btnRefresh.Click += delegate { RefreshGridAndStats(); };

            Button btnEqualize = Theme.CreateButton("تراز متریک ویندوز", Theme.BgCardHover, 140, 36);
            btnEqualize.Margin = new Padding(4, 2, 4, 2);
            btnEqualize.Click += delegate
            {
                AppendLog(NetMergeService.EqualizeAdapterMetrics(true));
            };

            Button btnResetMetric = Theme.CreateButton("بازگردانی متریک", Theme.BgCardHover, 125, 36);
            btnResetMetric.Margin = new Padding(4, 2, 4, 2);
            btnResetMetric.Click += delegate
            {
                AppendLog(NetMergeService.EqualizeAdapterMetrics(false));
            };

            Button btnOfficial = Theme.CreateButton("موتور TUN سیستمی (net-merge رسمی)", Theme.BgCardHover, 235, 36);
            btnOfficial.Margin = new Padding(4, 2, 4, 2);
            btnOfficial.Click += delegate
            {
                btnOfficial.Enabled = false;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string err;
                    bool ok = NetMergeService.DownloadAndLaunchOfficialNetMerge(delegate(string s) { SafeLog(s); }, out err);
                    if (!ok) SafeLog("✖ " + err);
                    if (!this.IsDisposed && this.IsHandleCreated)
                    {
                        this.BeginInvoke((MethodInvoker)delegate { btnOfficial.Enabled = true; });
                    }
                });
            };

            btnRow.Controls.Add(_btnToggleMerge);
            btnRow.Controls.Add(btnRefresh);
            btnRow.Controls.Add(btnEqualize);
            btnRow.Controls.Add(btnResetMetric);
            btnRow.Controls.Add(btnOfficial);

            _chkAutoProxy = new CheckBox
            {
                Text = "تنظیم خودکار پروکسی سیستم (127.0.0.1:1089 — HTTP/SOCKS5) با حفظ کامل شبکه محلی (LAN Bypass)",
                Checked = true,
                Dock = DockStyle.Bottom,
                Height = 26,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Font = Theme.FontSmall
            };

            ctrlCard.Controls.Add(_chkAutoProxy);
            ctrlCard.Controls.Add(btnRow);

            // 3. Active Adapters Table Card
            Panel gridCard = Theme.CreateCard(10);
            gridCard.Dock = DockStyle.Top;
            gridCard.Height = 195;

            _gridAdapters = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleDataGrid(_gridAdapters);
            _gridAdapters.ReadOnly = false;

            DataGridViewCheckBoxColumn colUse = new DataGridViewCheckBoxColumn { HeaderText = "ادغام", Width = 54, ReadOnly = false };
            _gridAdapters.Columns.Add(colUse);
            _gridAdapters.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "کارت شبکه", FillWeight = 110, ReadOnly = true });
            _gridAdapters.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "نوع اتصال", FillWeight = 90, ReadOnly = true });
            _gridAdapters.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "IP / Gateway", FillWeight = 125, ReadOnly = true });
            _gridAdapters.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "دانلود (Mbps)", FillWeight = 75, ReadOnly = true });
            _gridAdapters.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "آپلود (Mbps)", FillWeight = 75, ReadOnly = true });
            _gridAdapters.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "اتصال‌ها", FillWeight = 60, ReadOnly = true });

            _gridAdapters.CurrentCellDirtyStateChanged += delegate
            {
                if (_gridAdapters.IsCurrentCellDirty)
                    _gridAdapters.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            _gridAdapters.CellValueChanged += delegate(object s, DataGridViewCellEventArgs ce)
            {
                if (ce.ColumnIndex == 0 && ce.RowIndex >= 0 && ce.RowIndex < _currentList.Count)
                {
                    bool val = Convert.ToBoolean(_gridAdapters.Rows[ce.RowIndex].Cells[0].Value);
                    NetMergeService.SetAdapterEnabled(_currentList[ce.RowIndex].Id, val);
                }
            };

            gridCard.Controls.Add(_gridAdapters);

            // 4. Live Log Card
            Panel logCard = Theme.CreateCard(10);
            logCard.Dock = DockStyle.Fill;

            _txtLog = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.BgInput,
                ForeColor = Theme.TextPrimary,
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                Font = Theme.FontBody,
                RightToLeft = RightToLeft.Yes
            };
            Theme.ApplyDarkScrollbars(_txtLog);
            _txtLog.Text = "آماده ادغام چند اینترنت (Wi-Fi + کابل LAN + اینترنت USB گوشی). تیک کارت‌های دلخواه را بزنید و روی «شروع ادغام اینترنت‌ها» کلیک کنید.\r\nبرای بازی‌های آنلاین یا ادغام سطح هسته ویندوز (UDP/TUN) می‌توانید از دکمه «موتور TUN سیستمی (net-merge رسمی)» استفاده کنید.";
            logCard.Controls.Add(_txtLog);

            this.Controls.Add(logCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            this.Controls.Add(gridCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            this.Controls.Add(ctrlCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            this.Controls.Add(kpiRow);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            this.Controls.Add(helpBanner);
        }

        private Panel BuildStatCard(string title, string val, out Label lblVal)
        {
            Panel wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4, 0, 4, 0), BackColor = Theme.BgMain };
            Panel card = Theme.CreateCard(10);
            card.Dock = DockStyle.Fill;

            Label lt = new Label
            {
                Text = title,
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 18,
                TextAlign = ContentAlignment.MiddleRight
            };
            lblVal = new Label
            {
                Text = val,
                Font = Theme.FontBodyBold,
                ForeColor = Theme.TextPrimary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight
            };
            card.Controls.Add(lblVal);
            card.Controls.Add(lt);
            wrap.Controls.Add(card);
            return wrap;
        }

        private void OnToggleMergeClicked(object sender, EventArgs e)
        {
            if (NetMergeService.IsRunning)
            {
                NetMergeService.StopMerging(_chkAutoProxy.Checked, delegate(string s) { SafeLog(s); });
                UpdateToggleVisual();
                return;
            }

            string err;
            bool ok = NetMergeService.StartMerging(
                NetMergeService.DefaultListenPort,
                _chkAutoProxy.Checked,
                delegate(string s) { SafeLog(s); },
                out err);
            if (!ok) AppendLog("✖ " + err);
            UpdateToggleVisual();
            RefreshGridAndStats();
        }

        private void UpdateToggleVisual()
        {
            bool running = NetMergeService.IsRunning;
            _btnToggleMerge.Text = running ? "توقف ادغام اینترنت‌ها" : "شروع ادغام اینترنت‌ها";
            RoundedButton rb = _btnToggleMerge as RoundedButton;
            if (rb != null) rb.BaseColor = running ? Theme.Danger : Theme.Accent;
            _btnToggleMerge.Invalidate();

            _lblState.Text = running ? "فعال (127.0.0.1:1089)" : "متوقف";
            _lblState.ForeColor = running ? Theme.Success : Theme.TextSecondary;
        }

        private void RefreshGridAndStats()
        {
            List<MergeAdapterInfo> list = NetMergeService.RefreshAdapters();
            _currentList = list;

            double sumDown = 0, sumUp = 0;
            foreach (MergeAdapterInfo a in list)
            {
                sumDown += a.DownloadMbps;
                sumUp += a.UploadMbps;
            }

            _lblTotalDown.Text = string.Format("{0:0.00} Mbps", sumDown);
            _lblTotalUp.Text = string.Format("{0:0.00} Mbps", sumUp);
            _lblTotalConns.Text = NetMergeService.TotalRequests.ToString();
            UpdateToggleVisual();

            if (_gridAdapters.Rows.Count != list.Count)
            {
                _gridAdapters.Rows.Clear();
                foreach (MergeAdapterInfo a in list)
                {
                    _gridAdapters.Rows.Add(
                        a.Enabled,
                        a.Name,
                        a.TypeLabel,
                        a.IpAddress + " → " + a.Gateway,
                        string.Format("{0:0.00}", a.DownloadMbps),
                        string.Format("{0:0.00}", a.UploadMbps),
                        a.TotalConnections.ToString());
                }
            }
            else
            {
                for (int i = 0; i < list.Count; i++)
                {
                    MergeAdapterInfo a = list[i];
                    DataGridViewRow row = _gridAdapters.Rows[i];
                    row.Cells[1].Value = a.Name;
                    row.Cells[2].Value = a.TypeLabel;
                    row.Cells[3].Value = a.IpAddress + " → " + a.Gateway;
                    row.Cells[4].Value = string.Format("{0:0.00}", a.DownloadMbps);
                    row.Cells[5].Value = string.Format("{0:0.00}", a.UploadMbps);
                    row.Cells[6].Value = a.TotalConnections.ToString();
                }
            }
        }

        private void SafeLog(string text)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            this.BeginInvoke((MethodInvoker)delegate { AppendLog(text); });
        }

        private void AppendLog(string text)
        {
            if (_txtLog.Text.StartsWith("آماده ادغام چند اینترنت")) _txtLog.Clear();
            _txtLog.AppendText(string.Format("[{0:HH:mm:ss}] {1}{2}", DateTime.Now, text, Environment.NewLine));
            _txtLog.ScrollToCaret();
        }
    }
}
