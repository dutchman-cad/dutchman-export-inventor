using System.Drawing;
using System.Drawing.Drawing2D;

namespace Dutchman.Export.Inv
{
    // Geometry and colors from addin/resources/{export,about} SVGs, under Apache-2.0.
    internal static class CommandIcon
    {
        private static Color ColorOf(string value) { return ColorTranslator.FromHtml(value); }
        private static void Fill(Graphics g, string color, GraphicsPath path)
        {
            using (var brush = new SolidBrush(ColorOf(color))) g.FillPath(brush, path);
        }
        private static void Stroke(Graphics g, string color, float width, GraphicsPath path)
        {
            using (var pen = new Pen(ColorOf(color), width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawPath(pen, path);
        }
        private static GraphicsPath Lines(params float[] xy)
        {
            var path = new GraphicsPath();
            var points = new PointF[xy.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new PointF(xy[2*i], xy[2*i+1]);
            path.AddLines(points);
            return path;
        }
        private static void Polygon(Graphics g, string color, params float[] xy)
        {
            using (var path = Lines(xy)) { path.CloseFigure(); Fill(g, color, path); }
        }
        private static void Line(Graphics g, string color, float width, params float[] xy)
        {
            using (var path = Lines(xy)) Stroke(g, color, width, path);
        }
        private static void Circle(Graphics g, string fill, string stroke, float width, float x, float y, float r)
        {
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(x-r, y-r, 2*r, 2*r);
                Fill(g, fill, path);
                if (stroke != null) Stroke(g, stroke, width, path);
            }
        }
        private static void Tile(Graphics g, float edge, float radius, string fill, string stroke, float width)
        {
            using (var path = new GraphicsPath())
            {
                float d = radius * 2;
                path.AddArc(edge, edge, d, d, 180, 90);
                path.AddArc(64-edge-d, edge, d, d, 270, 90);
                path.AddArc(64-edge-d, 64-edge-d, d, d, 0, 90);
                path.AddArc(edge, 64-edge-d, d, d, 90, 90);
                path.CloseFigure();
                Fill(g, fill, path); Stroke(g, stroke, width, path);
            }
        }

        public static Image Draw(int size, bool about, bool dark)
        {
            var bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                string ink = dark ? "#F0F5F3" : "#0E1A24", sail = dark ? "#68D3B7" : "#1F7A6A";
                string tile = dark ? "#172D36" : "#FFFFFF", edge = dark ? "#638078" : "#899D96";
                if (size == 16)
                {
                    g.ScaleTransform(size/64f, size/64f);
                    Tile(g, 2, 12, dark ? "#182C34" : tile, dark ? "#5C7F78" : edge, 4);
                    g.ScaleTransform(4, 4);
                    ink = dark ? "#F4F6F5" : ink;
                    sail = dark ? "#5FD0B5" : sail;
                    Polygon(g, sail, 2,3, 7,3, 7,9, 2,9);
                    Line(g, ink, 1, 7.5f,2, 7.5f,10);
                    Polygon(g, sail, 8,3, 13,3, 8,7.5f);
                    Polygon(g, ink, 2,10, 11,10, 9.5f,13, 3.5f,13);
                    Circle(g, "#1F7A6A", dark ? "#182C34" : tile, 1, 10.5f,11.5f,4.5f);
                    if (about)
                    {
                        Line(g, "#FFFFFF", 1.7f, 10.5f,11, 10.5f,14);
                        Circle(g, "#FFFFFF", null, 0, 10.5f,8.7f,1);
                    }
                    else
                    {
                        Line(g, "#FFFFFF", 1.5f, 7.5f,11.5f, 13.5f,11.5f);
                        Line(g, "#FFFFFF", 1.5f, 11,9, 13.5f,11.5f, 11,14);
                    }
                }
                else
                {
                    g.ScaleTransform(size/64f, size/64f);
                    Tile(g, 1, 12, tile, edge, 2);
                    GraphicsState saved = g.Save();
                    g.TranslateTransform(-1, 1); g.ScaleTransform(.9f, .9f);
                    Line(g, ink, 2.8f, 32,9.5f, 32,45);
                    using (var left = new GraphicsPath())
                    {
                        left.AddLine(30.6f,14,14.5f,14);
                        left.AddBezier(14.5f,14,15.9f,22.2f,15.9f,30.2f,14.5f,38);
                        left.AddLine(14.5f,38,30.6f,38); left.CloseFigure(); Fill(g,sail,left);
                    }
                    using (var right = new GraphicsPath())
                    {
                        right.AddLine(33.4f,14,49.5f,14);
                        right.AddBezier(49.5f,14,48.1f,22.2f,48.1f,30.2f,49.5f,38);
                        right.AddLine(49.5f,38,33.4f,38); right.CloseFigure(); Stroke(g,sail,2.4f,right);
                    }
                    Line(g, sail, 2.4f, 33.4f,26, 48.7f,26);
                    Line(g, sail, 2.4f, 33.4f,14, 48.7f,26);
                    Line(g, sail, 2.4f, 33.4f,26, 49.5f,38);
                    Polygon(g, ink, 7,45, 57,45, 49.5f,54.5f, 14.5f,54.5f);
                    Circle(g, "#D98E2B", null, 0, 32,6.2f,2.8f);
                    g.Restore(saved);
                    Circle(g, "#1F7A6A", tile, 2, 47,47,15);
                    if (about)
                    {
                        Circle(g, "#FFFFFF", null, 0, 47,39,2.3f);
                        Line(g, "#FFFFFF", 4.5f, 47,45, 47,55);
                    }
                    else
                    {
                        Line(g, "#FFFFFF", 5, 37,47, 55,47);
                        Line(g, "#FFFFFF", 5, 48,40, 55,47, 48,54);
                    }
                }
            }
            return bmp;
        }
    }
}
