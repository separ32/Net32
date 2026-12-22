using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Net32.Models;
using Net32.Services;

namespace Net32.UI.Panels
{
    public class FreeAccessPanel : DoubleBufferedPanel
    {
        private ComboBox _cbModeSelector;
        private Panel _modeHost;

        // Mode 1: WARP / Gool / Psiphon
        private Panel _mode1Panel;
        private ComboBox _cbTunnelProtocol;
        private ComboBox _cbPsiphonCountry;
        private CheckBox _chkWarpScan;
        private CheckBox _chkAutoProxy;
        private Button _btnDownloadCore;
        private Button _btnConnectCore;
        private Label _lblCoreStatus;

        // Mode 2: Native Public DNS & Manual Proxy
        private Panel _mode2Panel;
        private ComboBox _cbDnsAdapter;
        private ComboBox _cbDnsPreset;
        private TextBox _txtManualProxy;

        // Mode 3: VPN / Hiddify / WARP LAN Bypass
        private Panel _mode3Panel;

        private RichTextBox _txtLog;

        public FreeAccessPanel()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Theme.BgMain;
            this.Padding = new Padding(14);
            this.RightToLeft = RightToLeft.Yes;

            BuildUI();
            this.VisibleChanged += delegate
            {
                if (this.Visible) RefreshAdaptersAndState();
            };
        }

        private void BuildUI()
        {
            // Clean Mode Selector Card (User picks their exact consumption mode — zero clutter!)
            Panel selectorCard = Theme.CreateCard(12);
            selectorCard.Dock = DockStyle.Top;
            selectorCard.Height = 84;

            Label lblSelTitle = new Label
            {
                Text = "انتخاب مدل مصرف (اتصال آزاد، DNS آنتی‌تحریم و هماهنگی با شبکه محلی)",
                Font = Theme.FontBodyBold,
                ForeColor = Theme.TextPrimary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 22,
                TextAlign = ContentAlignment.MiddleRight
            };

            FlowLayoutPanel selFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 6, 0, 0)
            };

            _cbModeSelector = Theme.CreateCombo(420);
            _cbModeSelector.Items.Add("حالت ۱: اتصال رایگان WARP / WARP-in-WARP / Psiphon (هسته متن‌باز)");
            _cbModeSelector.Items.Add("حالت ۲: DNSهای عمومی و آنتی‌تحریم + پروکسی دستی (بومی ویندوز ۷ تا ۱۱)");
            _cbModeSelector.Items.Add("حالت ۳: رفع تداخل Hiddify / WARP / VPN با اشتراک فایل شبکه محلی");
            _cbModeSelector.SelectedIndex = 0;
            _cbModeSelector.SelectedIndexChanged += delegate { SwitchMode(_cbModeSelector.SelectedIndex); };

            selFlow.Controls.Add(MakeFieldLabel("مدل مصرف:"));
            selFlow.Controls.Add(_cbModeSelector);

            selectorCard.Controls.Add(selFlow);
            selectorCard.Controls.Add(lblSelTitle);

            // Dynamic Mode Host Card
            _modeHost = new Panel
            {
                Dock = DockStyle.Top,
                Height = 165,
                BackColor = Theme.BgMain
            };

            BuildMode1Panel();
            BuildMode2Panel();
            BuildMode3Panel();

            _modeHost.Controls.Add(_mode1Panel);
            _modeHost.Controls.Add(_mode2Panel);
            _modeHost.Controls.Add(_mode3Panel);

            // Live Log Output Card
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
            _txtLog.Text = "مدل مصرف خود را از کادر بالا انتخاب کنید. تمام تنظیمات این بخش کاملاً مجزا از شبکه محلی بوده و استثنای LAN به صورت خودکار حفظ می‌شود.";
            logCard.Controls.Add(_txtLog);

            this.Controls.Add(logCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            this.Controls.Add(_modeHost);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            this.Controls.Add(selectorCard);

            SwitchMode(0);
        }

        private void BuildMode1Panel()
        {
            _mode1Panel = Theme.CreateCard(12);
            _mode1Panel.Dock = DockStyle.Fill;

            _lblCoreStatus = new Label
            {
                Text = "",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 20,
                TextAlign = ContentAlignment.MiddleRight
            };

            FlowLayoutPanel row1 = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 40,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 6, 0, 0)
            };

            _cbTunnelProtocol = Theme.CreateCombo(215);
            _cbTunnelProtocol.Items.Add("WARP استاندارد (Cloudflare)");
            _cbTunnelProtocol.Items.Add("WARP-in-WARP (Gool — قوی‌تر)");
            _cbTunnelProtocol.Items.Add("Psiphon روی WARP (سایفون رایگان)");
            _cbTunnelProtocol.SelectedIndex = 0;

            _cbPsiphonCountry = Theme.CreateCombo(135);
            _cbPsiphonCountry.Items.Add("کشور: خودکار");
            _cbPsiphonCountry.Items.Add("DE (آلمان)");
            _cbPsiphonCountry.Items.Add("NL (هلند)");
            _cbPsiphonCountry.Items.Add("US (آمریکا)");
            _cbPsiphonCountry.Items.Add("GB (انگلیس)");
            _cbPsiphonCountry.Items.Add("FR (فرانسه)");
            _cbPsiphonCountry.SelectedIndex = 0;
            _cbPsiphonCountry.Enabled = false;

            _cbTunnelProtocol.SelectedIndexChanged += delegate
            {
                _cbPsiphonCountry.Enabled = (_cbTunnelProtocol.SelectedIndex == 2);
            };

            row1.Controls.Add(MakeFieldLabel("پروتکل:"));
            row1.Controls.Add(_cbTunnelProtocol);
            row1.Controls.Add(MakeFieldLabel("موقعیت:"));
            row1.Controls.Add(_cbPsiphonCountry);

            FlowLayoutPanel row2 = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 32,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };

            _chkWarpScan = new CheckBox
            {
                Text = "اسکن خودکار بهترین IP کلودفلر (--scan)",
                Checked = false,
                AutoSize = true,
                ForeColor = Theme.TextPrimary,
                BackColor = Color.Transparent,
                Font = Theme.FontSmall,
                Margin = new Padding(12, 2, 0, 2)
            };

            _chkAutoProxy = new CheckBox
            {
                Text = "تنظیم خودکار پروکسی سیستم + حفظ شبکه محلی (LAN Bypass)",
                Checked = true,
                AutoSize = true,
                ForeColor = Theme.TextPrimary,
                BackColor = Color.Transparent,
                Font = Theme.FontSmall,
                Margin = new Padding(8, 2, 0, 2)
            };

            row2.Controls.Add(_chkWarpScan);
            row2.Controls.Add(_chkAutoProxy);

            FlowLayoutPanel row3 = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 8, 0, 0)
            };

            _btnConnectCore = Theme.CreateButton("اتصال", Theme.Accent, 140, 36);
            _btnConnectCore.Margin = new Padding(4);
            _btnConnectCore.Click += OnConnectCoreClicked;

            _btnDownloadCore = Theme.CreateButton("دانلود / بروزرسانی هسته warp-plus", Theme.BgCardHover, 225, 36);
            _btnDownloadCore.Margin = new Padding(4);
            _btnDownloadCore.Click += OnDownloadCoreClicked;

            row3.Controls.Add(_btnConnectCore);
            row3.Controls.Add(_btnDownloadCore);

            _mode1Panel.Controls.Add(row3);
            _mode1Panel.Controls.Add(row2);
            _mode1Panel.Controls.Add(row1);
            _mode1Panel.Controls.Add(_lblCoreStatus);
        }

        private void BuildMode2Panel()
        {
            _mode2Panel = Theme.CreateCard(12);
            _mode2Panel.Dock = DockStyle.Fill;

            FlowLayoutPanel dnsRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 42,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };

            _cbDnsAdapter = Theme.CreateCombo(175);
            _cbDnsPreset = Theme.CreateCombo(280);
            foreach (DnsPreset p in FreeAccessService.GetPublicDnsPresets())
            {
                _cbDnsPreset.Items.Add(p);
            }
            if (_cbDnsPreset.Items.Count > 0) _cbDnsPreset.SelectedIndex = 0;

            Button btnApplyDns = Theme.CreateButton("اعمال DNS", Theme.Accent, 105, 34);
            btnApplyDns.Margin = new Padding(4, 0, 4, 0);
            btnApplyDns.Click += delegate
            {
                string adapter = _cbDnsAdapter.SelectedItem != null ? _cbDnsAdapter.SelectedItem.ToString() : "";
                DnsPreset preset = _cbDnsPreset.SelectedItem as DnsPreset;
                if (preset == null) return;
                btnApplyDns.Enabled = false;
                AppendLog("در حال اعمال DNS روی کارت «" + adapter + "» ...");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string msg;
                    bool ok = FreeAccessService.ApplyDnsToAdapter(adapter, preset.Primary, preset.Secondary, out msg);
                    SafeLog((ok ? "✔ " : "✖ ") + msg);
                    if (!this.IsDisposed && this.IsHandleCreated)
                    {
                        this.BeginInvoke((MethodInvoker)delegate { btnApplyDns.Enabled = true; });
                    }
                });
            };

            Button btnResetDns = Theme.CreateButton("DNS خودکار (DHCP)", Theme.BgCardHover, 140, 34);
            btnResetDns.Margin = new Padding(4, 0, 4, 0);
            btnResetDns.Click += delegate
            {
                string adapter = _cbDnsAdapter.SelectedItem != null ? _cbDnsAdapter.SelectedItem.ToString() : "";
                btnResetDns.Enabled = false;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string msg;
                    bool ok = FreeAccessService.ResetDnsToDhcp(adapter, out msg);
                    SafeLog((ok ? "✔ " : "✖ ") + msg);
                    if (!this.IsDisposed && this.IsHandleCreated)
                    {
                        this.BeginInvoke((MethodInvoker)delegate { btnResetDns.Enabled = true; });
                    }
                });
            };

            dnsRow.Controls.Add(MakeFieldLabel("کارت شبکه:"));
            dnsRow.Controls.Add(_cbDnsAdapter);
            dnsRow.Controls.Add(MakeFieldLabel("سرویس DNS:"));
            dnsRow.Controls.Add(_cbDnsPreset);
            dnsRow.Controls.Add(btnApplyDns);
            dnsRow.Controls.Add(btnResetDns);

            FlowLayoutPanel proxyRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 46,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 10, 0, 0)
            };

            _txtManualProxy = Theme.CreateInput("127.0.0.1:12334", 165);
            _txtManualProxy.RightToLeft = RightToLeft.No;
            _txtManualProxy.Margin = new Padding(4, 4, 4, 0);

            Button btnEnableProxy = Theme.CreateButton("فعال‌سازی پروکسی سیستم", Theme.BgCardHover, 170, 34);
            btnEnableProxy.Margin = new Padding(4, 0, 4, 0);
            btnEnableProxy.Click += delegate
            {
                string msg;
                bool ok = FreeAccessService.SetWindowsSystemProxy(true, _txtManualProxy.Text.Trim(), true, out msg);
                AppendLog((ok ? "✔ " : "✖ ") + msg);
            };

            Button btnDisableProxy = Theme.CreateButton("خاموش کردن پروکسی", Theme.BgCardHover, 145, 34);
            btnDisableProxy.Margin = new Padding(4, 0, 4, 0);
            btnDisableProxy.Click += delegate
            {
                string msg;
                bool ok = FreeAccessService.SetWindowsSystemProxy(false, "", true, out msg);
                AppendLog((ok ? "✔ " : "✖ ") + msg);
            };

            Button btnBenchDns = Theme.CreateButton("تست پینگ DNSها", Theme.BgCardHover, 130, 34);
            btnBenchDns.Margin = new Padding(4, 0, 4, 0);
            btnBenchDns.Click += delegate
            {
                AppendLog("در حال تست سرعت پاسخگویی DNSهای عمومی...");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string res = NetworkConfigService.BenchmarkDnsServers();
                    SafeLog(res);
                });
            };

            proxyRow.Controls.Add(MakeFieldLabel("پروکسی دستی (مثل Hiddify):"));
            proxyRow.Controls.Add(_txtManualProxy);
            proxyRow.Controls.Add(btnEnableProxy);
            proxyRow.Controls.Add(btnDisableProxy);
            proxyRow.Controls.Add(btnBenchDns);

            Label lblDnsHint = new Label
            {
                Text = "کاملاً بومی و سازگار با ویندوز ۷ تا ۱۱ (بدون نیاز به دانلود هسته اضافی). پروکسی با استثنای خودکار شبکه محلی تنظیم می‌شود.",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Bottom,
                Height = 24,
                TextAlign = ContentAlignment.MiddleRight
            };

            _mode2Panel.Controls.Add(lblDnsHint);
            _mode2Panel.Controls.Add(proxyRow);
            _mode2Panel.Controls.Add(dnsRow);
        }

        private void BuildMode3Panel()
        {
            _mode3Panel = Theme.CreateCard(12);
            _mode3Panel.Dock = DockStyle.Fill;

            Label lblM3 = new Label
            {
                Text = "رفع تداخل Hiddify، Cloudflare WARP و VPNها با اشتراک فایل و پینگ شبکه محلی",
                Font = Theme.FontBodyBold,
                ForeColor = Theme.TextPrimary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 24,
                TextAlign = ContentAlignment.MiddleRight
            };

            Label lblM3Sub = new Label
            {
                Text = "اگر با روشن کردن فیلترشکن یا WARP دسترسی به پوشه‌های اشتراکی (192.168.x.x) قطع می‌شود، با یک کلیک استثنای LAN را اعمال کنید.",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 24,
                TextAlign = ContentAlignment.MiddleRight
            };

            FlowLayoutPanel m3Flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                WrapContents = true,
                Padding = new Padding(0, 12, 0, 0)
            };

            Button btnInspect = Theme.CreateButton("بررسی وضعیت VPN و پروکسی فعال", Theme.BgCardHover, 225, 36);
            btnInspect.Margin = new Padding(4);
            btnInspect.Click += delegate
            {
                AppendLog(FreeAccessService.InspectActiveVpnAndProxyStatus());
            };

            Button btnLanBypass = Theme.CreateButton("اعمال استثنای شبکه محلی (LAN Bypass)", Theme.Accent, 245, 36);
            btnLanBypass.Margin = new Padding(4);
            btnLanBypass.Click += delegate
            {
                AppendLog(FreeAccessService.ApplyLanBypassForVpns());
            };

            Button btnClearStuck = Theme.CreateButton("پاک‌سازی کامل پروکسی گیرکرده ویندوز", Theme.BgCardHover, 230, 36);
            btnClearStuck.Margin = new Padding(4);
            btnClearStuck.Click += delegate
            {
                string msg;
                FreeAccessService.SetWindowsSystemProxy(false, "", true, out msg);
                CommandRunner.Run("netsh", "winhttp reset proxy");
                AppendLog("✔ " + msg + " (WinHTTP نیز ریست شد).");
            };

            m3Flow.Controls.Add(btnLanBypass);
            m3Flow.Controls.Add(btnInspect);
            m3Flow.Controls.Add(btnClearStuck);

            _mode3Panel.Controls.Add(m3Flow);
            _mode3Panel.Controls.Add(lblM3Sub);
            _mode3Panel.Controls.Add(lblM3);
        }

        private void SwitchMode(int index)
        {
            _mode1Panel.Visible = (index == 0);
            _mode2Panel.Visible = (index == 1);
            _mode3Panel.Visible = (index == 2);
            RefreshAdaptersAndState();
        }

        private void RefreshAdaptersAndState()
        {
            bool installed = FreeAccessService.IsCoreInstalled;
            bool running = FreeAccessService.IsCoreRunning;

            _lblCoreStatus.Text = running
                ? "وضعیت هسته: متصل روی 127.0.0.1:8086 (آماده استفاده)"
                : (installed
                    ? "وضعیت هسته: نصب‌شده و آماده اتصال (پورت محلی 127.0.0.1:8086)"
                    : "وضعیت هسته: هنوز دانلود نشده (برای استفاده از WARP/Psiphon ابتدا دکمه دانلود هسته را بزنید؛ حجم Net32.exe تغییری نمی‌کند)");

            _btnConnectCore.Text = running ? "قطع اتصال" : "اتصال";
            RoundedButton rb = _btnConnectCore as RoundedButton;
            if (rb != null) rb.BaseColor = running ? Theme.Danger : Theme.Accent;
            _btnConnectCore.Invalidate();

            if (_cbDnsAdapter != null && _cbDnsAdapter.Items.Count == 0)
            {
                List<AdapterInfo> adapters = NetworkConfigService.GetNetworkAdapters();
                AdapterInfo primary = DiagnosticsService.FindPrimaryPhysicalAdapter();
                int sel = 0;
                for (int i = 0; i < adapters.Count; i++)
                {
                    _cbDnsAdapter.Items.Add(adapters[i].Name);
                    if (primary != null && adapters[i].Name == primary.Name) sel = i;
                }
                if (_cbDnsAdapter.Items.Count > 0) _cbDnsAdapter.SelectedIndex = sel;
            }
        }

        private void OnDownloadCoreClicked(object sender, EventArgs e)
        {
            _btnDownloadCore.Enabled = false;
            _btnConnectCore.Enabled = false;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string err;
                bool ok = FreeAccessService.DownloadWarpPlusCore(delegate(string s) { SafeLog(s); }, out err);
                if (!ok) SafeLog("✖ " + err);
                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        _btnDownloadCore.Enabled = true;
                        _btnConnectCore.Enabled = true;
                        RefreshAdaptersAndState();
                    });
                }
            });
        }

        private void OnConnectCoreClicked(object sender, EventArgs e)
        {
            if (FreeAccessService.IsCoreRunning)
            {
                FreeAccessService.StopCore(true);
                AppendLog("اتصال قطع شد و پروکسی سیستم به حالت عادی برگشت.");
                RefreshAdaptersAndState();
                return;
            }

            if (!FreeAccessService.IsCoreInstalled)
            {
                DialogResult dr = MessageBox.Show(
                    "هسته رسمی و متن‌باز warp-plus هنوز دانلود نشده است.\nآیا همین الان از گیت‌هاب رسمی دانلود و آماده شود؟",
                    "دانلود هسته اتصال آزاد",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (dr == DialogResult.Yes)
                {
                    OnDownloadCoreClicked(sender, e);
                }
                return;
            }

            string mode = _cbTunnelProtocol.SelectedIndex == 1 ? "gool" : (_cbTunnelProtocol.SelectedIndex == 2 ? "psiphon" : "warp");
            string country = "AUTO";
            if (_cbPsiphonCountry.SelectedIndex == 1) country = "DE";
            else if (_cbPsiphonCountry.SelectedIndex == 2) country = "NL";
            else if (_cbPsiphonCountry.SelectedIndex == 3) country = "US";
            else if (_cbPsiphonCountry.SelectedIndex == 4) country = "GB";
            else if (_cbPsiphonCountry.SelectedIndex == 5) country = "FR";

            AppendLog("در حال راه‌اندازی هسته (" + _cbTunnelProtocol.Text + ") روی 127.0.0.1:8086 ...");
            string err;
            bool ok = FreeAccessService.StartWarpPlus(
                mode,
                country,
                _chkWarpScan.Checked,
                _chkAutoProxy.Checked,
                8086,
                delegate(string line) { SafeLog(line); },
                out err);

            if (!ok) AppendLog("✖ " + err);
            RefreshAdaptersAndState();
        }

        private Label MakeFieldLabel(string text)
        {
            return new Label
            {
                Text = text,
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                AutoSize = true,
                Padding = new Padding(4, 7, 6, 0)
            };
        }

        private void SafeLog(string text)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            this.BeginInvoke((MethodInvoker)delegate { AppendLog(text); });
        }

        private void AppendLog(string text)
        {
            if (_txtLog.Text.StartsWith("مدل مصرف خود را")) _txtLog.Clear();
            _txtLog.AppendText(string.Format("[{0:HH:mm:ss}] {1}{2}", DateTime.Now, text, Environment.NewLine));
            _txtLog.ScrollToCaret();
        }
    }
}
