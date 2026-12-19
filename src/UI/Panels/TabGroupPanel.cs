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
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(15, 22, 41)))
                {
                    pevent.Graphics.FillRectangle(bg, this.ClientRectangle);
                }

                Rectangle r = new Rectangle(1, 2, this.Width - 3, this.Height - 5);
                using (GraphicsPath p = IconGenerator.RoundedRect(r, 9))
                {
                    if (IsActive)
                    {
                        using (LinearGradientBrush g = new LinearGradientBrush(r, Theme.Accent, Theme.Indigo, 0f))
                            pevent.Graphics.FillPath(g, p);
                    }
                    else
                    {
                        using (SolidBrush b = new SolidBrush(_hover ? Theme.BgCardHover : Theme.BgCard))
                            pevent.Graphics.FillPath(b, p);
                        using (Pen border = new Pen(Theme.Border, 1))
                            pevent.Graphics.DrawPath(border, p);
                    }
                }

                TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.RightToLeft | TextFormatFlags.EndEllipsis;
                Color col = IsActive ? Color.White : (_hover ? Theme.TextPrimary : Theme.TextSecondary);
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
                Height = 46,
                BackColor = Color.FromArgb(15, 22, 41),
                Padding = new Padding(14, 6, 14, 6)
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
                Width = 158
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
