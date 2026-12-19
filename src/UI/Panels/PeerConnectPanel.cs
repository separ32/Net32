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
    public class PeerConnectPanel : DoubleBufferedPanel
    {
        private readonly AppConfig _config;
        private readonly PeerNetworkService _peerService;

        private DataGridView _peersGrid;
        private TextBox _txtPeerIp;
        private RichTextBox _txtDiagLog;
        private Button _btnScan;
        private Button _btnTestAll;
        private Button _btnSendFile;
        private Button _btnSpeedTest;
        private Button _btnOpenShares;
        private ProgressBar _progressBar;
        private Label _lblTransferStatus;

        public PeerConnectPanel(AppConfig config, PeerNetworkService peerService)
        {
            _config = config;
            _peerService = peerService;

            this.Dock = DockStyle.Fill;
            this.BackColor = Theme.BgMain;
            this.Padding = new Padding(16);
            this.RightToLeft = RightToLeft.Yes;

            BuildUI();

            _peerService.PeerDiscovered += delegate(PeerInfo p)
            {
                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate { RefreshPeersGrid(); });
                }
            };

            _peerService.PeerAutoHealed += delegate(PeerInfo p, PeerDiagnosticResult diag, int fixedCount)
            {
                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        RefreshPeersGrid();
                        _lblTransferStatus.Text = fixedCount > 0
                            ? string.Format("🔧 سیستم «{0}» خودکار پیدا شد و {1} مشکل ارتباطی اصلاح گردید!", p.MachineName, fixedCount)
                            : string.Format("🟢 سیستم «{0}» ({1}) به صورت خودکار متصل و بررسی شد.", p.MachineName, p.IpAddress);
                    });
                }
            };
        }

        private void BuildUI()
        {
            Panel helpBanner = Theme.CreateHelpBanner(
                "جفت‌سازی و عیب‌یابی خودکار بین سیستم‌های دارای Net32",
                "وقتی Net32 روی دو یا چند سیستم باز باشد، به صورت خودکار همدیگر را پیدا می‌کنند و در صورت وجود مشکل در پینگ، نت یا فایل، خودکار اقدام به رفع آن می‌کنند.");

            // Top Discovery & IP Row
            Panel topCard = Theme.CreateCard(12);
            topCard.Dock = DockStyle.Top;
            topCard.Height = 165;

            Panel ipBar = new Panel { Dock = DockStyle.Top, Height = 38 };

            Label lblIp = new Label
            {
                Text = "آی‌پی سیستم مقابل:",
                Font = Theme.FontBodyBold,
                ForeColor = Theme.TextPrimary,
                Dock = DockStyle.Right,
                Width = 125,
                TextAlign = ContentAlignment.MiddleRight
            };

            _txtPeerIp = Theme.CreateInput(string.IsNullOrEmpty(_config.LastPeerIp) ? "192.168.137.1" : _config.LastPeerIp, 150);
            _txtPeerIp.Dock = DockStyle.Right;
            _txtPeerIp.RightToLeft = RightToLeft.No;
            _txtPeerIp.Font = Theme.FontMono;

            Panel g1 = new Panel { Dock = DockStyle.Right, Width = 8 };
            _btnTestAll = Theme.CreateButton("🔍 تست کامل (پینگ + نت + فایل)", Theme.Accent, 215, 32);
            _btnTestAll.Dock = DockStyle.Right;
            _btnTestAll.Click += delegate(object s, EventArgs e) { RunFullPeerDiagnosticsAsync(); };

            Panel g2 = new Panel { Dock = DockStyle.Right, Width = 8 };
            CheckBox chkAutoPair = new CheckBox
            {
                Text = "جفت‌سازی و فیکس خودکار",
                Checked = _peerService.AutoPairAndHealEnabled,
                ForeColor = Theme.Success,
                Font = Theme.FontBodyBold,
                Dock = DockStyle.Right,
                Width = 175,
                CheckAlign = ContentAlignment.MiddleRight,
                TextAlign = ContentAlignment.MiddleRight
            };
            chkAutoPair.CheckedChanged += delegate(object s, EventArgs e)
            {
                _peerService.AutoPairAndHealEnabled = chkAutoPair.Checked;
            };

            _btnScan = Theme.CreateButton("🔄 بروزرسانی", Color.FromArgb(71, 85, 105), 100, 32);
            _btnScan.Dock = DockStyle.Right;
            _btnScan.Click += delegate(object s, EventArgs e) { ScanPeers(); };

            ipBar.Controls.Add(_btnScan);
            ipBar.Controls.Add(chkAutoPair);
            ipBar.Controls.Add(g2);
            ipBar.Controls.Add(_btnTestAll);
            ipBar.Controls.Add(g1);
            ipBar.Controls.Add(_txtPeerIp);
            ipBar.Controls.Add(lblIp);

            _peersGrid = new DataGridView();
            _peersGrid.Dock = DockStyle.Fill;
            Theme.StyleDataGrid(_peersGrid);
            _peersGrid.Columns.Add("Name", "نام سیستم");
            _peersGrid.Columns.Add("IP", "آی‌پی");
            _peersGrid.Columns.Add("OS", "سیستم‌عامل");
            _peersGrid.Columns.Add("Role", "نقش");
            _peersGrid.Columns.Add("Workgroup", "Workgroup");
            _peersGrid.CellClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex >= 0 && _peersGrid.Rows[e.RowIndex].Cells[1].Value != null)
                {
                    _txtPeerIp.Text = _peersGrid.Rows[e.RowIndex].Cells[1].Value.ToString();
                }
            };

            topCard.Controls.Add(_peersGrid);
            topCard.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 6 });
            topCard.Controls.Add(ipBar);

            // Action Bar for File Transfer, Speed Test, Open SMB
            Panel actionCard = Theme.CreateCard(12);
            actionCard.Dock = DockStyle.Bottom;
            actionCard.Height = 96;

            FlowLayoutPanel actionFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 40,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false
            };

            _btnSendFile = Theme.CreateButton("📤 ارسال مستقیم فایل به سیستم مقابل", Theme.Success, 235, 34);
            _btnSendFile.Click += delegate(object s, EventArgs e) { SendFileAsync(); };

            _btnSpeedTest = Theme.CreateButton("⚡ تست سرعت شبکه (Mbps)", Theme.Warning, 185, 34);
            _btnSpeedTest.Click += delegate(object s, EventArgs e) { RunSpeedTestAsync(); };

            _btnOpenShares = Theme.CreateButton("📂 پوشه‌های مقابل (\\\\IP)", Color.FromArgb(71, 85, 105), 175, 34);
            _btnOpenShares.Click += delegate(object s, EventArgs e)
            {
                string ip = _txtPeerIp.Text.Trim();
                if (!string.IsNullOrEmpty(ip)) ShareService.OpenUncInExplorer("\\\\" + ip);
            };

            Button btnSecureCred = Theme.CreateButton("🔐 اتصال امن (با یوزر/رمز)", Theme.Indigo, 185, 34);
            btnSecureCred.Click += delegate { OpenSecureCredentialsDialog(); };

            actionFlow.Controls.Add(_btnSendFile);
            actionFlow.Controls.Add(_btnSpeedTest);
            actionFlow.Controls.Add(btnSecureCred);
            actionFlow.Controls.Add(_btnOpenShares);

            _progressBar = new ProgressBar
            {
                Dock = DockStyle.Bottom,
                Height = 14,
                Minimum = 0,
                Maximum = 100
            };

            _lblTransferStatus = new Label
            {
                Text = "فایل‌های دریافتی به صورت خودکار در پوشه Downloads ذخیره می‌شوند.",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight
            };

            actionCard.Controls.Add(_lblTransferStatus);
            actionCard.Controls.Add(_progressBar);
            actionCard.Controls.Add(actionFlow);

            // Middle Diagnostics Result Output
            Panel logCard = Theme.CreateCard(10);
            logCard.Dock = DockStyle.Fill;

            Label lblLogTitle = new Label
            {
                Text = "گزارش زنده عیب‌یابی ارتباط (پینگ، اینترنت، اشتراک فایل و سازگاری ویندوز 7 تا 11)",
                Font = Theme.FontBodyBold,
                ForeColor = Theme.AccentHover,
                Dock = DockStyle.Top,
                Height = 24,
                TextAlign = ContentAlignment.MiddleRight
            };

            _txtDiagLog = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.BgInput,
                ForeColor = Theme.TextPrimary,
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                Font = Theme.FontBody,
                RightToLeft = RightToLeft.Yes
            };
            _txtDiagLog.Text = "برای شروع، آی‌پی سیستم مقابل را وارد کنید (یا اسکن شبکه را بزنید) و روی «تست کامل» کلیک کنید.";

            logCard.Controls.Add(_txtDiagLog);
            logCard.Controls.Add(lblLogTitle);

            this.Controls.Add(logCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 10 });
            this.Controls.Add(actionCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            this.Controls.Add(topCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            this.Controls.Add(helpBanner);
        }

        public void ScanPeers()
        {
            _peerService.BroadcastDiscovery();
            RefreshPeersGrid();
            _lblTransferStatus.Text = "درخواست شناسایی به تمام سیستم‌های شبکه ارسال شد...";
        }

        private void RefreshPeersGrid()
        {
            _peersGrid.Rows.Clear();
            List<PeerInfo> peers = _peerService.GetDiscoveredPeers();
            foreach (PeerInfo p in peers)
            {
                _peersGrid.Rows.Add(p.MachineName, p.IpAddress, p.OsName, p.ScenarioName, p.Workgroup);
            }
            if (peers.Count > 0 && (string.IsNullOrWhiteSpace(_txtPeerIp.Text) || _txtPeerIp.Text.Trim() == "192.168.137.1"))
            {
                _txtPeerIp.Text = peers[0].IpAddress;
            }
        }

        private void RunFullPeerDiagnosticsAsync()
        {
            string ip = _txtPeerIp.Text.Trim();
            if (string.IsNullOrEmpty(ip))
            {
                MessageBox.Show("لطفاً آی‌پی سیستم مقابل را وارد کنید.", "توجه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _config.LastPeerIp = ip;
            _config.Save();

            _btnTestAll.Enabled = false;
            _txtDiagLog.Text = "در حال تست پینگ، اتصال Net32، وضعیت اینترنت و پورت اشتراک فایل (SMB 445) روی " + ip + "...";

            ThreadPool.QueueUserWorkItem(delegate
            {
                PeerDiagnosticResult res = _peerService.RunPeerDiagnostics(ip);
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("══════════════════════════════════════════════════");
                sb.AppendLine("نتیجه عیب‌یابی ارتباط با " + ip);
                sb.AppendLine("══════════════════════════════════════════════════");
                sb.AppendLine((res.PingSuccess ? "✔ [پینگ] " : "✖ [پینگ] ") + res.PingMessage);
                sb.AppendLine((res.ControlPortSuccess ? "✔ [ارتباط Net32] " : "⚠ [ارتباط Net32] ") + res.ControlMessage);
                sb.AppendLine((res.LocalInternetOk ? "✔ [اینترنت] " : "⚠ [اینترنت] ") + res.InternetMessage);
                sb.AppendLine((res.SmbPort445Open ? "✔ [اشتراک فایل SMB] " : "✖ [اشتراک فایل SMB] ") + res.SmbMessage);

                if (res.RemoteInfo != null)
                {
                    sb.AppendLine();
                    sb.AppendLine("اطلاعات سیستم مقابل:");
                    sb.AppendLine("  • نام کامپیوتر: " + res.RemoteInfo.MachineName);
                    sb.AppendLine("  • سیستم‌عامل: " + res.RemoteInfo.OsName);
                    sb.AppendLine("  • نقش انتخابی: " + res.RemoteInfo.ScenarioName);
                    sb.AppendLine("  • گروه کاری (Workgroup): " + res.RemoteInfo.Workgroup);
                    if (!string.IsNullOrEmpty(res.RemoteInfo.WindowsUserHint))
                    {
                        sb.AppendLine("  • نام کاربری پیشنهادی برای اتصال امن: " + res.RemoteInfo.WindowsUserHint);
                    }
                    if (res.RemoteInfo.Shares != null && res.RemoteInfo.Shares.Count > 0)
                    {
                        sb.AppendLine("  • پوشه‌های اشتراکی فعال: " + string.Join(" ، ", res.RemoteInfo.Shares.ToArray()));
                    }
                }

                if (res.Recommendations.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("💡 پیشنهادهای هوشمند رفع مشکل:");
                    foreach (string rec in res.Recommendations)
                    {
                        sb.AppendLine("  ← " + rec);
                    }
                }
                else
                {
                    sb.AppendLine();
                    sb.AppendLine("🎉 عالی! هیچ مشکلی در ارتباط پایه بین دو سیستم مشاهده نشد.");
                }

                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        _txtDiagLog.Text = sb.ToString();
                        _btnTestAll.Enabled = true;
                    });
                }
            });
        }

        private void SendFileAsync()
        {
            string ip = _txtPeerIp.Text.Trim();
            if (string.IsNullOrEmpty(ip))
            {
                MessageBox.Show("ابتدا آی‌پی سیستم مقابل را وارد کنید.", "توجه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "انتخاب فایل برای ارسال مستقیم به " + ip;
                if (ofd.ShowDialog() != DialogResult.OK) return;

                string filePath = ofd.FileName;
                _btnSendFile.Enabled = false;
                _progressBar.Value = 0;
                _lblTransferStatus.Text = "در حال ارسال فایل...";

                ThreadPool.QueueUserWorkItem(delegate
                {
                    string msg;
                    bool ok = _peerService.SendFileToPeer(ip, filePath, delegate(int pct, double speed)
                    {
                        if (!this.IsDisposed && this.IsHandleCreated)
                        {
                            this.BeginInvoke((MethodInvoker)delegate
                            {
                                _progressBar.Value = Math.Min(100, Math.Max(0, pct));
                                _lblTransferStatus.Text = string.Format("در حال ارسال: {0}% ({1:0.0} MB/s)", pct, speed);
                            });
                        }
                    }, out msg);

                    if (!this.IsDisposed && this.IsHandleCreated)
                    {
                        this.BeginInvoke((MethodInvoker)delegate
                        {
                            _btnSendFile.Enabled = true;
                            _progressBar.Value = ok ? 100 : 0;
                            _lblTransferStatus.Text = msg;
                            MessageBox.Show(msg, ok ? "ارسال موفق" : "خطا در ارسال", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                        });
                    }
                });
            }
        }

        private void OpenSecureCredentialsDialog()
        {
            string ip = _txtPeerIp.Text.Trim();
            if (string.IsNullOrEmpty(ip))
            {
                MessageBox.Show("ابتدا آی‌پی سیستم مقابل را وارد کنید.", "توجه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // Always auto-detect exact remote Windows username (from cache OR live TCP query!)
            string suggestedUser = "";
            foreach (PeerInfo p in _peerService.GetDiscoveredPeers())
            {
                if (p.IpAddress == ip && !string.IsNullOrEmpty(p.WindowsUserHint))
                {
                    suggestedUser = p.WindowsUserHint;
                    break;
                }
            }
            if (string.IsNullOrEmpty(suggestedUser))
            {
                Cursor.Current = Cursors.WaitCursor;
                PeerInfo live = _peerService.QueryPeerInfo(ip, 2500);
                Cursor.Current = Cursors.Default;
                if (live != null && !string.IsNullOrEmpty(live.WindowsUserHint))
                {
                    suggestedUser = live.WindowsUserHint;
                }
            }
            bool autoDetected = !string.IsNullOrEmpty(suggestedUser);
            if (!autoDetected) suggestedUser = ip + "\\User";

            using (Form dlg = new Form())
            {
                dlg.Text = "اتصال امن با نام کاربری و رمز ویندوز مقابل";
                dlg.Size = new Size(510, 320);
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.BackColor = Theme.BgMain;
                dlg.ForeColor = Theme.TextPrimary;
                dlg.Font = Theme.FontBody;
                dlg.RightToLeft = RightToLeft.Yes;
                dlg.Padding = new Padding(16);

                Label info = new Label
                {
                    Text = autoDetected
                        ? ("✔ نام کاربری سیستم مقابل خودکار پیدا شد: " + suggestedUser + "\nفقط رمز عبور اصلی ویندوز مقابل (نه پین ۴ رقمی) را وارد کرده و Enter بزنید:")
                        : ("نام کاربری سیستم مقابل را وارد کنید (اگر اکانت مایکروسافت است: MicrosoftAccount\\ایمیل)\nو رمز عبور اصلی ویندوز مقابل (نه پین ۴ رقمی) را بنویسید:"),
                    Font = Theme.FontSmall,
                    ForeColor = autoDetected ? Theme.Success : Theme.AccentHover,
                    Dock = DockStyle.Top,
                    Height = 62,
                    TextAlign = ContentAlignment.TopRight
                };

                Label lUser = new Label { Text = "نام کاربری سیستم مقابل (قابل ویرایش):", Dock = DockStyle.Top, Height = 24, ForeColor = Theme.TextSecondary, TextAlign = ContentAlignment.MiddleRight };
                TextBox tbUser = Theme.CreateInput(suggestedUser, 440);
                tbUser.Dock = DockStyle.Top;
                tbUser.RightToLeft = RightToLeft.No;

                Label lPass = new Label { Text = "رمز عبور اصلی ویندوز مقابل:", Dock = DockStyle.Top, Height = 26, ForeColor = Theme.TextSecondary, TextAlign = ContentAlignment.MiddleRight };
                TextBox tbPass = Theme.CreateInput("", 440);
                tbPass.Dock = DockStyle.Top;
                tbPass.RightToLeft = RightToLeft.No;
                tbPass.UseSystemPasswordChar = true;

                Panel btnRow = new Panel { Dock = DockStyle.Bottom, Height = 44 };
                Button btnOk = Theme.CreateButton("🔐 ذخیره و باز کردن پوشه‌ها", Theme.Success, 210, 36);
                btnOk.Dock = DockStyle.Left;
                btnOk.Click += delegate
                {
                    string u = tbUser.Text.Trim();
                    string pw = tbPass.Text;
                    if (string.IsNullOrEmpty(u))
                    {
                        MessageBox.Show("نام کاربری را وارد کنید.", "توجه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    CommandRunner.Run("cmdkey", "/delete:" + ip);
                    CommandRunner.Run("net", "use * /delete /y");
                    CommandResult r = CommandRunner.Run("cmdkey", string.Format("/add:{0} /user:\"{1}\" /pass:\"{2}\"", ip, u, pw));
                    if (r.Success)
                    {
                        ShareService.EnsureLinkedConnectionsEnabled();
                        ShareService.RememberPeerCredentials(ip, u, pw);
                        ShareService.OpenUncInExplorer("\\\\" + ip);
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    else
                    {
                        MessageBox.Show("خطا در ذخیره اطلاعات ورود:\n" + r.StdOut + "\n" + r.StdErr, "خطا", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                };

                Button btnCancel = Theme.CreateButton("انصراف", Color.FromArgb(71, 85, 105), 90, 36);
                btnCancel.Dock = DockStyle.Right;
                btnCancel.Click += delegate { dlg.Close(); };

                btnRow.Controls.Add(btnOk);
                btnRow.Controls.Add(btnCancel);

                dlg.AcceptButton = btnOk;
                dlg.CancelButton = btnCancel;
                dlg.Shown += delegate
                {
                    if (autoDetected) tbPass.Focus();
                    else tbUser.Focus();
                };

                dlg.Controls.Add(btnRow);
                dlg.Controls.Add(tbPass);
                dlg.Controls.Add(lPass);
                dlg.Controls.Add(tbUser);
                dlg.Controls.Add(lUser);
                dlg.Controls.Add(info);

                dlg.ShowDialog(this);
            }
        }

        private void RunSpeedTestAsync()
        {
            string ip = _txtPeerIp.Text.Trim();
            if (string.IsNullOrEmpty(ip)) return;

            _btnSpeedTest.Enabled = false;
            _lblTransferStatus.Text = "در حال اجرای تست سرعت 8 مگابایتی با " + ip + "...";

            ThreadPool.QueueUserWorkItem(delegate
            {
                double mbps, mbit;
                string msg;
                bool ok = _peerService.RunSpeedTest(ip, out mbps, out mbit, out msg);

                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        _btnSpeedTest.Enabled = true;
                        _lblTransferStatus.Text = msg;
                        MessageBox.Show(msg, ok ? "نتیجه تست سرعت" : "خطا", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                    });
                }
            });
        }
    }
}
