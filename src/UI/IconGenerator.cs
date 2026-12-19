using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Net32.UI
{
    public static class IconGenerator
    {
        public static Icon CreateAppIcon()
        {
            try
            {
                Icon exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (exeIcon != null) return exeIcon;
            }
            catch
            {
            }

            using (Bitmap bmp = new Bitmap(64, 64))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                DrawBrandLogo(g, new Rectangle(2, 2, 60, 60));
                IntPtr hIcon = bmp.GetHicon();
                return Icon.FromHandle(hIcon);
            }
        }

        public static void DrawBrandLogo(Graphics g, Rectangle bounds)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            int radius = Math.Max(4, bounds.Width / 4);
            using (GraphicsPath path = RoundedRect(bounds, radius))
            using (LinearGradientBrush bg = new LinearGradientBrush(
                bounds,
                Color.FromArgb(14, 165, 233),
                Color.FromArgb(79, 70, 229),
                45f))
            {
                g.FillPath(bg, path);
                using (Pen border = new Pen(Color.FromArgb(95, 255, 255, 255), 1.5f))
                {
                    g.DrawPath(border, path);
                }
            }

            float x = bounds.X;
            float y = bounds.Y;
            float s = bounds.Width;

            using (Pen linkPen = new Pen(Color.FromArgb(235, 255, 255, 255), Math.Max(1.6f, s * 0.065f)))
            {
                linkPen.StartCap = LineCap.Round;
                linkPen.EndCap = LineCap.Round;

                // Wi-Fi arcs
                g.DrawArc(linkPen, x + s * 0.24f, y + s * 0.16f, s * 0.52f, s * 0.36f, 215, 110);
                g.DrawArc(linkPen, x + s * 0.34f, y + s * 0.26f, s * 0.32f, s * 0.22f, 215, 110);

                // LAN nodes triangle
                float cx = x + s * 0.50f, cy = y + s * 0.48f;
                float lx = x + s * 0.24f, ly = y + s * 0.75f;
                float rx = x + s * 0.76f, ry = y + s * 0.75f;
                g.DrawLine(linkPen, cx, cy, lx, ly);
                g.DrawLine(linkPen, cx, cy, rx, ry);
                g.DrawLine(linkPen, lx, ly, rx, ry);

                float nodeR = s * 0.095f;
                using (SolidBrush whiteBrush = new SolidBrush(Color.White))
                using (SolidBrush greenBrush = new SolidBrush(Color.FromArgb(52, 211, 153)))
                {
                    g.FillEllipse(whiteBrush, lx - nodeR, ly - nodeR, nodeR * 2, nodeR * 2);
                    g.FillEllipse(whiteBrush, rx - nodeR, ry - nodeR, nodeR * 2, nodeR * 2);
                    float hubR = s * 0.115f;
                    g.FillEllipse(greenBrush, cx - hubR, cy - hubR, hubR * 2, hubR * 2);
                    using (Pen ring = new Pen(Color.White, Math.Max(1.0f, s * 0.03f)))
                    {
                        g.DrawEllipse(ring, cx - hubR, cy - hubR, hubR * 2, hubR * 2);
                    }
                }
            }
        }

        public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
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
