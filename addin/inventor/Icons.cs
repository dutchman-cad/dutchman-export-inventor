using System;
using System.Drawing;
using System.Windows.Forms;

namespace Dutchman.Export.Inv
{
    /// <summary>Draws the button icons and converts them to the picture type Inventor wants.</summary>
    internal sealed class Icons : AxHost
    {
        private Icons() : base("") { }

        public static stdole.IPictureDisp ToPicture(Image image)
        {
            return (stdole.IPictureDisp)GetIPictureDispFromPicture(image);
        }

        public static Image Draw(int size)
        {
            Bitmap bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                float s = size;
                using (Brush b = new SolidBrush(Color.FromArgb(0x2B, 0x6C, 0xB0)))
                {
                    g.FillRectangle(b, s * 0.12f, s * 0.12f, s * 0.76f, s * 0.76f);
                }
                using (Pen p = new Pen(Color.White, Math.Max(1.5f, s / 10f)))
                {
                    g.DrawLine(p, s * 0.28f, s * 0.5f, s * 0.68f, s * 0.5f);
                    g.DrawLine(p, s * 0.5f, s * 0.3f, s * 0.7f, s * 0.5f);
                    g.DrawLine(p, s * 0.5f, s * 0.7f, s * 0.7f, s * 0.5f);
                }
            }
            return bmp;
        }
    }
}
