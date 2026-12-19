using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Net32.UI
{
    public static class IconGenerator
    {
        public static Icon CreateAppIcon()
        {
            using (Bitmap bmp = new Bitmap(64, 64))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using (LinearGradientBrush bg = new LinearGradientBrush(
                    new Rectangle(2, 2, 60, 60),
                    Color.FromArgb(14, 165, 233),
                    Color.FromArgb(37, 99, 235),
                    45f))
                {
                    using (GraphicsPath path = RoundedRect(new Rectangle(2, 2, 60, 60), 14))
                    {
                        g.FillPath(bg, path);
                    }
                }

                // Draw two connected network nodes
                using (Pen linkPen = new Pen(Color.White, 3.5f))
                {
                    g.DrawLine(linkPen, 20, 22, 44, 42);
                    g.DrawLine(linkPen, 44, 22, 20, 42);
                }

                using (SolidBrush nodeBrush = new SolidBrush(Color.White))
                {
                    g.FillEllipse(nodeBrush, 13, 15, 14, 14);
                    g.FillEllipse(nodeBrush, 37, 15, 14, 14);
                    g.FillEllipse(nodeBrush, 13, 35, 14, 14);
                    g.FillEllipse(nodeBrush, 37, 35, 14, 14);
                }

                using (SolidBrush centerBrush = new SolidBrush(Color.FromArgb(16, 185, 129)))
                {
                    g.FillEllipse(centerBrush, 25, 25, 14, 14);
                }

                IntPtr hIcon = bmp.GetHicon();
                return Icon.FromHandle(hIcon);
            }
        }

        private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
