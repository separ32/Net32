using System;
using System.Drawing;
using System.Windows.Forms;
using Net32.Models;
using Net32.Services;

namespace Net32.UI
{
    public class ScenarioWizardForm : Form
    {
        public ScenarioType SelectedScenario { get; private set; }
        public bool RunAutoFixNow { get; private set; }

        private ScenarioType _currentChoice;
        private Panel _cardsPanel;
        private CheckBox _chkAutoFix;
        private Button _btnStart;

        public ScenarioWizardForm(ScenarioType initialScenario)
        {
            _currentChoice = initialScenario == ScenarioType.None ? ScenarioType.FileSharingOnly : initialScenario;
            SelectedScenario = _currentChoice;

            this.Text = "ویزارد راه‌اندازی Net32 - انتخاب نقش این سیستم";
            this.Size = new Size(760, 620);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Theme.BgMain;
            this.ForeColor = Theme.TextPrimary;
            this.RightToLeft = RightToLeft.Yes;
            this.Icon = IconGenerator.CreateAppIcon();

            BuildUI();
        }

        private void BuildUI()
        {
            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 98;
            header.BackColor = Theme.BgSidebar;
            header.Padding = new Padding(20, 14, 20, 10);

            Label lblTitle = new Label();
            lblTitle.Text = "خوش آمدید به Net32 — نقش این کامپیوتر را انتخاب کنید";
            lblTitle.Font = Theme.FontTitle;
            lblTitle.ForeColor = Theme.TextPrimary;
            lblTitle.Dock = DockStyle.Top;
            lblTitle.Height = 32;
            lblTitle.TextAlign = ContentAlignment.MiddleRight;

            Label lblSub = new Label();
            lblSub.Text = string.Format("سیستم فعلی: {0}  |  آی‌پی: {1}  |  این انتخاب در هر زمان از صفحه اصلی قابل تغییر است.",
                SystemInfoService.GetOsFriendlyName(), SystemInfoService.GetPrimaryLocalIp());
            lblSub.Font = Theme.FontSmall;
            lblSub.ForeColor = Theme.TextSecondary;
            lblSub.Dock = DockStyle.Fill;
            lblSub.TextAlign = ContentAlignment.MiddleRight;

            header.Controls.Add(lblSub);
            header.Controls.Add(lblTitle);

            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = 68;
            footer.BackColor = Theme.BgSidebar;
            footer.Padding = new Padding(20, 14, 20, 14);

            _btnStart = Theme.CreateButton("شروع و ورود به برنامه  ◀", Theme.Accent, 210, 38);
            _btnStart.Dock = DockStyle.Left;
            _btnStart.Click += delegate(object s, EventArgs e)
            {
                SelectedScenario = _currentChoice;
                RunAutoFixNow = _chkAutoFix.Checked;
                this.DialogResult = DialogResult.OK;
                this.Close();
            };

            _chkAutoFix = new CheckBox();
            _chkAutoFix.Text = "پورت‌های ارتباطی Net32 و پینگ در فایروال به صورت خودکار باز شوند (پیشنهادی)";
            _chkAutoFix.Checked = true;
            _chkAutoFix.ForeColor = Theme.TextPrimary;
            _chkAutoFix.Font = Theme.FontBody;
            _chkAutoFix.Dock = DockStyle.Right;
            _chkAutoFix.Width = 480;
            _chkAutoFix.CheckAlign = ContentAlignment.MiddleRight;
            _chkAutoFix.TextAlign = ContentAlignment.MiddleRight;

            footer.Controls.Add(_btnStart);
            footer.Controls.Add(_chkAutoFix);

            _cardsPanel = new Panel();
            _cardsPanel.Dock = DockStyle.Fill;
            _cardsPanel.Padding = new Padding(20, 14, 20, 14);
            _cardsPanel.AutoScroll = true;

            AddScenarioCard(
                ScenarioType.Server,
                "1. سرور (Server — اشتراک‌گذار اینترنت و فایل)",
                "این سیستم اینترنت دارد (وای‌فای، مودم یا هات‌اسپات) و می‌خواهید اینترنت یا پوشه‌های آن را با سیستم‌های دیگر به اشتراک بگذارید.",
                Theme.Accent);

            AddScenarioCard(
                ScenarioType.Client,
                "2. کلاینت (Client — دریافت‌کننده اینترنت و فایل)",
                "این سیستم قرار است به سیستم سرور وصل شود تا اینترنت دریافت کند یا به پوشه‌های اشتراکی سرور دسترسی داشته باشد.",
                Theme.Success);

            AddScenarioCard(
                ScenarioType.FileSharingOnly,
                "3. اشتراک‌گذاری فایل در شبکه محلی (File Sharing Only)",
                "هر دو سیستم به یک مودم یا سوئیچ وصل هستند و فقط می‌خواهید بدون خطا بین آن‌ها فایل جابه‌جا کنید یا پوشه به اشتراک بگذارید.",
                Theme.Purple);

            AddScenarioCard(
                ScenarioType.DirectCable,
                "4. اتصال مستقیم دو کامپیوتر با کابل لن (بدون مودم)",
                "کابل شبکه مستقیماً بین دو سیستم وصل شده است. Net32 تنظیمات آی‌پی ثابت جفت‌شونده (192.168.137.1 و .2) را برایتان انجام می‌دهد.",
                Theme.Warning);

            AddScenarioCard(
                ScenarioType.DiagnosticsOnly,
                "5. فقط عیب‌یابی و رفع مشکل شبکه (مخصوص ویندوز 7 با 10/11)",
                "فقط می‌خواهید خطاهای دسترسی، پینگ، SMBv2، Guest Auth، سرویس‌ها و فایروال بین ویندوز 7 و ویندوز 10/11 را برطرف کنید.",
                Color.FromArgb(236, 72, 153));

            this.Controls.Add(_cardsPanel);
            this.Controls.Add(header);
            this.Controls.Add(footer);

            RefreshCardSelection();
        }

        private void AddScenarioCard(ScenarioType type, string title, string desc, Color badgeColor)
        {
            Panel wrapper = new Panel();
            wrapper.Dock = DockStyle.Top;
            wrapper.Height = 84;
            wrapper.Padding = new Padding(0, 0, 0, 10);

            DoubleBufferedPanel card = new DoubleBufferedPanel();
            card.Dock = DockStyle.Fill;
            card.BackColor = Theme.BgCard;
            card.Cursor = Cursors.Hand;
            card.Tag = type;
            card.Padding = new Padding(14, 10, 18, 10);

            card.Paint += delegate(object s, PaintEventArgs e)
            {
                bool selected = ((ScenarioType)card.Tag) == _currentChoice;
                Color borderColor = selected ? badgeColor : Theme.Border;
                int borderWidth = selected ? 2 : 1;
                using (Pen pen = new Pen(borderColor, borderWidth))
                {
                    e.Graphics.DrawRectangle(pen, 1, 1, card.Width - 3, card.Height - 3);
                }
                using (SolidBrush bar = new SolidBrush(badgeColor))
                {
                    e.Graphics.FillRectangle(bar, card.Width - 6, 0, 6, card.Height);
                }
            };

            Label lblTitle = new Label();
            lblTitle.Text = title;
            lblTitle.Font = Theme.FontSubtitle;
            lblTitle.ForeColor = Theme.TextPrimary;
            lblTitle.Dock = DockStyle.Top;
            lblTitle.Height = 24;
            lblTitle.TextAlign = ContentAlignment.MiddleRight;
            lblTitle.Cursor = Cursors.Hand;

            Label lblDesc = new Label();
            lblDesc.Text = desc;
            lblDesc.Font = Theme.FontSmall;
            lblDesc.ForeColor = Theme.TextSecondary;
            lblDesc.Dock = DockStyle.Fill;
            lblDesc.TextAlign = ContentAlignment.TopRight;
            lblDesc.Cursor = Cursors.Hand;

            EventHandler selectHandler = delegate(object s, EventArgs e)
            {
                _currentChoice = type;
                RefreshCardSelection();
            };

            card.Click += selectHandler;
            lblTitle.Click += selectHandler;
            lblDesc.Click += selectHandler;

            card.Controls.Add(lblDesc);
            card.Controls.Add(lblTitle);
            wrapper.Controls.Add(card);

            _cardsPanel.Controls.Add(wrapper);
            _cardsPanel.Controls.SetChildIndex(wrapper, 0);
        }

        private void RefreshCardSelection()
        {
            foreach (Control wrapper in _cardsPanel.Controls)
            {
                foreach (Control c in wrapper.Controls)
                {
                    if (c.Tag is ScenarioType)
                    {
                        bool sel = ((ScenarioType)c.Tag) == _currentChoice;
                        c.BackColor = sel ? Color.FromArgb(30, 50, 80) : Theme.BgCard;
                        c.Invalidate();
                    }
                }
            }
        }
    }
}
