using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Net32.Services;

namespace Net32.UI.Panels
{
    public class TerminalPanel : DoubleBufferedPanel
    {
        private RichTextBox _console;
        private TextBox _txtCmd;
        private Label _lblCmdHelp;
        private Button _btnRun;
        private Button _btnClear;
        private Button _btnCopy;

        public TerminalPanel()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Theme.BgMain;
            this.Padding = new Padding(14);
            this.RightToLeft = RightToLeft.Yes;

            BuildUI();

            List<string> history = CommandRunner.GetHistorySnapshot();
            foreach (string line in history)
            {
                AppendLineSafe(line);
            }

            CommandRunner.LiveOutputReceived += OnLiveOutput;
        }

        private void BuildUI()
        {
            Panel helpBanner = Theme.CreateHelpBanner(
                "ترمینال زنده داخلی Net32 با توضیحات فارسی هر دستور",
                "تمام کارهایی که Net32 انجام می‌دهد به صورت زنده اینجا نمایش داده می‌شوند. ماوس را روی هر دستور آماده ببرید تا کاربرد آن را ببینید، یا دستور دلخواه خود را تایپ کنید.");

            // Quick Command Chips Card + Hover Explanation
            Panel quickCard = Theme.CreateCard(10);
            quickCard.Dock = DockStyle.Top;
            quickCard.Height = 118;

            FlowLayoutPanel flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 72,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                WrapContents = true
            };

            flow.Controls.Add(MakeQuickCmd("پینگ اینترنت (8.8.8.8)", "ping 8.8.8.8", Theme.Success,
                "بررسی اتصال اینترنت و میزان تأخیر (Latency) با سرور گوگل."));
            flow.Controls.Add(MakeQuickCmd("مشخصات آی‌پی (ipconfig)", "ipconfig /all", Theme.Accent,
                "نمایش کامل آی‌پی، Subnet، Gateway، DNS، آدرس MAC و وضعیت DHCP تمام کارت‌های شبکه."));
            flow.Controls.Add(MakeQuickCmd("پاک‌سازی DNS", "ipconfig /flushdns", Theme.Accent,
                "پاک‌سازی حافظه کش DNS ویندوز برای رفع خطاهای بازنشدن آدرس‌ها."));
            flow.Controls.Add(MakeQuickCmd("ردیابی مسیر (tracert)", "tracert -d -h 10 8.8.8.8", Theme.Teal,
                "مسیر عبور بسته‌های شبکه از مودم تا اینترنت را گام‌به‌گام نشان می‌دهد تا نقطه قطعی مشخص شود."));
            flow.Controls.Add(MakeQuickCmd("نام‌های شبکه (nbtstat)", "nbtstat -n", Theme.Purple,
                "نمایش جدول نام‌های NetBIOS و Workgroup سیستم در شبکه محلی."));
            flow.Controls.Add(MakeQuickCmd("دستگاه‌های متصل (arp -a)", "arp -a", Theme.Indigo,
                "لیست تمام آی‌پی‌ها و مک‌آدرس‌هایی که اخیراً با سیستم شما ارتباط داشته‌اند."));
            flow.Controls.Add(MakeQuickCmd("سیستم‌های شبکه (net view)", "net view", Theme.Warning,
                "لیست کامپیوترهای قابل مشاهده در شبکه محلی (Workgroup) را نمایش می‌دهد."));
            flow.Controls.Add(MakeQuickCmd("پوشه‌های اشتراکی", "net share", Theme.Warning,
                "لیست تمام پوشه‌هایی که روی این سیستم به اشتراک گذاشته شده‌اند."));
            flow.Controls.Add(MakeQuickCmd("وضعیت وای‌فای", "netsh wlan show interfaces", Theme.Purple,
                "قدرت سیگنال، سرعت لینک، کانال و مشخصات دقیق کارت شبکه وایرلس را نشان می‌دهد."));
            flow.Controls.Add(MakeQuickCmd("پورت‌های باز (netstat)", "netstat -an -p TCP", Color.FromArgb(71, 85, 105),
                "تمام پورت‌های باز و اتصال‌های فعال شبکه روی سیستم را نمایش می‌دهد."));

            _lblCmdHelp = new Label
            {
                Text = "💡 توضیح دستور: ماوس را روی هر دکمه ببرید تا کاربرد آن نمایش داده شود.",
                Font = Theme.FontSmall,
                ForeColor = Theme.AccentHover,
                BackColor = Color.Transparent,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight
            };

            quickCard.Controls.Add(_lblCmdHelp);
            quickCard.Controls.Add(flow);

            // Command Input Bar at bottom
            Panel inputBar = Theme.CreateCard(10);
            inputBar.Dock = DockStyle.Bottom;
            inputBar.Height = 56;

            _btnRun = Theme.CreateButton("▶ اجرا", Theme.Success, 86, 32);
            _btnRun.Dock = DockStyle.Left;
            _btnRun.Click += delegate { RunUserCommand(); };

            Panel g1 = new Panel { Dock = DockStyle.Left, Width = 6, BackColor = Color.Transparent };

            _btnCopy = Theme.CreateButton("📋 کپی", Theme.Accent, 78, 32);
            _btnCopy.Dock = DockStyle.Left;
            _btnCopy.Click += delegate
            {
                if (!string.IsNullOrEmpty(_console.Text))
                {
                    Clipboard.SetText(_console.Text);
                    _lblCmdHelp.Text = "✔ کل خروجی ترمینال در کلیپ‌بورد کپی شد.";
                }
            };

            Panel g2 = new Panel { Dock = DockStyle.Left, Width = 6, BackColor = Color.Transparent };

            _btnClear = Theme.CreateButton("پاک کردن", Color.FromArgb(71, 85, 105), 82, 32);
            _btnClear.Dock = DockStyle.Left;
            _btnClear.Click += delegate { _console.Clear(); };

            Panel g3 = new Panel { Dock = DockStyle.Left, Width = 8, BackColor = Color.Transparent };

            _txtCmd = Theme.CreateInput("ping 192.168.1.1", 400);
            _txtCmd.Dock = DockStyle.Fill;
            _txtCmd.RightToLeft = RightToLeft.No;
            _txtCmd.Font = Theme.FontMono;
            _txtCmd.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    RunUserCommand();
                }
            };

            inputBar.Controls.Add(_txtCmd);
            inputBar.Controls.Add(g3);
            inputBar.Controls.Add(_btnClear);
            inputBar.Controls.Add(g2);
            inputBar.Controls.Add(_btnCopy);
            inputBar.Controls.Add(g1);
            inputBar.Controls.Add(_btnRun);

            // Dark Console Output Card
            Panel consoleCard = Theme.CreateAccentCard(10, Theme.Success);
            consoleCard.Dock = DockStyle.Fill;

            _console = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(8, 12, 22),
                ForeColor = Color.FromArgb(134, 239, 172),
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                Font = Theme.FontMono,
                RightToLeft = RightToLeft.No
            };
            _console.AppendText("=== Net32 Live Network Terminal v" + AppInfo.Version + " ===\r\n");

            consoleCard.Controls.Add(_console);

            this.Controls.Add(consoleCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 8 });
            this.Controls.Add(inputBar);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            this.Controls.Add(quickCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            this.Controls.Add(helpBanner);
        }

        private Button MakeQuickCmd(string label, string cmd, Color color, string description)
        {
            Button btn = Theme.CreateButton(label, color, 152, 30);
            btn.Margin = new Padding(3);
            btn.Font = Theme.FontSmall;
            btn.MouseEnter += delegate
            {
                _lblCmdHelp.Text = string.Format("💡 [{0}] — {1}", cmd, description);
            };
            btn.Click += delegate
            {
                _txtCmd.Text = cmd;
                RunUserCommand();
            };
            return btn;
        }

        private void RunUserCommand()
        {
            string cmd = _txtCmd.Text.Trim();
            if (string.IsNullOrEmpty(cmd)) return;

            _btnRun.Enabled = false;
            ThreadPool.QueueUserWorkItem(delegate
            {
                CommandRunner.RunCmd(cmd);
                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        _btnRun.Enabled = true;
                        _txtCmd.Focus();
                    });
                }
            });
        }

        private void OnLiveOutput(string line)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            try
            {
                this.BeginInvoke((MethodInvoker)delegate { AppendLineSafe(line); });
            }
            catch
            {
            }
        }

        private void AppendLineSafe(string line)
        {
            if (_console.IsDisposed) return;

            Color c = Color.FromArgb(203, 213, 225);
            if (line.Contains("> ")) c = Theme.AccentHover;
            else if (line.Contains("[ERR]") || line.Contains("[EXCEPTION]") || line.Contains("[TIMEOUT]")) c = Theme.Danger;
            else if (line.Contains("✔")) c = Theme.Success;

            _console.SelectionStart = _console.TextLength;
            _console.SelectionLength = 0;
            _console.SelectionColor = c;
            _console.AppendText(line + Environment.NewLine);
            _console.ScrollToCaret();
        }
    }
}
