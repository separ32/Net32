using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Net32.Services;

namespace Net32.UI.Panels
{
    public class MikroTikPanel : DoubleBufferedPanel
    {
        private TextBox _txtHost;
        private TextBox _txtPort;
        private TextBox _txtUser;
        private TextBox _txtPass;
        private TextBox _txtCustomCmd;
        private RichTextBox _txtOutput;

        public MikroTikPanel()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Theme.BgMain;
            this.Padding = new Padding(14);
            this.RightToLeft = RightToLeft.Yes;

            BuildUI();
        }

        private void BuildUI()
        {
            Panel helpBanner = Theme.CreateHelpBanner(
                "مدیریت و عیب‌یابی روترهای میکروتیک (RouterOS API پورت 8728)",
                "برای شبکه‌های حرفه‌ای دارای روتر MikroTik: روتر را خودکار پیدا کنید، لیست کلاینت‌های متصل (DHCP Leases)، اینترفیس‌ها و قوانین فایروال را مستقیم ببینید یا دستورات RouterOS API را اجرا کنید.");

            // Connection Card
            Panel connCard = Theme.CreateAccentCard(12, Theme.Indigo);
            connCard.Dock = DockStyle.Top;
            connCard.Height = 98;

            FlowLayoutPanel r1 = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 38,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent
            };

            _txtHost = Theme.CreateInput("192.168.88.1", 125); _txtHost.RightToLeft = RightToLeft.No;
            _txtPort = Theme.CreateInput("8728", 58); _txtPort.RightToLeft = RightToLeft.No;
            _txtUser = Theme.CreateInput("admin", 90); _txtUser.RightToLeft = RightToLeft.No;
            _txtPass = Theme.CreateInput("", 105); _txtPass.RightToLeft = RightToLeft.No; _txtPass.UseSystemPasswordChar = true;

            Button btnScan = Theme.CreateButton("📡 کشف روتر میکروتیک", Theme.Purple, 155, 32);
            btnScan.Click += delegate { ScanMikroTikAsync(); };

            Button btnWebFig = Theme.CreateButton("🌐 WebFig", Color.FromArgb(71, 85, 105), 85, 32);
            btnWebFig.Click += delegate
            {
                string ip = _txtHost.Text.Trim();
                if (!string.IsNullOrEmpty(ip)) Process.Start("http://" + ip);
            };

            r1.Controls.Add(MakeLbl("آی‌پی روتر:"));
            r1.Controls.Add(_txtHost);
            r1.Controls.Add(MakeLbl("پورت API:"));
            r1.Controls.Add(_txtPort);
            r1.Controls.Add(MakeLbl("نام کاربری:"));
            r1.Controls.Add(_txtUser);
            r1.Controls.Add(MakeLbl("رمز:"));
            r1.Controls.Add(_txtPass);
            r1.Controls.Add(btnScan);
            r1.Controls.Add(btnWebFig);

            // Quick RouterOS Actions Row
            FlowLayoutPanel r2 = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 40,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };

            r2.Controls.Add(MakeApiBtn("ℹ وضعیت سیستم", "/system/resource/print", Theme.Accent));
            r2.Controls.Add(MakeApiBtn("🔌 اینترفیس‌ها", "/interface/print", Theme.Accent));
            r2.Controls.Add(MakeApiBtn("🌐 آی‌پی‌ها", "/ip/address/print", Theme.Teal));
            r2.Controls.Add(MakeApiBtn("💻 کلاینت‌ها (DHCP)", "/ip/dhcp-server/lease/print", Theme.Success));
            r2.Controls.Add(MakeApiBtn("🛡 فایروال", "/ip/firewall/filter/print", Theme.Warning));
            r2.Controls.Add(MakeApiBtn("🔀 NAT", "/ip/firewall/nat/print", Theme.Indigo));

            connCard.Controls.Add(r2);
            connCard.Controls.Add(r1);

            // Custom API Command Bar
            Panel cmdBar = Theme.CreateCard(10);
            cmdBar.Dock = DockStyle.Bottom;
            cmdBar.Height = 54;

            Button btnRunCustom = Theme.CreateButton("▶ اجرای دستور API", Theme.Success, 135, 32);
            btnRunCustom.Dock = DockStyle.Left;
            btnRunCustom.Click += delegate { RunApiAsync(_txtCustomCmd.Text.Trim()); };

            Panel gap = new Panel { Dock = DockStyle.Left, Width = 8, BackColor = Color.Transparent };

            _txtCustomCmd = Theme.CreateInput("/ip/route/print", 400);
            _txtCustomCmd.Dock = DockStyle.Fill;
            _txtCustomCmd.RightToLeft = RightToLeft.No;
            _txtCustomCmd.Font = Theme.FontMono;
            _txtCustomCmd.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    RunApiAsync(_txtCustomCmd.Text.Trim());
                }
            };

            cmdBar.Controls.Add(_txtCustomCmd);
            cmdBar.Controls.Add(gap);
            cmdBar.Controls.Add(btnRunCustom);

            // Output Console
            Panel outCard = Theme.CreateCard(10);
            outCard.Dock = DockStyle.Fill;

            _txtOutput = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(8, 12, 22),
                ForeColor = Color.FromArgb(203, 213, 225),
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                Font = Theme.FontMono
            };
            _txtOutput.Text = "=== MikroTik RouterOS API Manager (v6.43+ / v7.x) ===\r\n" +
                              "نکته: برای اتصال مستقیم از طریق Net32، در Winbox سرویس api (پورت 8728) را فعال کنید:\r\n" +
                              "  /ip service enable api\r\n";

            outCard.Controls.Add(_txtOutput);

            this.Controls.Add(outCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 8 });
            this.Controls.Add(cmdBar);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            this.Controls.Add(connCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            this.Controls.Add(helpBanner);
        }

        private Label MakeLbl(string text)
        {
            return new Label
            {
                Text = text,
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                AutoSize = true,
                Padding = new Padding(3, 6, 3, 0)
            };
        }

        private Button MakeApiBtn(string title, string apiCmd, Color color)
        {
            Button b = Theme.CreateButton(title, color, 128, 30);
            b.Margin = new Padding(3);
            b.Font = Theme.FontSmall;
            b.Click += delegate
            {
                _txtCustomCmd.Text = apiCmd;
                RunApiAsync(apiCmd);
            };
            return b;
        }

        private void ScanMikroTikAsync()
        {
            Append("📡 در حال جستجوی روترهای میکروتیک روی Gateway و 192.168.88.1 ...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<string> found = MikroTikService.DetectPotentialMikroTikRouters();
                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        if (found.Count == 0)
                        {
                            Append("⚠ هیچ روتر میکروتیکی با پورت باز 8291 یا 8728 پیدا نشد. آی‌پی روتر را دستی وارد کنید.");
                        }
                        else
                        {
                            foreach (string f in found) Append("✔ پیدا شد: " + f);
                            string firstIp = found[0].Split(' ')[0];
                            _txtHost.Text = firstIp;
                        }
                    });
                }
            });
        }

        private void RunApiAsync(string apiCmd)
        {
            string host = _txtHost.Text.Trim();
            int port = 8728;
            int.TryParse(_txtPort.Text.Trim(), out port);
            string user = _txtUser.Text.Trim();
            string pass = _txtPass.Text;

            if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(apiCmd)) return;

            Append("> [MikroTik " + host + "] " + apiCmd);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string result = MikroTikService.RunApiCommand(host, port, user, pass, apiCmd);
                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate { Append(result); });
                }
            });
        }

        private void Append(string text)
        {
            _txtOutput.AppendText(string.Format("[{0:HH:mm:ss}] {1}{2}", DateTime.Now, text, Environment.NewLine));
            _txtOutput.ScrollToCaret();
        }
    }
}
