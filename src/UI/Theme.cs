using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Net32.UI
{
    public static class Theme
    {
        public static readonly Color BgMain = Color.FromArgb(11, 17, 32);         // Deep midnight slate
        public static readonly Color BgSidebar = Color.FromArgb(15, 23, 42);      // Slate 900
        public static readonly Color BgCard = Color.FromArgb(24, 34, 54);         // Elevated slate card
        public static readonly Color BgCardHover = Color.FromArgb(32, 46, 72);
        public static readonly Color BgInput = Color.FromArgb(13, 20, 36);
        public static readonly Color Border = Color.FromArgb(47, 63, 92);

        public static readonly Color Accent = Color.FromArgb(14, 165, 233);       // Sky 500
        public static readonly Color AccentHover = Color.FromArgb(56, 189, 248);  // Sky 400
        public static readonly Color Indigo = Color.FromArgb(99, 102, 241);       // Indigo 500
        public static readonly Color Success = Color.FromArgb(16, 185, 129);      // Emerald 500
        public static readonly Color Warning = Color.FromArgb(245, 158, 11);      // Amber 500
        public static readonly Color Danger = Color.FromArgb(239, 68, 68);        // Red 500
        public static readonly Color Purple = Color.FromArgb(139, 92, 246);       // Violet 500

        public static readonly Color TextPrimary = Color.FromArgb(248, 250, 252);
        public static readonly Color TextSecondary = Color.FromArgb(148, 163, 184);
        public static readonly Color HelpBg = Color.FromArgb(19, 34, 68);
        public static readonly Color HelpBorder = Color.FromArgb(37, 99, 235);

        public static readonly Font FontTitle = new Font("Tahoma", 13.5F, FontStyle.Bold);
        public static readonly Font FontSubtitle = new Font("Tahoma", 10F, FontStyle.Bold);
        public static readonly Font FontBody = new Font("Tahoma", 9F, FontStyle.Regular);
        public static readonly Font FontBodyBold = new Font("Tahoma", 9F, FontStyle.Bold);
        public static readonly Font FontSmall = new Font("Tahoma", 8.25F, FontStyle.Regular);
        public static readonly Font FontMono = new Font("Consolas", 9.5F, FontStyle.Regular);

        public static Button CreateButton(string text, Color bgColor, int width, int height)
        {
            RoundedButton btn = new RoundedButton();
            btn.Text = text;
            btn.Size = new Size(width, height);
            btn.BaseColor = bgColor;
            btn.BackColor = bgColor;
            btn.ForeColor = Color.White;
            btn.Font = FontBodyBold;
            btn.Cursor = Cursors.Hand;
            btn.RightToLeft = RightToLeft.Yes;
            return btn;
        }

        public static Panel CreateCard(int padding)
        {
            RoundedCard card = new RoundedCard();
            card.BackColor = BgMain;
            card.CardColor = BgCard;
            card.BorderColor = Border;
            card.CornerRadius = 10;
            card.Padding = new Padding(padding);
            card.RightToLeft = RightToLeft.Yes;
            return card;
        }

        public static Panel CreateAccentCard(int padding, Color accentTop)
        {
            RoundedCard card = new RoundedCard();
            card.BackColor = BgMain;
            card.CardColor = BgCard;
            card.BorderColor = Border;
            card.AccentTopColor = accentTop;
            card.CornerRadius = 10;
            card.Padding = new Padding(padding);
            card.RightToLeft = RightToLeft.Yes;
            return card;
        }

        public static Panel CreateHelpBanner(string title, string body)
        {
            RoundedCard banner = new RoundedCard();
            banner.BackColor = BgMain;
            banner.CardColor = HelpBg;
            banner.BorderColor = HelpBorder;
            banner.AccentRightColor = Accent;
            banner.CornerRadius = 10;
            banner.Dock = DockStyle.Top;
            banner.Height = 66;
            banner.Padding = new Padding(14, 8, 18, 8);
            banner.RightToLeft = RightToLeft.Yes;

            Label lblTitle = new Label();
            lblTitle.Text = "💡 راهنما: " + title;
            lblTitle.Font = FontBodyBold;
            lblTitle.ForeColor = AccentHover;
            lblTitle.BackColor = Color.Transparent;
            lblTitle.Dock = DockStyle.Top;
            lblTitle.Height = 20;
            lblTitle.TextAlign = ContentAlignment.MiddleRight;
            lblTitle.RightToLeft = RightToLeft.Yes;

            Label lblBody = new Label();
            lblBody.Text = body;
            lblBody.Font = FontSmall;
            lblBody.ForeColor = TextPrimary;
            lblBody.BackColor = Color.Transparent;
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
            grid.BackgroundColor = BgCard;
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
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(20, 29, 47);
            grid.RowTemplate.Height = 32;
        }

        public static Color Lighten(Color c, int amount)
        {
            return Color.FromArgb(
                c.A,
                Math.Min(255, c.R + amount),
                Math.Min(255, c.G + amount),
                Math.Min(255, c.B + amount));
        }

        public static Color Darken(Color c, int amount)
        {
            return Color.FromArgb(
                c.A,
                Math.Max(0, c.R - amount),
                Math.Max(0, c.G - amount),
                Math.Max(0, c.B - amount));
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

    public class RoundedCard : DoubleBufferedPanel
    {
        public Color CardColor { get; set; }
        public Color BorderColor { get; set; }
        public Color AccentTopColor { get; set; }
        public Color AccentRightColor { get; set; }
        public int CornerRadius { get; set; }

        public RoundedCard()
        {
            CardColor = Theme.BgCard;
            BorderColor = Theme.Border;
            AccentTopColor = Color.Empty;
            AccentRightColor = Color.Empty;
            CornerRadius = 10;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle rect = new Rectangle(1, 1, this.Width - 3, this.Height - 3);
            if (rect.Width <= 4 || rect.Height <= 4) return;

            using (GraphicsPath path = IconGenerator.RoundedRect(rect, CornerRadius))
            {
                using (SolidBrush fill = new SolidBrush(CardColor))
                {
                    e.Graphics.FillPath(fill, path);
                }

                if (AccentTopColor != Color.Empty)
                {
                    e.Graphics.SetClip(path);
                    using (SolidBrush topBrush = new SolidBrush(AccentTopColor))
                    {
                        e.Graphics.FillRectangle(topBrush, rect.X, rect.Y, rect.Width, 3);
                    }
                    e.Graphics.ResetClip();
                }

                if (AccentRightColor != Color.Empty)
                {
                    e.Graphics.SetClip(path);
                    using (SolidBrush rightBrush = new SolidBrush(AccentRightColor))
                    {
                        e.Graphics.FillRectangle(rightBrush, rect.Right - 4, rect.Y, 4, rect.Height);
                    }
                    e.Graphics.ResetClip();
                }

                using (Pen pen = new Pen(BorderColor, 1))
                {
                    e.Graphics.DrawPath(pen, path);
                }
            }
        }
    }

    public class RoundedButton : Button
    {
        public Color BaseColor { get; set; }
        private bool _hover;
        private bool _pressed;

        public RoundedButton()
        {
            BaseColor = Theme.Accent;
            this.FlatStyle = FlatStyle.Flat;
            this.FlatAppearance.BorderSize = 0;
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            _pressed = true;
            Invalidate();
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            pevent.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = this.Parent != null ? this.Parent.BackColor : Theme.BgCard;
            using (SolidBrush bgClear = new SolidBrush(parentBg))
            {
                pevent.Graphics.FillRectangle(bgClear, this.ClientRectangle);
            }

            Color fillCol = BaseColor;
            if (!this.Enabled) fillCol = Color.FromArgb(51, 65, 85);
            else if (_pressed) fillCol = Theme.Darken(BaseColor, 18);
            else if (_hover) fillCol = Theme.Lighten(BaseColor, 18);

            Rectangle rect = new Rectangle(1, 1, this.Width - 3, this.Height - 3);
            using (GraphicsPath path = IconGenerator.RoundedRect(rect, 8))
            using (SolidBrush b = new SolidBrush(fillCol))
            {
                pevent.Graphics.FillPath(b, path);
                if (_hover && this.Enabled)
                {
                    using (Pen glow = new Pen(Color.FromArgb(110, 255, 255, 255), 1))
                    {
                        pevent.Graphics.DrawPath(glow, path);
                    }
                }
            }

            TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            if (this.RightToLeft == RightToLeft.Yes) flags |= TextFormatFlags.RightToLeft;
            TextRenderer.DrawText(pevent.Graphics, this.Text, this.Font, rect, this.Enabled ? Color.White : Theme.TextSecondary, flags);
        }
    }
}
