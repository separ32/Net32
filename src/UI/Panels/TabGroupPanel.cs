using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Net32.UI.Panels
{
    public class TabGroupPanel : DoubleBufferedPanel
    {
        private readonly Panel _tabBar;
        private readonly Panel _bodyHost;
        private readonly Dictionary<string, Control> _views = new Dictionary<string, Control>();
        private readonly Dictionary<string, Button> _buttons = new Dictionary<string, Button>();

        public TabGroupPanel()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Theme.BgMain;
            this.RightToLeft = RightToLeft.Yes;

            _tabBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 42,
                BackColor = Color.FromArgb(17, 25, 44),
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
            Button btn = new Button
            {
                Text = title,
                Dock = DockStyle.Right,
                Width = 152,
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.BgCard,
                ForeColor = Theme.TextSecondary,
                Font = Theme.FontSmall,
                Cursor = Cursors.Hand,
                RightToLeft = RightToLeft.Yes
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += delegate(object s, EventArgs e) { SelectSubTab(key); };

            Panel spacer = new Panel { Dock = DockStyle.Right, Width = 6, BackColor = Color.Transparent };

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
            foreach (KeyValuePair<string, Button> kv in _buttons)
            {
                bool active = (kv.Key == key);
                kv.Value.BackColor = active ? Theme.Accent : Theme.BgCard;
                kv.Value.ForeColor = active ? Color.White : Theme.TextSecondary;
                kv.Value.Font = active ? Theme.FontBodyBold : Theme.FontSmall;
            }
        }
    }
}
