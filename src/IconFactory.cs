using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace FlClashKillSwitch
{
    public enum TrayVisualState
    {
        NormalGray,
        ProtectedGreen,
        AlertRed
    }

    public static class IconFactory
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public static Icon CreateShieldIcon(TrayVisualState state)
        {
            Color fillTop;
            Color fillBottom;
            Color borderColor;
            Color symbolColor = Color.White;

            switch (state)
            {
                case TrayVisualState.ProtectedGreen:
                    fillTop = Color.FromArgb(34, 197, 94);
                    fillBottom = Color.FromArgb(21, 128, 61);
                    borderColor = Color.FromArgb(187, 247, 208);
                    break;
                case TrayVisualState.AlertRed:
                    fillTop = Color.FromArgb(239, 68, 68);
                    fillBottom = Color.FromArgb(185, 28, 28);
                    borderColor = Color.FromArgb(254, 202, 202);
                    break;
                default:
                    fillTop = Color.FromArgb(148, 163, 184);
                    fillBottom = Color.FromArgb(71, 85, 105);
                    borderColor = Color.FromArgb(226, 232, 240);
                    break;
            }

            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using (var path = new GraphicsPath())
                {
                    path.AddPolygon(new[]
                    {
                        new PointF(16f, 2.5f),
                        new PointF(28.5f, 7f),
                        new PointF(27f, 18.5f),
                        new PointF(16f, 29.5f),
                        new PointF(5f, 18.5f),
                        new PointF(3.5f, 7f)
                    });

                    using (var brush = new LinearGradientBrush(new Rectangle(0, 0, 32, 32), fillTop, fillBottom, LinearGradientMode.Vertical))
                    using (var pen = new Pen(borderColor, 1.8f))
                    {
                        g.FillPath(brush, path);
                        g.DrawPath(pen, path);
                    }
                }

                using (var symPen = new Pen(symbolColor, 2.8f))
                {
                    symPen.StartCap = LineCap.Round;
                    symPen.EndCap = LineCap.Round;
                    symPen.LineJoin = LineJoin.Round;

                    if (state == TrayVisualState.ProtectedGreen)
                    {
                        g.DrawLines(symPen, new[]
                        {
                            new PointF(10f, 16f),
                            new PointF(14.5f, 20.5f),
                            new PointF(22.5f, 11.5f)
                        });
                    }
                    else if (state == TrayVisualState.AlertRed)
                    {
                        g.DrawLine(symPen, 16f, 9.5f, 16f, 17.5f);
                        using (var dotBrush = new SolidBrush(symbolColor))
                        {
                            g.FillEllipse(dotBrush, 14.3f, 20.3f, 3.4f, 3.4f);
                        }
                    }
                    else
                    {
                        g.DrawLine(symPen, 10.5f, 16f, 21.5f, 16f);
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (var temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }
    }
}
