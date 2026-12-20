using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Net32.UI.Panels
{
    public class TabGroupPanel : DoubleBufferedPanel
    {
        private readonly Panel _tabBar;
        private readonly Panel _bodyHost;
        private readonly Dictionary<string, Control> _views = new Dictionary<string, Control>();
        private readonly Dictionary<string, PillTabButton> _buttons = new Dictionary<string, PillTabButton>();

        private class PillTabButton : Button
        {
            public bool IsActive { get; set; }
            private bool _hover;

            public PillTabButton()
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

                Rectangle r = new Rectangle(1, 3, this.Width - 3, this.Height - 7);
                if (IsActive)
                {
                    using (GraphicsPath p = IconGenerator.RoundedRect(r, 6))
                    using (SolidBrush b = new SolidBrush(Theme.BgCardHover))
                    {
                        pevent.Graphics.FillPath(b, p);
                    }
                    // Subtle clean bottom indicator line
                    using (SolidBrush line = new SolidBrush(Theme.TextPrimary))
                    {
                        pevent.Graphics.FillRectangle(line, r.X + 12, this.Height - 2, r.Width - 24, 2);
                    }
                }
                else if (_hover)
                {
                    using (GraphicsPath p = IconGenerator.RoundedRect(r, 6))
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(24, 24, 28)))
                    {
                        pevent.Graphics.FillPath(b, p);
                    }
                }

                TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.RightToLeft | TextFormatFlags.EndEllipsis;
                Color col = IsActive ? Theme.TextPrimary : (_hover ? Theme.TextPrimary : Theme.TextSecondary);
                TextRenderer.DrawText(pevent.Graphics, this.Text, IsActive ? Theme.FontBodyBold : Theme.FontSmall, r, col, flags);
            }
        }

        public TabGroupPanel()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Theme.BgMain;
            this.RightToLeft = RightToLeft.Yes;

            _tabBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 42,
                BackColor = Theme.BgSidebar,
                Padding = new Padding(14, 4, 14, 4)
            };
            _tabBar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen border = new Pen(Theme.Border, 1))
                    e.Graphics.DrawLine(border, 0, _tabBar.Height - 1, _tabBar.Width, _tabBar.Height - 1);
            };

            _bodyHost = new DoubleBufferedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.BgMain
            };

            this.Controls.Add(_bodyHost);
            this.Controls.Add(_tabBar);
        }

        public void AddSubTab(string key, string title, Control control)
        {
            PillTabButton btn = new PillTabButton
            {
                Text = title,
                Dock = DockStyle.Right,
                Width = 148
            };
            btn.Click += delegate(object s, EventArgs e) { SelectSubTab(key); };

            Panel spacer = new Panel { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };

            _tabBar.Controls.Add(spacer);
            _tabBar.Controls.Add(btn);

            control.Dock = DockStyle.Fill;
            control.Visible = false;
            _bodyHost.Controls.Add(control);

            _views[key] = control;
            _buttons[key] = btn;

            if (_views.Count == 1)
            {
                SelectSubTab(key);
            }
        }

        public void SelectSubTab(string key)
        {
            foreach (KeyValuePair<string, Control> kv in _views)
            {
                kv.Value.Visible = (kv.Key == key);
            }
            foreach (KeyValuePair<string, PillTabButton> kv in _buttons)
            {
                kv.Value.IsActive = (kv.Key == key);
                kv.Value.Invalidate();
            }
        }
    }
}
