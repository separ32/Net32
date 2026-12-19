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
        private Button _btnRun;
        private Button _btnClear;

        public TerminalPanel()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Theme.BgMain;
            this.Padding = new Padding(16);
            this.RightToLeft = RightToLeft.Yes;

            BuildUI();

            // Load existing command history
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
                "ترمینال زنده داخلی Net32 (نمایش لحظه‌ای دستورات و تست مستقیم شبکه)",
                "تمام دستوراتی که Net32 در پس‌زمینه اجرا می‌کند اینجا زنده نمایش داده می‌شوند. همچنین می‌توانید مستقیماً دستوراتی مثل ping، ipconfig، tracert، arp و nbtstat را اینجا اجرا کنید.");

            // Quick Command Chips Bar
            Panel quickCard = Theme.CreateCard(10);
            quickCard.Dock = DockStyle.Top;
            quickCard.Height = 90;

            FlowLayoutPanel flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                WrapContents = true
            };

            flow.Controls.Add(MakeQuickCmd("ping 8.8.8.8", "ping 8.8.8.8", Theme.Success));
            flow.Controls.Add(MakeQuickCmd("ipconfig /all", "ipconfig /all", Theme.Accent));
            flow.Controls.Add(MakeQuickCmd("ipconfig /flushdns", "ipconfig /flushdns", Theme.Accent));
            flow.Controls.Add(MakeQuickCmd("nbtstat -n", "nbtstat -n", Theme.Purple));
            flow.Controls.Add(MakeQuickCmd("arp -a", "arp -a", Theme.Purple));
            flow.Controls.Add(MakeQuickCmd("net view", "net view", Theme.Warning));
            flow.Controls.Add(MakeQuickCmd("net share", "net share", Theme.Warning));
            flow.Controls.Add(MakeQuickCmd("netsh wlan show interfaces", "netsh wlan show interfaces", Theme.Indigo));

            quickCard.Controls.Add(flow);

            // Command Input Bar at bottom
            Panel inputBar = Theme.CreateCard(10);
            inputBar.Dock = DockStyle.Bottom;
            inputBar.Height = 56;

            _btnRun = Theme.CreateButton("▶ اجرا", Theme.Success, 90, 32);
            _btnRun.Dock = DockStyle.Left;
            _btnRun.Click += delegate(object s, EventArgs e) { RunUserCommand(); };

            Panel g1 = new Panel { Dock = DockStyle.Left, Width = 8, BackColor = Color.Transparent };

            _btnClear = Theme.CreateButton("پاک کردن", Color.FromArgb(71, 85, 105), 90, 32);
            _btnClear.Dock = DockStyle.Left;
            _btnClear.Click += delegate(object s, EventArgs e) { _console.Clear(); };

            Panel g2 = new Panel { Dock = DockStyle.Left, Width = 10, BackColor = Color.Transparent };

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
            inputBar.Controls.Add(g2);
            inputBar.Controls.Add(_btnClear);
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
            this.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 10 });
            this.Controls.Add(inputBar);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            this.Controls.Add(quickCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            this.Controls.Add(helpBanner);
        }

        private Button MakeQuickCmd(string label, string cmd, Color color)
        {
            Button btn = Theme.CreateButton(label, color, 150, 30);
            btn.Margin = new Padding(3);
            btn.Font = Theme.FontSmall;
            btn.Click += delegate(object s, EventArgs e)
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
