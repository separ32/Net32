using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Net32.UI
{
    public static class Theme
    {
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        public static void ApplyDarkScrollbars(Control control)
        {
            if (control == null || control.IsDisposed) return;
            try
            {
                if (control.IsHandleCreated)
                {
                    SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
                }
                else
                {
                    control.HandleCreated += delegate(object s, EventArgs e)
                    {
                        try
                        {
                            Control c = s as Control;
                            if (c != null && !c.IsDisposed && c.IsHandleCreated)
                            {
                                SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
                            }
                        }
                        catch { }
                    };
                }
            }
            catch { }
        }

        public static void ApplyDarkThemeRecursive(Control root)
        {
            if (root == null || root.IsDisposed) return;
            if (root is ScrollableControl || root is RichTextBox || root is TextBoxBase || root is DataGridView || root is ListBox || root is ComboBox || root is TreeView || root is ListView)
            {
                ApplyDarkScrollbars(root);
            }
            foreach (Control child in root.Controls)
            {
                ApplyDarkThemeRecursive(child);
            }
        }
        // Material Design 3 Dark Slate Surface Elevation Hierarchy
        public static readonly Color BgMain = Color.FromArgb(11, 16, 32);         // Surface 0 (#0B1020)
        public static readonly Color BgSidebar = Color.FromArgb(15, 22, 41);      // Surface 1 (#0F1629)
        public static readonly Color BgCard = Color.FromArgb(22, 32, 56);         // Surface 2 (#162038)
        public static readonly Color BgCardHover = Color.FromArgb(30, 44, 74);    // Surface 3
        public static readonly Color BgInput = Color.FromArgb(12, 18, 34);
        public static readonly Color Border = Color.FromArgb(44, 60, 94);
        public static readonly Color HighlightEdge = Color.FromArgb(28, 255, 255, 255);

        public static readonly Color Accent = Color.FromArgb(14, 165, 233);       // Sky 500
        public static readonly Color AccentHover = Color.FromArgb(56, 189, 248);  // Sky 400
        public static readonly Color Indigo = Color.FromArgb(99, 102, 241);       // Indigo 500
        public static readonly Color Success = Color.FromArgb(16, 185, 129);      // Emerald 500
        public static readonly Color Warning = Color.FromArgb(245, 158, 11);      // Amber 500
        public static readonly Color Danger = Color.FromArgb(239, 68, 68);        // Red 500
        public static readonly Color Purple = Color.FromArgb(139, 92, 246);       // Violet 500
        public static readonly Color Teal = Color.FromArgb(20, 184, 166);         // Teal 500

        public static readonly Color TextPrimary = Color.FromArgb(248, 250, 252);
        public static readonly Color TextSecondary = Color.FromArgb(148, 163, 184);
        public static readonly Color HelpBg = Color.FromArgb(18, 33, 66);
        public static readonly Color HelpBorder = Color.FromArgb(37, 99, 235);

        // Embedded Universal Persian Font (Vazirmatn Regular & Bold, zero install required on Win 7-11!)
        public static readonly Font FontTitle;
        public static readonly Font FontSubtitle;
        public static readonly Font FontBody;
        public static readonly Font FontBodyBold;
        public static readonly Font FontSmall;
        public static readonly Font FontMono = new Font("Consolas", 9.5F, FontStyle.Regular);

        static Theme()
        {
            FontLoader.EnsureInitialized();
            FontTitle = FontLoader.CreateFont(13.5F, FontStyle.Bold);
            FontSubtitle = FontLoader.CreateFont(10.2F, FontStyle.Bold);
            FontBody = FontLoader.CreateFont(9.2F, FontStyle.Regular);
            FontBodyBold = FontLoader.CreateFont(9.2F, FontStyle.Bold);
            FontSmall = FontLoader.CreateFont(8.4F, FontStyle.Regular);
        }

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
            card.CornerRadius = 13;
            card.Padding = new Padding(padding, padding, padding, padding + 3);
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
            card.CornerRadius = 13;
            card.Padding = new Padding(padding, padding + 2, padding, padding + 3);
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
            banner.CornerRadius = 12;
            banner.Dock = DockStyle.Top;
            banner.Height = 68;
            banner.Padding = new Padding(14, 8, 20, 10);
            banner.RightToLeft = RightToLeft.Yes;

            Label lblTitle = new Label();
            lblTitle.Text = "💡 راهنما: " + title;
            lblTitle.Font = FontBodyBold;
            lblTitle.ForeColor = AccentHover;
            lblTitle.BackColor = Color.Transparent;
            lblTitle.Dock = DockStyle.Top;
            lblTitle.Height = 22;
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
            DarkComboBox cb = new DarkComboBox();
            cb.Font = FontBody;
            cb.Width = width;
            return cb;
        }

        public static void StyleDataGrid(DataGridView grid)
        {
            grid.BackgroundColor = BgCard;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.GridColor = Color.FromArgb(35, 49, 78);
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
            grid.ColumnHeadersDefaultCellStyle.ForeColor = AccentHover;
            grid.ColumnHeadersDefaultCellStyle.Font = FontBodyBold;
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 6, 8, 6);
            grid.ColumnHeadersHeight = 36;

            grid.DefaultCellStyle.BackColor = BgCard;
            grid.DefaultCellStyle.ForeColor = TextPrimary;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(30, 58, 122);
            grid.DefaultCellStyle.SelectionForeColor = Color.White;
            grid.DefaultCellStyle.Font = FontBody;
            grid.DefaultCellStyle.Padding = new Padding(4, 2, 4, 2);
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(18, 27, 48);
            grid.RowTemplate.Height = 34;
            ApplyDarkScrollbars(grid);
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
            CornerRadius = 13;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            if (this.Width <= 8 || this.Height <= 8) return;

            // Soft Material 3 drop shadow (2 subtle layers)
            Rectangle shadow2 = new Rectangle(2, 4, this.Width - 5, this.Height - 5);
            using (GraphicsPath sp2 = IconGenerator.RoundedRect(shadow2, CornerRadius))
            using (SolidBrush sb2 = new SolidBrush(Color.FromArgb(32, 0, 0, 0)))
            {
                e.Graphics.FillPath(sb2, sp2);
            }

            Rectangle rect = new Rectangle(1, 1, this.Width - 3, this.Height - 5);
            using (GraphicsPath path = IconGenerator.RoundedRect(rect, CornerRadius))
            {
                using (LinearGradientBrush fill = new LinearGradientBrush(
                    rect,
                    Theme.Lighten(CardColor, 5),
                    CardColor,
                    90f))
                {
                    e.Graphics.FillPath(fill, path);
                }

                if (AccentTopColor != Color.Empty)
                {
                    e.Graphics.SetClip(path);
                    using (LinearGradientBrush topBrush = new LinearGradientBrush(
                        new Rectangle(rect.X, rect.Y, rect.Width, 4),
                        AccentTopColor,
                        Theme.Lighten(AccentTopColor, 30),
                        0f))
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

                // Subtle Material outline + top specular highlight
                using (Pen pen = new Pen(BorderColor, 1))
                {
                    e.Graphics.DrawPath(pen, path);
                }
                using (Pen sheen = new Pen(Theme.HighlightEdge, 1))
                {
                    e.Graphics.DrawLine(sheen, rect.X + CornerRadius, rect.Y + 1, rect.Right - CornerRadius, rect.Y + 1);
                }
            }
        }
    }

    public class RoundedButton : Button
    {
        public Color BaseColor { get; set; }
        public int CornerRadius { get; set; }
        private bool _hover;
        private bool _pressed;

        public RoundedButton()
        {
            BaseColor = Theme.Accent;
            CornerRadius = 10;
            this.FlatStyle = FlatStyle.Flat;
            this.FlatAppearance.BorderSize = 0;
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs mevent) { _pressed = true; Invalidate(); base.OnMouseDown(mevent); }
        protected override void OnMouseUp(MouseEventArgs mevent) { _pressed = false; Invalidate(); base.OnMouseUp(mevent); }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            pevent.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = this.Parent != null ? this.Parent.BackColor : Theme.BgCard;
            if (parentBg == Color.Transparent) parentBg = Theme.BgCard;
            using (SolidBrush bgClear = new SolidBrush(parentBg))
            {
                pevent.Graphics.FillRectangle(bgClear, this.ClientRectangle);
            }

            Color fillCol = BaseColor;
            if (!this.Enabled) fillCol = Color.FromArgb(51, 65, 85);
            else if (_pressed) fillCol = Theme.Darken(BaseColor, 20);
            else if (_hover) fillCol = Theme.Lighten(BaseColor, 18);

            // Soft button elevation shadow
            if (this.Enabled && !_pressed && this.Height > 12)
            {
                Rectangle sh = new Rectangle(2, 3, this.Width - 5, this.Height - 4);
                using (GraphicsPath shp = IconGenerator.RoundedRect(sh, CornerRadius))
                using (SolidBrush shb = new SolidBrush(Color.FromArgb(42, 0, 0, 0)))
                {
                    pevent.Graphics.FillPath(shb, shp);
                }
            }

            Rectangle rect = new Rectangle(1, _pressed ? 2 : 1, this.Width - 3, this.Height - 4);
            using (GraphicsPath path = IconGenerator.RoundedRect(rect, CornerRadius))
            using (LinearGradientBrush grad = new LinearGradientBrush(
                rect,
                Theme.Lighten(fillCol, 14),
                Theme.Darken(fillCol, 8),
                90f))
            {
                pevent.Graphics.FillPath(grad, path);
                using (Pen glow = new Pen(Color.FromArgb(_hover ? 125 : 42, 255, 255, 255), 1))
                {
                    pevent.Graphics.DrawPath(glow, path);
                }
            }

            TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            if (this.RightToLeft == RightToLeft.Yes) flags |= TextFormatFlags.RightToLeft;
            TextRenderer.DrawText(pevent.Graphics, this.Text, this.Font, rect, this.Enabled ? Color.White : Theme.TextSecondary, flags);
        }
    }

    public class NavPillButton : Button
    {
        public bool IsActive { get; set; }
        private bool _hover;

        public NavPillButton()
        {
            this.FlatStyle = FlatStyle.Flat;
            this.FlatAppearance.BorderSize = 0;
            this.DoubleBuffered = true;
            this.Cursor = Cursors.Hand;
            this.RightToLeft = RightToLeft.Yes;
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            pevent.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush bg = new SolidBrush(Theme.BgSidebar))
            {
                pevent.Graphics.FillRectangle(bg, this.ClientRectangle);
            }

            Rectangle pill = new Rectangle(2, 2, this.Width - 5, this.Height - 5);
            if (IsActive)
            {
                using (GraphicsPath path = IconGenerator.RoundedRect(pill, 11))
                using (LinearGradientBrush grad = new LinearGradientBrush(pill, Theme.Accent, Theme.Indigo, 0f))
                {
                    pevent.Graphics.FillPath(grad, path);
                    using (Pen edge = new Pen(Color.FromArgb(90, 255, 255, 255), 1))
                    {
                        pevent.Graphics.DrawPath(edge, path);
                    }
                }
            }
            else if (_hover)
            {
                using (GraphicsPath path = IconGenerator.RoundedRect(pill, 11))
                using (SolidBrush hb = new SolidBrush(Color.FromArgb(30, 44, 74)))
                {
                    pevent.Graphics.FillPath(hb, path);
                }
            }

            Rectangle textRect = new Rectangle(10, 0, this.Width - 22, this.Height);
            TextFormatFlags flags = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.RightToLeft | TextFormatFlags.EndEllipsis;
            Color txtColor = IsActive ? Color.White : (_hover ? Theme.TextPrimary : Theme.TextSecondary);
            Font f = IsActive ? Theme.FontBodyBold : Theme.FontSmall;
            TextRenderer.DrawText(pevent.Graphics, this.Text, f, textRect, txtColor, flags);
        }
    }

    public class DarkComboBox : ComboBox
    {
        private const int WM_PAINT = 0x000F;
        private bool _hover;
        private bool _dropped;

        public DarkComboBox()
        {
            this.DrawMode = DrawMode.OwnerDrawFixed;
            this.DropDownStyle = ComboBoxStyle.DropDownList;
            this.FlatStyle = FlatStyle.Flat;
            this.BackColor = Theme.BgInput;
            this.ForeColor = Theme.TextPrimary;
            this.ItemHeight = 26;
            this.RightToLeft = RightToLeft.Yes;
            this.Cursor = Cursors.Hand;
            Theme.ApplyDarkScrollbars(this);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnDropDown(EventArgs e) { _dropped = true; Invalidate(); base.OnDropDown(e); }
        protected override void OnDropDownClosed(EventArgs e) { _dropped = false; Invalidate(); base.OnDropDownClosed(e); }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WM_PAINT)
            {
                PaintCustomChrome();
            }
        }

        private void PaintCustomChrome()
        {
            if (!this.IsHandleCreated || this.Width <= 4 || this.Height <= 4) return;
            try
            {
                using (Graphics g = this.CreateGraphics())
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    bool isRtl = (this.RightToLeft == RightToLeft.Yes);
                    Color parentBg = this.Parent != null ? this.Parent.BackColor : Theme.BgCard;
                    if (parentBg == Color.Transparent) parentBg = Theme.BgCard;

                    Color fill = _dropped ? Color.FromArgb(18, 28, 52) : (_hover ? Color.FromArgb(16, 25, 46) : Theme.BgInput);
                    Color border = _dropped ? Theme.AccentHover : (_hover ? Theme.Accent : Theme.Border);

                    if (this.DropDownStyle == ComboBoxStyle.DropDownList)
                    {
                        using (SolidBrush clear = new SolidBrush(parentBg))
                        {
                            g.FillRectangle(clear, 0, 0, this.Width, this.Height);
                        }

                        Rectangle box = new Rectangle(1, 1, this.Width - 3, this.Height - 3);
                        using (GraphicsPath path = IconGenerator.RoundedRect(box, 8))
                        {
                            using (SolidBrush bg = new SolidBrush(fill))
                            {
                                g.FillPath(bg, path);
                            }
                            using (Pen p = new Pen(border, 1.2f))
                            {
                                g.DrawPath(p, path);
                            }
                        }

                        int arrowArea = 26;
                        int arrowCx = isRtl ? 14 : (this.Width - 14);
                        int arrowCy = this.Height / 2;
                        DrawChevron(g, arrowCx, arrowCy, _dropped ? Theme.AccentHover : (_hover ? Theme.TextPrimary : Theme.TextSecondary), _dropped);

                        string txt = this.SelectedIndex >= 0 ? this.GetItemText(this.Items[this.SelectedIndex]) : this.Text;
                        Rectangle textRect = isRtl
                            ? new Rectangle(arrowArea, 1, Math.Max(4, this.Width - arrowArea - 10), this.Height - 2)
                            : new Rectangle(10, 1, Math.Max(4, this.Width - arrowArea - 10), this.Height - 2);
                        TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
                        if (isRtl) flags |= TextFormatFlags.Right | TextFormatFlags.RightToLeft;
                        TextRenderer.DrawText(g, txt, this.Font, textRect, this.Enabled ? Theme.TextPrimary : Theme.TextSecondary, flags);
                    }
                    else
                    {
                        // Editable DropDown: cleanly mask out classic gray Win32 button & border while preserving the inner edit box!
                        int btnW = SystemInformation.VerticalScrollBarWidth + 4;
                        Rectangle btnRect = isRtl
                            ? new Rectangle(0, 0, btnW, this.Height)
                            : new Rectangle(this.Width - btnW, 0, btnW, this.Height);

                        using (SolidBrush bg = new SolidBrush(fill))
                        {
                            g.FillRectangle(bg, btnRect);
                        }
                        using (Pen frame = new Pen(border, 1.5f))
                        {
                            g.DrawRectangle(frame, 0, 0, this.Width - 1, this.Height - 1);
                            g.DrawRectangle(frame, 1, 1, this.Width - 3, this.Height - 3);
                        }
                        int arrowCx = isRtl ? (btnW / 2) : (this.Width - btnW / 2);
                        DrawChevron(g, arrowCx, this.Height / 2, _dropped ? Theme.AccentHover : Theme.TextSecondary, _dropped);
                    }
                }
            }
            catch { }
        }

        private static void DrawChevron(Graphics g, int cx, int cy, Color color, bool up)
        {
            using (Pen pen = new Pen(color, 1.8f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                if (up)
                {
                    g.DrawLine(pen, cx - 4, cy + 2, cx, cy - 2);
                    g.DrawLine(pen, cx, cy - 2, cx + 4, cy + 2);
                }
                else
                {
                    g.DrawLine(pen, cx - 4, cy - 2, cx, cy + 2);
                    g.DrawLine(pen, cx, cy + 2, cx + 4, cy - 2);
                }
            }
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color bg = selected ? Color.FromArgb(24, 90, 157) : Theme.BgSidebar;
            Color fg = selected ? Color.White : Theme.TextPrimary;

            using (SolidBrush b = new SolidBrush(Theme.BgSidebar))
            {
                e.Graphics.FillRectangle(b, e.Bounds);
            }

            if (selected)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle pill = new Rectangle(e.Bounds.X + 3, e.Bounds.Y + 1, Math.Max(4, e.Bounds.Width - 6), Math.Max(4, e.Bounds.Height - 2));
                using (GraphicsPath p = IconGenerator.RoundedRect(pill, 6))
                using (SolidBrush sb = new SolidBrush(bg))
                {
                    e.Graphics.FillPath(sb, p);
                }
            }

            string text = this.GetItemText(this.Items[e.Index]);
            Rectangle r = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, Math.Max(4, e.Bounds.Width - 20), e.Bounds.Height);
            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
            if (this.RightToLeft == RightToLeft.Yes) flags |= TextFormatFlags.Right | TextFormatFlags.RightToLeft;
            TextRenderer.DrawText(e.Graphics, text, this.Font, r, fg, flags);
        }
    }
}
