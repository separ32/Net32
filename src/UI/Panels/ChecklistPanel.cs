using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Net32.Models;
using Net32.Services;

namespace Net32.UI.Panels
{
    public class ChecklistPanel : DoubleBufferedPanel
    {
        private readonly AppConfig _config;
        private DataGridView _grid;
        private List<CheckItem> _items = new List<CheckItem>();
        private Label _lblSummary;
        private Label _lblTip;
        private Button _btnRefresh;
        private Button _btnFixSelected;
        private Button _btnFixAll;

        private bool _hasLoadedOnce;
        private bool _isRunning;

        public ChecklistPanel(AppConfig config)
        {
            _config = config;
            this.Dock = DockStyle.Fill;
            this.BackColor = Theme.BgMain;
            this.Padding = new Padding(16);
            this.RightToLeft = RightToLeft.Yes;

            BuildUI();
            this.VisibleChanged += delegate(object s, EventArgs e)
            {
                if (this.Visible && !_hasLoadedOnce && !_isRunning)
                {
                    RunChecksAsync();
                }
            };
        }

        public void EnsureLoaded()
        {
            if (!_hasLoadedOnce && !_isRunning)
            {
                RunChecksAsync();
            }
        }

        private void BuildUI()
        {
            Panel helpBanner = Theme.CreateHelpBanner(
                "چک‌لیست هوشمند رفع مشکل شبکه (مخصوص ویندوز 7 تا 11)",
                "این چک‌لیست تمام تنظیمات حیاتی فایروال، پینگ، سرویس‌های شناسایی شبکه، SMBv2، دسترسی مهمان (AllowInsecureGuestAuth) و NTLMv2 را بررسی و با یک کلیک اصلاح می‌کند.");

            Panel toolbar = new Panel();
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = 52;
            toolbar.Padding = new Padding(0, 10, 0, 6);

            _btnFixAll = Theme.CreateButton("⚡ رفع خودکار همه موارد", Theme.Success, 185, 36);
            _btnFixAll.Dock = DockStyle.Right;
            _btnFixAll.Click += delegate(object s, EventArgs e) { FixAllAsync(); };

            Panel g1 = new Panel { Dock = DockStyle.Right, Width = 8 };

            _btnFixSelected = Theme.CreateButton("🔧 رفع مورد انتخاب‌شده", Theme.Accent, 165, 36);
            _btnFixSelected.Dock = DockStyle.Right;
            _btnFixSelected.Click += delegate(object s, EventArgs e) { FixSelectedAsync(); };

            Panel g2 = new Panel { Dock = DockStyle.Right, Width = 8 };

            _btnRefresh = Theme.CreateButton("🔄 بررسی مجدد", Color.FromArgb(71, 85, 105), 125, 36);
            _btnRefresh.Dock = DockStyle.Right;
            _btnRefresh.Click += delegate(object s, EventArgs e) { RunChecksAsync(); };

            _lblSummary = new Label();
            _lblSummary.Text = "در حال بررسی سیستم...";
            _lblSummary.Font = Theme.FontBodyBold;
            _lblSummary.ForeColor = Theme.TextSecondary;
            _lblSummary.Dock = DockStyle.Fill;
            _lblSummary.TextAlign = ContentAlignment.MiddleLeft;

            toolbar.Controls.Add(_lblSummary);
            toolbar.Controls.Add(_btnRefresh);
            toolbar.Controls.Add(g2);
            toolbar.Controls.Add(_btnFixSelected);
            toolbar.Controls.Add(g1);
            toolbar.Controls.Add(_btnFixAll);

            // Bottom detail / help tip card
            Panel tipCard = Theme.CreateCard(12);
            tipCard.Dock = DockStyle.Bottom;
            tipCard.Height = 84;

            _lblTip = new Label();
            _lblTip.Text = "روی هر ردیف کلیک کنید تا توضیح کامل و راهنمای آن نمایش داده شود.";
            _lblTip.Font = Theme.FontBody;
            _lblTip.ForeColor = Theme.TextPrimary;
            _lblTip.Dock = DockStyle.Fill;
            _lblTip.TextAlign = ContentAlignment.MiddleRight;
            tipCard.Controls.Add(_lblTip);

            Panel spBottom = new Panel { Dock = DockStyle.Bottom, Height = 10 };

            // Grid
            _grid = new DataGridView();
            _grid.Dock = DockStyle.Fill;
            Theme.StyleDataGrid(_grid);

            _grid.Columns.Add("Status", "وضعیت");
            _grid.Columns.Add("Category", "دسته");
            _grid.Columns.Add("Title", "عنوان بررسی");
            _grid.Columns.Add("Detail", "جزئیات فعلی");

            _grid.Columns[0].FillWeight = 14;
            _grid.Columns[1].FillWeight = 20;
            _grid.Columns[2].FillWeight = 33;
            _grid.Columns[3].FillWeight = 33;

            _grid.SelectionChanged += delegate(object s, EventArgs e)
            {
                if (_grid.SelectedRows.Count > 0)
                {
                    int idx = _grid.SelectedRows[0].Index;
                    if (idx >= 0 && idx < _items.Count)
                    {
                        CheckItem item = _items[idx];
                        _lblTip.Text = string.Format("توضیح: {0}\n💡 نکته راهنما: {1}", item.Description, item.HelpTip);
                    }
                }
            };

            Panel spTop = new Panel { Dock = DockStyle.Top, Height = 8 };

            this.Controls.Add(_grid);
            this.Controls.Add(spBottom);
            this.Controls.Add(tipCard);
            this.Controls.Add(spTop);
            this.Controls.Add(toolbar);
            this.Controls.Add(helpBanner);
        }

        public void RunChecksAsync()
        {
            if (_isRunning) return;
            _isRunning = true;
            SetBusy(true, "در حال بررسی تنظیمات شبکه...");

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<CheckItem> results = null;
                string err = null;
                try
                {
                    results = DiagnosticsService.RunChecklist(_config);
                }
                catch (Exception ex)
                {
                    err = ex.Message;
                }

                MethodInvoker applyUi = delegate
                {
                    _isRunning = false;
                    _hasLoadedOnce = true;
                    if (results != null)
                    {
                        _items = results;
                        BindGrid();
                        SetBusy(false, null);
                    }
                    else
                    {
                        SetBusy(false, "خطا در بررسی تنظیمات: " + (err ?? "نامشخص"));
                    }
                };

                if (!this.IsDisposed)
                {
                    if (this.IsHandleCreated)
                    {
                        this.BeginInvoke(applyUi);
                    }
                    else
                    {
                        _isRunning = false;
                    }
                }
            });
        }

        private void BindGrid()
        {
            _grid.Rows.Clear();
            int okCount = 0;
            int issueCount = 0;

            foreach (CheckItem item in _items)
            {
                string statusText;
                Color statusColor;
                if (item.Status == CheckStatus.Ok)
                {
                    statusText = "✔ سالم";
                    statusColor = Theme.Success;
                    okCount++;
                }
                else if (item.Status == CheckStatus.Warning)
                {
                    statusText = "⚠ نیاز به اصلاح";
                    statusColor = Theme.Warning;
                    issueCount++;
                }
                else
                {
                    statusText = "✖ خطا";
                    statusColor = Theme.Danger;
                    issueCount++;
                }

                int rowIdx = _grid.Rows.Add(statusText, item.Category, item.Title, item.StatusDetail);
                _grid.Rows[rowIdx].Cells[0].Style.ForeColor = statusColor;
                _grid.Rows[rowIdx].Cells[0].Style.Font = Theme.FontBodyBold;
            }

            _lblSummary.Text = string.Format("نتیجه: {0} مورد سالم | {1} مورد نیازمند اصلاح", okCount, issueCount);
            _lblSummary.ForeColor = issueCount == 0 ? Theme.Success : Theme.Warning;
        }

        private void FixSelectedAsync()
        {
            if (_grid.SelectedRows.Count == 0) return;
            int idx = _grid.SelectedRows[0].Index;
            if (idx < 0 || idx >= _items.Count) return;

            CheckItem item = _items[idx];
            if (!item.CanAutoFix)
            {
                MessageBox.Show("این مورد فقط جهت اطلاع‌رسانی و تست است و اصلاح خودکار ندارد.\n" + item.HelpTip, "راهنما", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            SetBusy(true, "در حال رفع مشکل: " + item.Title);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string msg;
                bool ok = DiagnosticsService.FixCheckItem(item.Id, _config.PreferredWorkgroup, out msg);
                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        MessageBox.Show(msg, ok ? "موفق" : "توجه", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                        RunChecksAsync();
                    });
                }
            });
        }

        private void FixAllAsync()
        {
            SetBusy(true, "در حال رفع خودکار تمام موارد...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                int fixedCount = 0;
                foreach (CheckItem item in _items)
                {
                    if (item.Status != CheckStatus.Ok && item.CanAutoFix)
                    {
                        string msg;
                        if (DiagnosticsService.FixCheckItem(item.Id, _config.PreferredWorkgroup, out msg))
                            fixedCount++;
                    }
                }
                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        MessageBox.Show(
                            string.Format("تعداد {0} مورد با موفقیت اصلاح شد.\nنکته: اگر بین ویندوز 7 و 10/11 متصل می‌شوید، این کار را در سیستم مقابل نیز انجام دهید.", fixedCount),
                            "پایان رفع مشکل خودکار",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                        RunChecksAsync();
                    });
                }
            });
        }

        private void SetBusy(bool busy, string status)
        {
            _btnRefresh.Enabled = !busy;
            _btnFixSelected.Enabled = !busy;
            _btnFixAll.Enabled = !busy;
            if (status != null)
            {
                _lblSummary.Text = status;
                _lblSummary.ForeColor = Theme.AccentHover;
            }
        }
    }
}
