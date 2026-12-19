using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Net32.UI
{
    public static class Theme
    {
        public static readonly Color BgMain = Color.FromArgb(15, 23, 42);        // #0F172A
        public static readonly Color BgSidebar = Color.FromArgb(17, 24, 39);     // #111827
        public static readonly Color BgCard = Color.FromArgb(30, 41, 59);        // #1E293B
        public static readonly Color BgCardHover = Color.FromArgb(39, 53, 75);
        public static readonly Color BgInput = Color.FromArgb(15, 23, 42);
        public static readonly Color Border = Color.FromArgb(51, 65, 85);        // #334155

        public static readonly Color Accent = Color.FromArgb(14, 165, 233);      // #0EA5E9
        public static readonly Color AccentHover = Color.FromArgb(56, 189, 248); // #38BDF8
        public static readonly Color Success = Color.FromArgb(16, 185, 129);     // #10B981
        public static readonly Color Warning = Color.FromArgb(245, 158, 11);     // #F59E0B
        public static readonly Color Danger = Color.FromArgb(239, 68, 68);       // #EF4444
        public static readonly Color Purple = Color.FromArgb(139, 92, 246);      // #8B5CF6

        public static readonly Color TextPrimary = Color.FromArgb(248, 250, 252);
        public static readonly Color TextSecondary = Color.FromArgb(148, 163, 184);
        public static readonly Color HelpBg = Color.FromArgb(23, 37, 84);
        public static readonly Color HelpBorder = Color.FromArgb(30, 64, 175);

        public static readonly Font FontTitle = new Font("Tahoma", 14F, FontStyle.Bold);
        public static readonly Font FontSubtitle = new Font("Tahoma", 10.5F, FontStyle.Bold);
        public static readonly Font FontBody = new Font("Tahoma", 9.25F, FontStyle.Regular);
        public static readonly Font FontBodyBold = new Font("Tahoma", 9.25F, FontStyle.Bold);
        public static readonly Font FontSmall = new Font("Tahoma", 8.25F, FontStyle.Regular);
        public static readonly Font FontMono = new Font("Consolas", 9.5F, FontStyle.Regular);

        public static Button CreateButton(string text, Color bgColor, int width, int height)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Size = new Size(width, height);
            btn.BackColor = bgColor;
            btn.ForeColor = Color.White;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.Font = FontBodyBold;
            btn.Cursor = Cursors.Hand;
            btn.RightToLeft = RightToLeft.Yes;
            return btn;
        }

        public static Panel CreateCard(int padding)
        {
            DoubleBufferedPanel card = new DoubleBufferedPanel();
            card.BackColor = BgCard;
            card.Padding = new Padding(padding);
            card.RightToLeft = RightToLeft.Yes;
            card.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Border, 1))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
                }
            };
            return card;
        }

        public static Panel CreateHelpBanner(string title, string body)
        {
            DoubleBufferedPanel banner = new DoubleBufferedPanel();
            banner.BackColor = HelpBg;
            banner.Dock = DockStyle.Top;
            banner.Height = 64;
            banner.Padding = new Padding(14, 8, 14, 8);
            banner.RightToLeft = RightToLeft.Yes;
            banner.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(HelpBorder, 1))
                {
                    e.Graphics.DrawRectangle(p, 0, 0, banner.Width - 1, banner.Height - 1);
                }
                using (SolidBrush b = new SolidBrush(Accent))
                {
                    e.Graphics.FillRectangle(b, banner.Width - 4, 0, 4, banner.Height);
                }
            };

            Label lblTitle = new Label();
            lblTitle.Text = "راهنما: " + title;
            lblTitle.Font = FontBodyBold;
            lblTitle.ForeColor = AccentHover;
            lblTitle.Dock = DockStyle.Top;
            lblTitle.Height = 20;
            lblTitle.TextAlign = ContentAlignment.MiddleRight;
            lblTitle.RightToLeft = RightToLeft.Yes;

            Label lblBody = new Label();
            lblBody.Text = body;
            lblBody.Font = FontSmall;
            lblBody.ForeColor = TextPrimary;
            lblBody.Dock = DockStyle.Fill;
            lblBody.TextAlign = ContentAlignment.TopRight;
            lblBody.RightToLeft = RightToLeft.Yes;

            banner.Controls.Add(lblBody);
            banner.Controls.Add(lblTitle);
            return banner;
        }

        public static TextBox CreateInput(string placeholder, int width)
        {
            TextBox tb = new TextBox();
            tb.BackColor = BgInput;
            tb.ForeColor = TextPrimary;
            tb.BorderStyle = BorderStyle.FixedSingle;
            tb.Font = FontBody;
            tb.Width = width;
            tb.Text = placeholder;
            return tb;
        }

        public static ComboBox CreateCombo(int width)
        {
            ComboBox cb = new ComboBox();
            cb.BackColor = BgInput;
            cb.ForeColor = TextPrimary;
            cb.FlatStyle = FlatStyle.Flat;
            cb.DropDownStyle = ComboBoxStyle.DropDownList;
            cb.Font = FontBody;
            cb.Width = width;
            return cb;
        }

        public static void StyleDataGrid(DataGridView grid)
        {
            grid.BackgroundColor = BgMain;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.GridColor = Border;
            grid.EnableHeadersVisualStyles = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.MultiSelect = false;
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.RightToLeft = RightToLeft.Yes;

            grid.ColumnHeadersDefaultCellStyle.BackColor = BgSidebar;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = TextSecondary;
            grid.ColumnHeadersDefaultCellStyle.Font = FontBodyBold;
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(6);
            grid.ColumnHeadersHeight = 34;

            grid.DefaultCellStyle.BackColor = BgCard;
            grid.DefaultCellStyle.ForeColor = TextPrimary;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(30, 64, 175);
            grid.DefaultCellStyle.SelectionForeColor = Color.White;
            grid.DefaultCellStyle.Font = FontBody;
            grid.RowTemplate.Height = 32;
        }
    }

    public class DoubleBufferedPanel : Panel
    {
        public DoubleBufferedPanel()
        {
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }
    }
}
