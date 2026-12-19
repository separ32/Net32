using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Net32.Models;
using Net32.Services;

namespace Net32.UI.Panels
{
    public class IpAndIcsPanel : DoubleBufferedPanel
    {
        private DataGridView _adapterGrid;
        private ComboBox _cbTargetAdapter;
        private TextBox _txtIp;
        private TextBox _txtMask;
        private TextBox _txtGateway;
        private TextBox _txtDns1;
        private TextBox _txtDns2;

        private ComboBox _cbIcsInternet;
        private ComboBox _cbIcsLan;
        private TextBox _txtHotspotSsid;
        private TextBox _txtHotspotPass;

        public IpAndIcsPanel()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Theme.BgMain;
            this.Padding = new Padding(16);
            this.AutoScroll = true;
            this.RightToLeft = RightToLeft.Yes;

            BuildUI();
            RefreshAdapters();
        }

        private void BuildUI()
        {
            Panel helpBanner = Theme.CreateHelpBanner(
                "تنظیم آی‌پی ثابت / خودکار و اشتراک‌گذاری اینترنت (ICS)",
                "برای اتصال مستقیم دو کامپیوتر با کابل لن یا اشتراک اینترنت: روی سرور آی‌پی 192.168.137.1 و روی کلاینت آی‌پی 192.168.137.2 با Gateway=192.168.137.1 و DNS=8.8.8.8 تنظیم کنید.");

            // Adapters Grid Card
            Panel gridCard = Theme.CreateCard(10);
            gridCard.Dock = DockStyle.Top;
            gridCard.Height = 175;

            Panel gridHeader = new Panel { Dock = DockStyle.Top, Height = 34 };
            Label lblGrid = new Label
            {
                Text = "کارت‌های شبکه سیستم",
                Font = Theme.FontSubtitle,
                ForeColor = Theme.TextPrimary,
                Dock = DockStyle.Right,
                Width = 220,
                TextAlign = ContentAlignment.MiddleRight
            };
            Button btnRefresh = Theme.CreateButton("🔄 بروزرسانی لیست", Color.FromArgb(71, 85, 105), 140, 28);
            btnRefresh.Dock = DockStyle.Left;
            btnRefresh.Click += delegate(object s, EventArgs e) { RefreshAdapters(); };

            gridHeader.Controls.Add(btnRefresh);
            gridHeader.Controls.Add(lblGrid);

            _adapterGrid = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleDataGrid(_adapterGrid);
            _adapterGrid.Columns.Add("Name", "نام کارت");
            _adapterGrid.Columns.Add("Type", "نوع");
            _adapterGrid.Columns.Add("Status", "وضعیت");
            _adapterGrid.Columns.Add("IP", "آی‌پی");
            _adapterGrid.Columns.Add("Gateway", "Gateway");
            _adapterGrid.Columns.Add("DNS", "DNS");
            _adapterGrid.Columns.Add("DHCP", "حالت");

            _adapterGrid.CellClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex >= 0 && _adapterGrid.Rows[e.RowIndex].Cells[0].Value != null)
                {
                    string name = _adapterGrid.Rows[e.RowIndex].Cells[0].Value.ToString();
                    _cbTargetAdapter.SelectedItem = name;
                }
            };

            gridCard.Controls.Add(_adapterGrid);
            gridCard.Controls.Add(gridHeader);

            // IP Configuration Card
            Panel ipCard = Theme.CreateCard(14);
            ipCard.Dock = DockStyle.Top;
            ipCard.Height = 195;

            Label lblIpTitle = new Label
            {
                Text = "تنظیم آی‌پی کارت شبکه (پریست‌های سریع یا دستی)",
                Font = Theme.FontSubtitle,
                ForeColor = Theme.AccentHover,
                Dock = DockStyle.Top,
                Height = 26,
                TextAlign = ContentAlignment.MiddleRight
            };

            FlowLayoutPanel presetBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 40,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 4, 0, 0)
            };

            Button btnPresetServer = Theme.CreateButton("پریست سرور (192.168.137.1)", Theme.Accent, 185, 30);
            btnPresetServer.Click += delegate(object s, EventArgs e)
            {
                _txtIp.Text = "192.168.137.1";
                _txtMask.Text = "255.255.255.0";
                _txtGateway.Text = "";
                _txtDns1.Text = "8.8.8.8";
                _txtDns2.Text = "1.1.1.1";
            };

            Button btnPresetClient = Theme.CreateButton("پریست کلاینت (192.168.137.2)", Theme.Success, 195, 30);
            btnPresetClient.Click += delegate(object s, EventArgs e)
            {
                _txtIp.Text = "192.168.137.2";
                _txtMask.Text = "255.255.255.0";
                _txtGateway.Text = "192.168.137.1";
                _txtDns1.Text = "8.8.8.8";
                _txtDns2.Text = "1.1.1.1";
            };

            Button btnDhcp = Theme.CreateButton("بازگشت به حالت خودکار (DHCP)", Color.FromArgb(71, 85, 105), 195, 30);
            btnDhcp.Click += delegate(object s, EventArgs e) { ApplyDhcp(); };

            presetBar.Controls.Add(btnPresetServer);
            presetBar.Controls.Add(btnPresetClient);
            presetBar.Controls.Add(btnDhcp);

            TableLayoutPanel formGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 6,
                RowCount = 3,
                RightToLeft = RightToLeft.Yes
            };
            formGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            formGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33F));
            formGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            formGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33F));
            formGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            formGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34F));

            _cbTargetAdapter = Theme.CreateCombo(180);
            _txtIp = Theme.CreateInput("192.168.137.1", 130); _txtIp.RightToLeft = RightToLeft.No;
            _txtMask = Theme.CreateInput("255.255.255.0", 130); _txtMask.RightToLeft = RightToLeft.No;
            _txtGateway = Theme.CreateInput("", 130); _txtGateway.RightToLeft = RightToLeft.No;
            _txtDns1 = Theme.CreateInput("8.8.8.8", 130); _txtDns1.RightToLeft = RightToLeft.No;
            _txtDns2 = Theme.CreateInput("1.1.1.1", 130); _txtDns2.RightToLeft = RightToLeft.No;

            formGrid.Controls.Add(MakeFieldLabel("کارت شبکه:"), 0, 0);
            formGrid.Controls.Add(_cbTargetAdapter, 1, 0);
            formGrid.Controls.Add(MakeFieldLabel("آی‌پی (IP):"), 2, 0);
            formGrid.Controls.Add(_txtIp, 3, 0);
            formGrid.Controls.Add(MakeFieldLabel("Subnet Mask:"), 4, 0);
            formGrid.Controls.Add(_txtMask, 5, 0);

            formGrid.Controls.Add(MakeFieldLabel("Gateway:"), 0, 1);
            formGrid.Controls.Add(_txtGateway, 1, 1);
            formGrid.Controls.Add(MakeFieldLabel("DNS اول:"), 2, 1);
            formGrid.Controls.Add(_txtDns1, 3, 1);
            formGrid.Controls.Add(MakeFieldLabel("DNS دوم:"), 4, 1);
            formGrid.Controls.Add(_txtDns2, 5, 1);

            Button btnApplyIp = Theme.CreateButton("✔ اعمال آی‌پی ثابت", Theme.Accent, 165, 32);
            btnApplyIp.Click += delegate(object s, EventArgs e) { ApplyStaticIp(); };
            formGrid.Controls.Add(btnApplyIp, 0, 2);
            formGrid.SetColumnSpan(btnApplyIp, 2);

            ipCard.Controls.Add(formGrid);
            ipCard.Controls.Add(presetBar);
            ipCard.Controls.Add(lblIpTitle);

            // ICS Card
            Panel icsCard = Theme.CreateCard(14);
            icsCard.Dock = DockStyle.Top;
            icsCard.Height = 145;

            Label lblIcsTitle = new Label
            {
                Text = "ویزارد اشتراک‌گذاری اینترنت ویندوز (ICS - ویژه سیستم سرور)",
                Font = Theme.FontSubtitle,
                ForeColor = Theme.Purple,
                Dock = DockStyle.Top,
                Height = 26,
                TextAlign = ContentAlignment.MiddleRight
            };

            FlowLayoutPanel icsRow1 = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 42,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 6, 0, 0)
            };

            _cbIcsInternet = Theme.CreateCombo(200);
            _cbIcsLan = Theme.CreateCombo(200);

            icsRow1.Controls.Add(MakeFieldLabel("کارت دارای اینترنت (مثلاً Wi-Fi):"));
            icsRow1.Controls.Add(_cbIcsInternet);
            icsRow1.Controls.Add(MakeFieldLabel("کارت متصل به سیستم دیگر (مثلاً Ethernet):"));
            icsRow1.Controls.Add(_cbIcsLan);

            FlowLayoutPanel icsRow2 = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 44,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 6, 0, 0)
            };

            Button btnEnableIcs = Theme.CreateButton("🌐 فعال‌سازی اشتراک اینترنت (ICS)", Theme.Purple, 225, 34);
            btnEnableIcs.Click += delegate(object s, EventArgs e) { ApplyIcs(); };

            Button btnDisableIcs = Theme.CreateButton("غیرفعال‌سازی ICS", Theme.Danger, 145, 34);
            btnDisableIcs.Click += delegate(object s, EventArgs e)
            {
                string msg;
                bool ok = NetworkConfigService.DisableAllIcs(out msg);
                MessageBox.Show(msg, ok ? "انجام شد" : "خطا", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                RefreshAdapters();
            };

            icsRow2.Controls.Add(btnEnableIcs);
            icsRow2.Controls.Add(btnDisableIcs);

            icsCard.Controls.Add(icsRow2);
            icsCard.Controls.Add(icsRow1);
            icsCard.Controls.Add(lblIcsTitle);

            // Wireless Hotspot Card (LAN+Wi-Fi & Wi-Fi+Wi-Fi)
            Panel wifiCard = Theme.CreateAccentCard(14, Theme.Indigo);
            wifiCard.Dock = DockStyle.Top;
            wifiCard.Height = 135;

            Label lblWifiTitle = new Label
            {
                Text = "هات‌اسپات وایرلس (مخصوص ترکیب لن + وایرلس و وایرلس + وایرلس)",
                Font = Theme.FontSubtitle,
                ForeColor = Theme.AccentHover,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 26,
                TextAlign = ContentAlignment.MiddleRight
            };

            FlowLayoutPanel wifiRow1 = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 38,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };

            _txtHotspotSsid = Theme.CreateInput("Net32_Hotspot", 160); _txtHotspotSsid.RightToLeft = RightToLeft.No;
            _txtHotspotPass = Theme.CreateInput("Net32Pass123", 150); _txtHotspotPass.RightToLeft = RightToLeft.No;

            wifiRow1.Controls.Add(MakeFieldLabel("نام وای‌فای (SSID):"));
            wifiRow1.Controls.Add(_txtHotspotSsid);
            wifiRow1.Controls.Add(MakeFieldLabel("رمز عبور (حداقل 8 کاراکتر):"));
            wifiRow1.Controls.Add(_txtHotspotPass);

            FlowLayoutPanel wifiRow2 = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 42,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 6, 0, 0)
            };

            Button btnStartHotspot = Theme.CreateButton("📶 روشن کردن هات‌اسپات (Win 7/8/10)", Theme.Success, 235, 32);
            btnStartHotspot.Click += delegate(object s, EventArgs e)
            {
                string msg;
                bool ok = NetworkConfigService.StartWifiHostedNetwork(_txtHotspotSsid.Text.Trim(), _txtHotspotPass.Text, out msg);
                MessageBox.Show(msg, ok ? "هات‌اسپات روشن شد" : "راهنمای هات‌اسپات", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                RefreshAdapters();
            };

            Button btnStopHotspot = Theme.CreateButton("خاموش کردن هات‌اسپات", Theme.Danger, 155, 32);
            btnStopHotspot.Click += delegate(object s, EventArgs e)
            {
                string msg;
                NetworkConfigService.StopWifiHostedNetwork(out msg);
                MessageBox.Show(msg, "هات‌اسپات", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            Button btnWinHotspot = Theme.CreateButton("⚙ Mobile Hotspot ویندوز 10/11", Theme.Indigo, 200, 32);
            btnWinHotspot.Click += delegate(object s, EventArgs e) { NetworkConfigService.OpenWindowsHotspotSettings(); };

            wifiRow2.Controls.Add(btnStartHotspot);
            wifiRow2.Controls.Add(btnStopHotspot);
            wifiRow2.Controls.Add(btnWinHotspot);

            wifiCard.Controls.Add(wifiRow2);
            wifiCard.Controls.Add(wifiRow1);
            wifiCard.Controls.Add(lblWifiTitle);

            this.Controls.Add(wifiCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            this.Controls.Add(icsCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            this.Controls.Add(ipCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            this.Controls.Add(gridCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            this.Controls.Add(helpBanner);
        }

        private Label MakeFieldLabel(string text)
        {
            return new Label
            {
                Text = text,
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                AutoSize = true,
                Padding = new Padding(4, 6, 4, 0),
                RightToLeft = RightToLeft.Yes
            };
        }

        public void RefreshAdapters()
        {
            List<AdapterInfo> adapters = NetworkConfigService.GetNetworkAdapters();
            _adapterGrid.Rows.Clear();
            _cbTargetAdapter.Items.Clear();
            _cbIcsInternet.Items.Clear();
            _cbIcsLan.Items.Clear();

            foreach (AdapterInfo a in adapters)
            {
                _adapterGrid.Rows.Add(
                    a.Name,
                    a.IsWireless ? "📶 وایرلس" : "🔌 لن",
                    a.Status,
                    string.IsNullOrEmpty(a.IpAddress) ? "-" : a.IpAddress,
                    string.IsNullOrEmpty(a.Gateway) ? "-" : a.Gateway,
                    string.IsNullOrEmpty(a.DnsServers) ? "-" : a.DnsServers,
                    a.DhcpEnabled ? "DHCP (خودکار)" : "Static (ثابت)");

                _cbTargetAdapter.Items.Add(a.Name);
                _cbIcsInternet.Items.Add(a.Name);
                _cbIcsLan.Items.Add(a.Name);
            }

            if (_cbTargetAdapter.Items.Count > 0) _cbTargetAdapter.SelectedIndex = 0;

            // Smart auto-selection for ICS: Internet adapter = active adapter with Gateway (prefer Wi-Fi), LAN target = other adapter
            int bestInetIdx = 0;
            int bestLanIdx = adapters.Count > 1 ? 1 : 0;
            for (int i = 0; i < adapters.Count; i++)
            {
                if (adapters[i].Status == "متصل" && !string.IsNullOrEmpty(adapters[i].Gateway))
                {
                    bestInetIdx = i;
                    break;
                }
            }
            for (int i = 0; i < adapters.Count; i++)
            {
                if (i != bestInetIdx && !adapters[i].IsWireless)
                {
                    bestLanIdx = i;
                    break;
                }
            }

            if (_cbIcsInternet.Items.Count > bestInetIdx) _cbIcsInternet.SelectedIndex = bestInetIdx;
            if (_cbIcsLan.Items.Count > bestLanIdx) _cbIcsLan.SelectedIndex = bestLanIdx;
        }

        private void ApplyStaticIp()
        {
            if (_cbTargetAdapter.SelectedItem == null) return;
            string adapter = _cbTargetAdapter.SelectedItem.ToString();
            string ip = _txtIp.Text.Trim();
            string mask = _txtMask.Text.Trim();
            string gw = _txtGateway.Text.Trim();
            string dns1 = _txtDns1.Text.Trim();
            string dns2 = _txtDns2.Text.Trim();

            if (string.IsNullOrEmpty(ip) || string.IsNullOrEmpty(mask))
            {
                MessageBox.Show("آی‌پی و Subnet Mask الزامی هستند.", "توجه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                CommandResult res = NetworkConfigService.SetStaticIp(adapter, ip, mask, gw, dns1, dns2);
                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        if (res.Success)
                            MessageBox.Show("تنظیمات آی‌پی ثابت با موفقیت روی «" + adapter + "» اعمال شد.", "موفق", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        else
                            MessageBox.Show("خطا در تنظیم آی‌پی:\n" + res.StdOut + "\n" + res.StdErr, "خطا", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        RefreshAdapters();
                    });
                }
            });
        }

        private void ApplyDhcp()
        {
            if (_cbTargetAdapter.SelectedItem == null) return;
            string adapter = _cbTargetAdapter.SelectedItem.ToString();
            CommandResult res = NetworkConfigService.SetDhcp(adapter);
            MessageBox.Show(res.Success ? "کارت شبکه روی حالت خودکار (DHCP) قرار گرفت." : "خطا: " + res.StdErr, "DHCP", MessageBoxButtons.OK, MessageBoxIcon.Information);
            RefreshAdapters();
        }

        private void ApplyIcs()
        {
            if (_cbIcsInternet.SelectedItem == null || _cbIcsLan.SelectedItem == null) return;
            string inet = _cbIcsInternet.SelectedItem.ToString();
            string lan = _cbIcsLan.SelectedItem.ToString();

            string msg;
            bool ok = NetworkConfigService.EnableIcs(inet, lan, out msg);
            MessageBox.Show(msg, ok ? "اشتراک اینترنت فعال شد" : "خطا در ICS", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            RefreshAdapters();
        }
    }
}
