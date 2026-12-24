using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Net32.Models;
using Net32.Services;

namespace Net32.UI.Panels
{
    public class FileSharePanel : DoubleBufferedPanel
    {
        private readonly PeerNetworkService _peerService;
        private TextBox _txtFolder;
        private TextBox _txtShareName;
        private TextBox _txtSharePassword;
        private CheckBox _chkAllowWrite;
        private DataGridView _gridShares;

        private ComboBox _cbMapUnc;
        private ComboBox _cbDriveLetter;
        private TextBox _txtMapUser;
        private TextBox _txtMapPass;

        public FileSharePanel(PeerNetworkService peerService)
        {
            _peerService = peerService;
            this.Dock = DockStyle.Fill;
            this.BackColor = Theme.BgMain;
            this.Padding = new Padding(16);
            this.AutoScroll = true;
            this.RightToLeft = RightToLeft.Yes;

            BuildUI();
            RefreshShares();

            if (_peerService != null)
            {
                _peerService.PeerDiscovered += delegate
                {
                    if (!this.IsDisposed && this.IsHandleCreated)
                    {
                        this.BeginInvoke((MethodInvoker)delegate { PopulateRemoteSharesDropdown(); });
                    }
                };
            }
        }

        private void BuildUI()
        {
            Panel helpBanner = Theme.CreateHelpBanner(
                "اشتراک‌گذاری سریع پوشه و اتصال به پوشه سیستم مقابل",
                "با انتخاب هر پوشه، Net32 هم مجوز شبکه (SMB) و هم مجوز امنیتی پوشه (NTFS) را به صورت خودکار تنظیم می‌کند تا در ویندوز 7، 10 و 11 بدون خطای Access Denied باز شود.");

            // Create Share Card
            Panel createCard = Theme.CreateCard(14);
            createCard.Dock = DockStyle.Top;
            createCard.Height = 140;

            Label lblTitle = new Label
            {
                Text = "اشتراک‌گذاری پوشه جدید در شبکه محلی",
                Font = Theme.FontSubtitle,
                ForeColor = Theme.Warning,
                Dock = DockStyle.Top,
                Height = 26,
                TextAlign = ContentAlignment.MiddleRight
            };

            FlowLayoutPanel row1 = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 40,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 4, 0, 0)
            };

            _txtFolder = Theme.CreateInput("", 310);
            _txtFolder.RightToLeft = RightToLeft.No;

            Button btnBrowse = Theme.CreateButton("انتخاب پوشه...", Theme.BgCardHover, 115, 28);
            btnBrowse.Click += delegate(object s, EventArgs e)
            {
                using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                {
                    if (fbd.ShowDialog() == DialogResult.OK)
                    {
                        _txtFolder.Text = fbd.SelectedPath;
                        if (string.IsNullOrWhiteSpace(_txtShareName.Text))
                        {
                            _txtShareName.Text = Path.GetFileName(fbd.SelectedPath.TrimEnd('\\'));
                        }
                    }
                }
            };

            _txtShareName = Theme.CreateInput("SharedFiles", 125);
            _txtShareName.RightToLeft = RightToLeft.No;

            _txtSharePassword = Theme.CreateInput("", 115);
            _txtSharePassword.RightToLeft = RightToLeft.No;

            row1.Controls.Add(MakeLbl("مسیر:"));
            row1.Controls.Add(_txtFolder);
            row1.Controls.Add(btnBrowse);
            row1.Controls.Add(MakeLbl("نام اشتراک:"));
            row1.Controls.Add(_txtShareName);
            row1.Controls.Add(MakeLbl("رمز دلخواه (اختیاری):"));
            row1.Controls.Add(_txtSharePassword);

            FlowLayoutPanel row2 = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 42,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 6, 0, 0)
            };

            _chkAllowWrite = new CheckBox
            {
                Text = "اجازه ویرایش و کپی فایل توسط دیگران (Read / Write)",
                Checked = true,
                ForeColor = Theme.TextPrimary,
                Font = Theme.FontBody,
                AutoSize = true,
                Padding = new Padding(6, 4, 6, 0)
            };

            Button btnCreateShare = Theme.CreateButton("✔ اشتراک‌گذاری پوشه", Theme.Accent, 160, 32);
            btnCreateShare.Click += delegate(object s, EventArgs e)
            {
                string msg;
                bool ok = ShareService.CreateShare(_txtFolder.Text.Trim(), _txtShareName.Text.Trim(), _chkAllowWrite.Checked, _txtSharePassword.Text.Trim(), out msg);
                if (ok)
                {
                    PersistenceService.RememberSharedFolder(_txtShareName.Text.Trim(), _txtFolder.Text.Trim());
                }
                if (ok && _peerService != null)
                {
                    // Immediately broadcast updated share list & Net32Share username hint to all peers on the LAN!
                    System.Threading.ThreadPool.QueueUserWorkItem(delegate { _peerService.BroadcastDiscovery(); });
                }
                MessageBox.Show(msg, ok ? "موفق" : "خطا", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                RefreshShares();
            };

            Button btnEnableGuest = Theme.CreateButton("🔓 دسترسی عمومی (Guest)", Theme.BgCardHover, 165, 32);
            btnEnableGuest.Click += delegate
            {
                if (MessageBox.Show("حالت عمومی (Guest) باعث می‌شود سیستم‌های شبکه محلی بدون نیاز به رمز عبور به پوشه‌های اشتراکی دسترسی داشته باشند.\nآیا فعال شود؟", "حالت عمومی (Guest)", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    string msg;
                    DiagnosticsService.FixCheckItem("guest_share", new AppConfig(), out msg);
                    MessageBox.Show(msg, "حالت عمومی فعال شد", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };

            Button btnDisableGuest = Theme.CreateButton("🔒 حالت امن (بستن Guest)", Theme.BgCardHover, 165, 32);
            btnDisableGuest.Click += delegate
            {
                string msg;
                DiagnosticsService.DisableGuestShare(out msg);
                MessageBox.Show(msg, "حالت امن فعال شد", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            row2.Controls.Add(btnCreateShare);
            row2.Controls.Add(_chkAllowWrite);
            row2.Controls.Add(btnDisableGuest);
            row2.Controls.Add(btnEnableGuest);

            createCard.Controls.Add(row2);
            createCard.Controls.Add(row1);
            createCard.Controls.Add(lblTitle);

            // Existing Shares Grid Card
            Panel listCard = Theme.CreateCard(12);
            listCard.Dock = DockStyle.Top;
            listCard.Height = 195;

            Panel listToolbar = new Panel { Dock = DockStyle.Top, Height = 36 };
            Label lblList = new Label
            {
                Text = "پوشه‌های به اشتراک گذاشته شده روی این سیستم",
                Font = Theme.FontSubtitle,
                ForeColor = Theme.TextPrimary,
                Dock = DockStyle.Right,
                Width = 300,
                TextAlign = ContentAlignment.MiddleRight
            };

            Button btnCopyUnc = Theme.CreateButton("📋 کپی آدرس شبکه", Theme.Accent, 130, 28);
            btnCopyUnc.Dock = DockStyle.Left;
            btnCopyUnc.Click += delegate(object s, EventArgs e)
            {
                if (_gridShares.SelectedRows.Count > 0)
                {
                    string unc = Convert.ToString(_gridShares.SelectedRows[0].Cells[2].Value);
                    if (!string.IsNullOrEmpty(unc))
                    {
                        Clipboard.SetText(unc);
                        MessageBox.Show("مسیر کپی شد: " + unc, "کپی شد", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
            };

            Panel g1 = new Panel { Dock = DockStyle.Left, Width = 6 };
            Button btnRemove = Theme.CreateButton("🗑 حذف اشتراک", Theme.Danger, 115, 28);
            btnRemove.Dock = DockStyle.Left;
            btnRemove.Click += delegate(object s, EventArgs e)
            {
                if (_gridShares.SelectedRows.Count > 0)
                {
                    string name = Convert.ToString(_gridShares.SelectedRows[0].Cells[0].Value);
                    string msg;
                    ShareService.RemoveShare(name, out msg);
                    PersistenceService.ForgetSharedFolder(name);
                    MessageBox.Show(msg, "حذف اشتراک", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    RefreshShares();
                }
            };

            Panel g0 = new Panel { Dock = DockStyle.Left, Width = 6 };
            Button btnRefreshPerm = Theme.CreateButton("🔄 همگام‌سازی فایل‌ها (NTFS)", Theme.Accent, 185, 28);
            btnRefreshPerm.Dock = DockStyle.Left;
            btnRefreshPerm.Click += delegate(object s, EventArgs e)
            {
                if (_gridShares.SelectedRows.Count == 0)
                {
                    MessageBox.Show("ابتدا یک پوشه اشتراکی را از جدول انتخاب کنید.", "توجه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                string folderPath = Convert.ToString(_gridShares.SelectedRows[0].Cells[1].Value);
                string msg;
                bool ok = ShareService.RefreshSharePermissions(folderPath, true, out msg);
                MessageBox.Show(msg, ok ? "همگام‌سازی انجام شد" : "خطا", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Error);
            };

            listToolbar.Controls.Add(lblList);
            listToolbar.Controls.Add(btnRemove);
            listToolbar.Controls.Add(g1);
            listToolbar.Controls.Add(btnCopyUnc);
            listToolbar.Controls.Add(g0);
            listToolbar.Controls.Add(btnRefreshPerm);

            _gridShares = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleDataGrid(_gridShares);
            _gridShares.Columns.Add("Name", "نام اشتراک");
            _gridShares.Columns.Add("Path", "مسیر روی دیسک");
            _gridShares.Columns.Add("Unc", "آدرس دسترسی در شبکه");

            listCard.Controls.Add(_gridShares);
            listCard.Controls.Add(listToolbar);

            // Map Network Drive Card (generous height so nothing wraps/clips!)
            Panel mapCard = Theme.CreateCard(14);
            mapCard.Dock = DockStyle.Top;
            mapCard.Height = 158;

            Label lblMapTitle = new Label
            {
                Text = "اتصال به پوشه اشتراکی سیستم مقابل (Map Network Drive)",
                Font = Theme.FontSubtitle,
                ForeColor = Theme.AccentHover,
                Dock = DockStyle.Top,
                Height = 26,
                TextAlign = ContentAlignment.MiddleRight
            };

            FlowLayoutPanel mapRow1 = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 40,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 4, 0, 0)
            };

            _cbDriveLetter = Theme.CreateCombo(65);
            for (char c = 'Z'; c >= 'M'; c--) _cbDriveLetter.Items.Add(c + ":");
            _cbDriveLetter.SelectedIndex = 0;

            _cbMapUnc = new ComboBox
            {
                BackColor = Theme.BgInput,
                ForeColor = Theme.TextPrimary,
                FlatStyle = FlatStyle.Flat,
                DropDownStyle = ComboBoxStyle.DropDown,
                Font = Theme.FontMono,
                Width = 285,
                RightToLeft = RightToLeft.No
            };

            Button btnRefreshRemoteShares = Theme.CreateButton("🔄", Theme.BgCardHover, 34, 28);
            btnRefreshRemoteShares.Click += delegate { RefreshRemoteSharesLiveAsync(); };

            _txtMapUser = Theme.CreateInput("", 130); _txtMapUser.RightToLeft = RightToLeft.No;
            _txtMapPass = Theme.CreateInput("", 120); _txtMapPass.RightToLeft = RightToLeft.No; _txtMapPass.UseSystemPasswordChar = true;

            mapRow1.Controls.Add(MakeLbl("درایو:"));
            mapRow1.Controls.Add(_cbDriveLetter);
            mapRow1.Controls.Add(MakeLbl("پوشه سیستم مقابل:"));
            mapRow1.Controls.Add(_cbMapUnc);
            mapRow1.Controls.Add(btnRefreshRemoteShares);
            mapRow1.Controls.Add(MakeLbl("نام کاربری:"));
            mapRow1.Controls.Add(_txtMapUser);

            FlowLayoutPanel mapRow2 = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 46,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 6, 0, 0)
            };

            Button btnMap = Theme.CreateButton("🔗 اتصال به عنوان درایو شبکه", Theme.Accent, 200, 34);
            btnMap.Click += delegate(object s, EventArgs e)
            {
                string unc = ShareService.NormalizeUncPath(_cbMapUnc.Text);
                if (string.IsNullOrEmpty(unc))
                {
                    MessageBox.Show("ابتدا یک پوشه اشتراکی از لیست انتخاب یا آدرس آن را وارد کنید (مثلاً \\\\192.168.1.15\\GAME).", "توجه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                _cbMapUnc.Text = unc;
                string user = _txtMapUser.Text.Trim();
                string pass = _txtMapPass.Text;

                EnsureCredentialsForUnc(unc, ref user, ref pass);

                string msg;
                string driveLetter = _cbDriveLetter.SelectedItem.ToString();
                bool ok = ShareService.MapNetworkDrive(
                    driveLetter,
                    unc,
                    user,
                    pass,
                    out msg);
                if (ok)
                {
                    PersistenceService.RememberMappedDrive(driveLetter, unc, user, pass);
                }
                MessageBox.Show(msg, ok ? "موفق" : "خطا", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Error);
            };

            Button btnOpenDirect = Theme.CreateButton("📂 باز کردن مستقیم در Explorer", Theme.Accent, 205, 34);
            btnOpenDirect.Click += delegate(object s, EventArgs e)
            {
                string unc = ShareService.NormalizeUncPath(_cbMapUnc.Text);
                if (string.IsNullOrEmpty(unc))
                {
                    MessageBox.Show("ابتدا یک پوشه اشتراکی از لیست انتخاب یا آدرس آن را وارد کنید.", "توجه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                _cbMapUnc.Text = unc;
                string user = _txtMapUser.Text.Trim();
                string pass = _txtMapPass.Text;

                EnsureCredentialsForUnc(unc, ref user, ref pass);

                if (unc.StartsWith("\\\\") && !string.IsNullOrEmpty(user))
                {
                    string rest = unc.Substring(2);
                    int slash = rest.IndexOf('\\');
                    string host = slash > 0 ? rest.Substring(0, slash) : rest;
                    ShareService.ClearAllCachedCredentials(host);
                    ShareService.RememberPeerCredentials(host, user, pass);
                    CommandRunner.Run("cmdkey", string.Format("/add:{0} /user:\"{1}\" /pass:\"{2}\"", host, user, pass));
                }
                ShareService.OpenUncInExplorer(unc);
            };

            Button btnClearCreds = Theme.CreateButton("🧹 پاک‌سازی کش رمزها", Theme.Danger, 155, 34);
            btnClearCreds.Click += delegate
            {
                string unc = ShareService.NormalizeUncPath(_cbMapUnc.Text);
                string host = "";
                if (unc.StartsWith("\\\\"))
                {
                    string rest = unc.Substring(2);
                    int slash = rest.IndexOf('\\');
                    host = slash > 0 ? rest.Substring(0, slash) : rest;
                }
                string msg = ShareService.ClearAllCachedCredentials(host);
                _txtMapUser.Text = "";
                _txtMapPass.Text = "";
                MessageBox.Show(msg, "پاک‌سازی کش اعتبارنامه", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            mapRow2.Controls.Add(MakeLbl("رمز ورود ویندوز مقابل (نه پین ۴ رقمی):"));
            mapRow2.Controls.Add(_txtMapPass);
            mapRow2.Controls.Add(btnMap);
            mapRow2.Controls.Add(btnOpenDirect);
            mapRow2.Controls.Add(btnClearCreds);

            mapCard.Controls.Add(mapRow2);
            mapCard.Controls.Add(mapRow1);
            mapCard.Controls.Add(lblMapTitle);

            this.Controls.Add(mapCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            this.Controls.Add(listCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            this.Controls.Add(createCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            this.Controls.Add(helpBanner);
        }

        private void EnsureCredentialsForUnc(string unc, ref string user, ref string pass)
        {
            if (!string.IsNullOrEmpty(user) || _peerService == null || string.IsNullOrEmpty(unc) || !unc.StartsWith("\\\\"))
                return;

            string rest = unc.Substring(2);
            int slash = rest.IndexOf('\\');
            string host = slash > 0 ? rest.Substring(0, slash) : rest;

            if (string.Equals(host, ShareService.LastConnectedHost, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrEmpty(ShareService.LastConnectedUser))
            {
                user = ShareService.LastConnectedUser;
                pass = ShareService.LastConnectedPass ?? "";
                _txtMapUser.Text = user;
                _txtMapPass.Text = pass;
                return;
            }

            string detectedUser = "";
            string altMsaUser = "";
            foreach (PeerInfo p in _peerService.GetDiscoveredPeers())
            {
                if (p.IpAddress == host)
                {
                    if (!string.IsNullOrEmpty(p.WindowsUserHint)) detectedUser = p.WindowsUserHint;
                    if (!string.IsNullOrEmpty(p.MicrosoftAccountHint)) altMsaUser = p.MicrosoftAccountHint;
                    break;
                }
            }
            if (string.IsNullOrEmpty(detectedUser))
            {
                Cursor.Current = Cursors.WaitCursor;
                PeerInfo live = _peerService.QueryPeerInfo(host, 2000);
                Cursor.Current = Cursors.Default;
                if (live != null)
                {
                    if (!string.IsNullOrEmpty(live.WindowsUserHint)) detectedUser = live.WindowsUserHint;
                    if (!string.IsNullOrEmpty(live.MicrosoftAccountHint)) altMsaUser = live.MicrosoftAccountHint;
                }
            }
            ShareService.LastConnectedAltUser = altMsaUser;

            if (!string.IsNullOrEmpty(detectedUser))
            {
                string enteredPass;
                if (PromptPasswordForDetectedUser(host, detectedUser, out enteredPass))
                {
                    user = detectedUser;
                    pass = enteredPass;
                    _txtMapUser.Text = user;
                    _txtMapPass.Text = pass;
                }
            }
        }

        private bool PromptPasswordForDetectedUser(string host, string detectedUser, out string password)
        {
            password = "";
            using (Form dlg = new Form())
            {
                dlg.Text = "ورود رمز عبور برای اتصال درایو شبکه";
                dlg.Size = new Size(470, 225);
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.BackColor = Theme.BgMain;
                dlg.ForeColor = Theme.TextPrimary;
                dlg.Font = Theme.FontBody;
                dlg.RightToLeft = RightToLeft.Yes;
                dlg.Padding = new Padding(16);

                Label lbl = new Label
                {
                    Text = string.Format("✔ نام کاربری اشتراک روی {0} خودکار شناسایی شد:\n{1}\nرمزی که روی سیستم مقابل تعیین کرده‌اید را وارد کنید:", host, detectedUser),
                    Font = Theme.FontSmall,
                    ForeColor = Theme.Success,
                    Dock = DockStyle.Top,
                    Height = 64,
                    TextAlign = ContentAlignment.TopRight
                };

                TextBox tbPass = Theme.CreateInput("", 420);
                tbPass.Dock = DockStyle.Top;
                tbPass.RightToLeft = RightToLeft.No;
                tbPass.UseSystemPasswordChar = true;

                Panel row = new Panel { Dock = DockStyle.Bottom, Height = 42 };
                Button btnOk = Theme.CreateButton("اتصال درایو ✔", Theme.Accent, 140, 34);
                btnOk.Dock = DockStyle.Left;
                btnOk.Click += delegate { dlg.DialogResult = DialogResult.OK; dlg.Close(); };

                Button btnCancel = Theme.CreateButton("بدون رمز (ادامه)", Theme.BgCardHover, 130, 34);
                btnCancel.Dock = DockStyle.Right;
                btnCancel.Click += delegate { dlg.DialogResult = DialogResult.Cancel; dlg.Close(); };

                row.Controls.Add(btnOk);
                row.Controls.Add(btnCancel);

                dlg.AcceptButton = btnOk;
                dlg.CancelButton = btnCancel;
                dlg.Shown += delegate { tbPass.Focus(); };

                dlg.Controls.Add(row);
                dlg.Controls.Add(tbPass);
                dlg.Controls.Add(lbl);

                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    password = tbPass.Text;
                    return true;
                }
                return false;
            }
        }

        private Label MakeLbl(string text)
        {
            return new Label
            {
                Text = text,
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                AutoSize = true,
                Padding = new Padding(4, 6, 4, 0)
            };
        }

        public void RefreshShares()
        {
            _gridShares.Rows.Clear();
            string ip = SystemInfoService.GetPrimaryLocalIp();
            List<ShareInfo> shares = ShareService.GetShares();
            foreach (ShareInfo s in shares)
            {
                _gridShares.Rows.Add(s.Name, s.Path, string.Format("\\\\{0}\\{1}", ip, s.Name));
            }

            PopulateRemoteSharesDropdown();
        }

        private void RefreshRemoteSharesLiveAsync()
        {
            if (_peerService == null) return;
            Cursor.Current = Cursors.WaitCursor;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                List<string> ips = new List<string>();
                foreach (PeerInfo p in _peerService.GetDiscoveredPeers())
                {
                    if (!string.IsNullOrEmpty(p.IpAddress) && !ips.Contains(p.IpAddress))
                        ips.Add(p.IpAddress);
                }
                if (!string.IsNullOrEmpty(ShareService.LastConnectedHost) && !ips.Contains(ShareService.LastConnectedHost))
                    ips.Add(ShareService.LastConnectedHost);

                List<string> liveUncs = new List<string>();
                foreach (string ip in ips)
                {
                    PeerInfo fresh = _peerService.QueryPeerInfo(ip, 2500);
                    if (fresh != null && fresh.Shares != null)
                    {
                        foreach (string sh in fresh.Shares)
                        {
                            string unc = string.Format("\\\\{0}\\{1}", ip, sh);
                            if (!liveUncs.Contains(unc)) liveUncs.Add(unc);
                        }
                    }
                }
                _peerService.BroadcastDiscovery();

                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        Cursor.Current = Cursors.Default;
                        if (liveUncs.Count > 0)
                        {
                            string prev = _cbMapUnc.Text;
                            _cbMapUnc.Items.Clear();
                            foreach (string u in liveUncs) _cbMapUnc.Items.Add(u);
                            if (!string.IsNullOrWhiteSpace(prev) && _cbMapUnc.Items.Contains(prev))
                                _cbMapUnc.SelectedItem = prev;
                            else
                                _cbMapUnc.SelectedIndex = 0;
                            _cbMapUnc.DroppedDown = true;
                        }
                        else
                        {
                            PopulateRemoteSharesDropdown();
                        }
                    });
                }
            });
        }

        private void PopulateRemoteSharesDropdown()
        {
            string previous = _cbMapUnc.Text;
            _cbMapUnc.Items.Clear();

            if (_peerService != null)
            {
                foreach (PeerInfo p in _peerService.GetDiscoveredPeers())
                {
                    if (string.IsNullOrEmpty(p.IpAddress)) continue;
                    if (p.Shares != null && p.Shares.Count > 0)
                    {
                        foreach (string sh in p.Shares)
                        {
                            string unc = string.Format("\\\\{0}\\{1}", p.IpAddress, sh);
                            if (!_cbMapUnc.Items.Contains(unc)) _cbMapUnc.Items.Add(unc);
                        }
                    }
                    else
                    {
                        string root = "\\\\" + p.IpAddress;
                        if (!_cbMapUnc.Items.Contains(root)) _cbMapUnc.Items.Add(root);
                    }
                }
            }

            if (!string.IsNullOrEmpty(ShareService.LastConnectedHost))
            {
                if (string.IsNullOrWhiteSpace(_txtMapUser.Text) && !string.IsNullOrEmpty(ShareService.LastConnectedUser))
                {
                    _txtMapUser.Text = ShareService.LastConnectedUser;
                    _txtMapPass.Text = ShareService.LastConnectedPass ?? "";
                }
            }

            if (_cbMapUnc.Items.Count > 0)
            {
                if (!string.IsNullOrWhiteSpace(previous) && _cbMapUnc.Items.Contains(previous))
                    _cbMapUnc.SelectedItem = previous;
                else if (string.IsNullOrWhiteSpace(previous) || previous.StartsWith(@"\\192.168.137.1"))
                    _cbMapUnc.SelectedIndex = 0;
            }
        }
    }
}
