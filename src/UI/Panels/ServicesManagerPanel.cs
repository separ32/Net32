using System;
using System.Collections.Generic;
using System.Drawing;
using System.ServiceProcess;
using System.Threading;
using System.Windows.Forms;
using Net32.Services;

namespace Net32.UI.Panels
{
    public class ServicesManagerPanel : DoubleBufferedPanel
    {
        private class NetServiceDef
        {
            public string Name;
            public string PersianTitle;
            public string Role;
            public bool Essential;

            public NetServiceDef(string name, string title, string role, bool essential)
            {
                Name = name;
                PersianTitle = title;
                Role = role;
                Essential = essential;
            }
        }

        private readonly List<NetServiceDef> _definitions = new List<NetServiceDef>
        {
            new NetServiceDef("LanmanServer", "Server (اشتراک‌گذاری فایل)", "امکان اشتراک‌گذاری پوشه‌ها و پرینتر روی شبکه محلی", true),
            new NetServiceDef("LanmanWorkstation", "Workstation (کلاینت شبکه)", "امکان اتصال به پوشه‌های اشتراکی سیستم‌های دیگر", true),
            new NetServiceDef("FDResPub", "Function Discovery Resource Publication", "حیاتی در ویندوز 10/11 برای دیده‌شدن سیستم در Network", true),
            new NetServiceDef("fdPHost", "Function Discovery Provider Host", "شناسایی کامپیوترها و دستگاه‌های شبکه محلی", true),
            new NetServiceDef("SSDPSRV", "SSDP Discovery", "کشف خودکار سیستم‌ها و دستگاه‌های شبکه", true),
            new NetServiceDef("upnphost", "UPnP Device Host", "میزبانی و شناسایی دستگاه‌های شبکه محلی", true),
            new NetServiceDef("lmhosts", "TCP/IP NetBIOS Helper", "ترجمه نام کامپیوترها (کلیدی در ارتباط ویندوز 7 و 10/11)", true),
            new NetServiceDef("Dnscache", "DNS Client", "ترجمه آدرس‌های اینترنتی و نام‌های شبکه", true),
            new NetServiceDef("Dhcp", "DHCP Client", "دریافت خودکار آی‌پی از مودم یا سرور", true),
            new NetServiceDef("NlaSvc", "Network Location Awareness", "تشخیص نوع شبکه (Private / Public)", true),
            new NetServiceDef("netprofm", "Network List Service", "مدیریت پروفایل‌های شبکه ویندوز", true),
            new NetServiceDef("SharedAccess", "Internet Connection Sharing (ICS)", "اشتراک‌گذاری اینترنت بین لن و وایرلس", false),
            new NetServiceDef("WlanSvc", "WLAN AutoConfig (وایرلس)", "مدیریت کارت وایرلس و هات‌اسپات ویندوز", false),
            new NetServiceDef("Browser", "Computer Browser (ویندوز 7)", "نمایش لیست سیستم‌های شبکه در ویندوز 7", false)
        };

        private DataGridView _grid;
        private Label _lblStatus;
        private Button _btnRefresh;
        private Button _btnStartSelected;
        private Button _btnRestartSelected;
        private Button _btnFixAll;

        private bool _hasLoadedOnce;
        private bool _isRunning;

        public ServicesManagerPanel()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Theme.BgMain;
            this.Padding = new Padding(16);
            this.RightToLeft = RightToLeft.Yes;

            BuildUI();
            this.VisibleChanged += delegate(object s, EventArgs e)
            {
                if (this.Visible && !_hasLoadedOnce && !_isRunning)
                {
                    RefreshServicesAsync();
                }
            };
        }

        private void BuildUI()
        {
            Panel helpBanner = Theme.CreateHelpBanner(
                "مانیتور و مدیریت سرویس‌های حیاتی شبکه ویندوز (14 سرویس کلیدی)",
                "بخش بزرگی از مشکلات دیده‌نشدن سیستم در شبکه (مخصوصاً بین ویندوز 7 و 10/11) به دلیل متوقف‌بودن سرویس‌هایی مثل FDResPub، fdPHost، lmhosts یا LanmanServer است. با یک کلیک همه را فعال کنید.");

            Panel toolbar = new Panel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(0, 10, 0, 6) };

            _btnFixAll = Theme.CreateButton("⚡ فعال‌سازی خودکار همه سرویس‌های ضروری", Theme.Success, 260, 36);
            _btnFixAll.Dock = DockStyle.Right;
            _btnFixAll.Click += delegate(object s, EventArgs e) { FixAllServicesAsync(); };

            Panel g1 = new Panel { Dock = DockStyle.Right, Width = 8 };
            _btnStartSelected = Theme.CreateButton("▶ شروع سرویس انتخابی", Theme.Accent, 155, 36);
            _btnStartSelected.Dock = DockStyle.Right;
            _btnStartSelected.Click += delegate(object s, EventArgs e) { ControlSelectedService("start"); };

            Panel g2 = new Panel { Dock = DockStyle.Right, Width = 8 };
            _btnRestartSelected = Theme.CreateButton("🔄 ریستارت سرویس", Theme.Warning, 135, 36);
            _btnRestartSelected.Dock = DockStyle.Right;
            _btnRestartSelected.Click += delegate(object s, EventArgs e) { ControlSelectedService("restart"); };

            Panel g3 = new Panel { Dock = DockStyle.Right, Width = 8 };
            _btnRefresh = Theme.CreateButton("بروزرسانی", Color.FromArgb(71, 85, 105), 95, 36);
            _btnRefresh.Dock = DockStyle.Right;
            _btnRefresh.Click += delegate(object s, EventArgs e) { RefreshServicesAsync(); };

            _lblStatus = new Label
            {
                Text = "در حال خواندن وضعیت سرویس‌ها...",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };

            toolbar.Controls.Add(_lblStatus);
            toolbar.Controls.Add(_btnRefresh);
            toolbar.Controls.Add(g3);
            toolbar.Controls.Add(_btnRestartSelected);
            toolbar.Controls.Add(g2);
            toolbar.Controls.Add(_btnStartSelected);
            toolbar.Controls.Add(g1);
            toolbar.Controls.Add(_btnFixAll);

            _grid = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleDataGrid(_grid);
            _grid.Columns.Add("Status", "وضعیت");
            _grid.Columns.Add("Name", "نام سرویس");
            _grid.Columns.Add("Title", "عنوان");
            _grid.Columns.Add("Role", "نقش در شبکه");

            _grid.Columns[0].FillWeight = 15;
            _grid.Columns[1].FillWeight = 18;
            _grid.Columns[2].FillWeight = 27;
            _grid.Columns[3].FillWeight = 40;

            this.Controls.Add(_grid);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            this.Controls.Add(toolbar);
            this.Controls.Add(helpBanner);
        }

        public void RefreshServicesAsync()
        {
            if (_isRunning) return;
            _isRunning = true;
            SetBusy(true, "در حال بررسی سرویس‌های ویندوز...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<string[]> rows = new List<string[]>();
                int running = 0;
                int stopped = 0;

                foreach (NetServiceDef def in _definitions)
                {
                    string stText = "موجود نیست";
                    try
                    {
                        using (ServiceController sc = new ServiceController(def.Name))
                        {
                            if (sc.Status == ServiceControllerStatus.Running)
                            {
                                stText = "✔ در حال اجرا";
                                running++;
                            }
                            else
                            {
                                stText = "✖ متوقف (" + sc.Status + ")";
                                stopped++;
                            }
                        }
                    }
                    catch
                    {
                        stText = "— موجود نیست";
                    }
                    rows.Add(new string[] { stText, def.Name, def.PersianTitle, def.Role });
                }

                if (!this.IsDisposed)
                {
                    if (this.IsHandleCreated)
                    {
                        this.BeginInvoke((MethodInvoker)delegate
                        {
                            _isRunning = false;
                            _hasLoadedOnce = true;
                            _grid.Rows.Clear();
                            foreach (string[] r in rows)
                            {
                                int idx = _grid.Rows.Add(r[0], r[1], r[2], r[3]);
                                Color col = r[0].StartsWith("✔") ? Theme.Success : (r[0].StartsWith("✖") ? Theme.Danger : Theme.TextSecondary);
                                _grid.Rows[idx].Cells[0].Style.ForeColor = col;
                                _grid.Rows[idx].Cells[0].Style.Font = Theme.FontBodyBold;
                            }
                            SetBusy(false, string.Format("{0} سرویس فعال | {1} متوقف", running, stopped));
                        });
                    }
                    else
                    {
                        _isRunning = false;
                    }
                }
            });
        }

        private void ControlSelectedService(string action)
        {
            if (_grid.SelectedRows.Count == 0) return;
            string svcName = Convert.ToString(_grid.SelectedRows[0].Cells[1].Value);
            if (string.IsNullOrEmpty(svcName)) return;

            SetBusy(true, "در حال اعمال عملیات روی " + svcName + "...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (action == "restart")
                    {
                        CommandRunner.Run("net", "stop \"" + svcName + "\" /y");
                    }
                    DiagnosticsService.EnsureServiceRunning(svcName);
                }
                catch
                {
                }
                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate { RefreshServicesAsync(); });
                }
            });
        }

        private void FixAllServicesAsync()
        {
            SetBusy(true, "در حال تنظیم و اجرای همه سرویس‌های ضروری شبکه...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                int fixedCount = 0;
                foreach (NetServiceDef def in _definitions)
                {
                    if (def.Essential)
                    {
                        if (DiagnosticsService.EnsureServiceRunning(def.Name))
                            fixedCount++;
                    }
                }
                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        MessageBox.Show(
                            string.Format("{0} سرویس ضروری شبکه روی حالت Automatic قرار گرفتند و اجرا شدند.", fixedCount),
                            "سرویس‌های شبکه",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                        RefreshServicesAsync();
                    });
                }
            });
        }

        private void SetBusy(bool busy, string text)
        {
            _btnRefresh.Enabled = !busy;
            _btnStartSelected.Enabled = !busy;
            _btnRestartSelected.Enabled = !busy;
            _btnFixAll.Enabled = !busy;
            if (text != null) _lblStatus.Text = text;
        }
    }
}
