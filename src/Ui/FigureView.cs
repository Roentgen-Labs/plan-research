using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PlanResearch.Core;

namespace PlanResearch.Ui
{
    /// <summary>Shows a picture and explains the place under the mouse.</summary>
    internal sealed class FigureView : FrameworkElement
    {
        private static readonly Typeface Plain = new Typeface(new FontFamily("Arial"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), Strong = new Typeface(new FontFamily("Arial"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        private readonly Figure figure;
        private readonly double scale;
        private readonly ToolTip tip = new ToolTip { Placement = PlacementMode.Relative, FontSize = 12.5 };
        private Spot over;

        public FigureView(Figure f, double scale = 1.15)
        {
            figure = f;
            this.scale = scale;
            Width = f.W * scale;
            Height = f.H * scale;
            HorizontalAlignment = HorizontalAlignment.Left;
            tip.PlacementTarget = this;
            MouseMove += (s, e) => Move(e.GetPosition(this));
            MouseLeave += (s, e) => { over = null; tip.IsOpen = false; };
            Unloaded += (s, e) => tip.IsOpen = false;
        }

        private void Move(Point p)
        {
            double x = p.X / scale, y = p.Y / scale;
            // The smallest part under the mouse is the one that is meant.
            Spot now = figure.Spots.Where(s => x >= s.X && x <= s.X + s.W && y >= s.Y && y <= s.Y + s.H).OrderBy(s => s.W * s.H).ThenBy(s => Math.Abs(s.X + s.W / 2 - x) + Math.Abs(s.Y + s.H / 2 - y)).FirstOrDefault();
            if (now == null) { over = null; tip.IsOpen = false; return; }
            tip.HorizontalOffset = p.X + 16;
            tip.VerticalOffset = p.Y + 16;
            if (now == over) return;
            over = now;
            tip.Content = now.Text;
            tip.IsOpen = true;
        }

        protected override void OnRender(DrawingContext d)
        {
            d.PushTransform(new ScaleTransform(scale, scale));
            Draw(figure, d);
            d.Pop();
        }

        public static void Draw(Figure f, DrawingContext d)
        {
            d.DrawRectangle(Brushes.White, null, new Rect(0, 0, f.W, f.H));
            foreach (Mark m in f.Marks)
            {
                Brush fill = m.Fill == null ? null : Colour(m.Fill);
                Pen pen = null;
                if (m.Stroke != null)
                {
                    pen = new Pen(Colour(m.Stroke), m.Width) { LineJoin = PenLineJoin.Round };
                    if (m.Dashed) pen.DashStyle = new DashStyle(new[] { 6 / m.Width, 4 / m.Width }, 0);
                    if (m.Dashed) pen.DashCap = PenLineCap.Flat;
                }
                if (m.Opacity < 1) d.PushOpacity(m.Opacity);
                if (m.Text != null)
                {
#pragma warning disable 618
                    var t = new FormattedText(m.Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, m.Bold ? Strong : Plain, m.Size, fill);
#pragma warning restore 618
                    double x = m.X[0], y = m.Y[0], left = m.Align == Side.Left ? 0 : m.Align == Side.Middle ? -t.WidthIncludingTrailingWhitespace / 2 : -t.WidthIncludingTrailingWhitespace;
                    if (m.Upright) d.PushTransform(new RotateTransform(-90, x, y));
                    d.DrawText(t, new Point(x + left, y - t.Baseline));
                    if (m.Upright) d.Pop();
                }
                else if (m.Radius > 0) d.DrawEllipse(fill, pen, new Point(m.X[0], m.Y[0]), m.Radius, m.Radius);
                else
                {
                    var g = new StreamGeometry();
                    using (StreamGeometryContext c = g.Open())
                    {
                        c.BeginFigure(new Point(m.X[0], m.Y[0]), m.Closed, m.Closed);
                        c.PolyLineTo(Enumerable.Range(1, m.X.Length - 1).Select(i => new Point(m.X[i], m.Y[i])).ToList(), pen != null, true);
                    }
                    g.Freeze();
                    d.DrawGeometry(fill, pen, g);
                }
                if (m.Opacity < 1) d.Pop();
            }
        }

        private static Brush Colour(string hex) { return Kit.Of(int.Parse(hex.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture)); }

        /// <summary>PNG at 600 dots per inch; a picture of 680 units is 18 cm wide, two columns of a journal.</summary>
        public static byte[] Png(Figure f, double dpi = 600) { return Encode(Bitmap(f, dpi)); }

        /// <summary>The picture as points. It is frozen, so that another thread may pack it.</summary>
        public static BitmapSource Bitmap(Figure f, double dpi = 600)
        {
            var v = new DrawingVisual();
            using (DrawingContext d = v.RenderOpen()) Draw(f, d);
            var b = new RenderTargetBitmap((int)Math.Ceiling(f.W * dpi / 96), (int)Math.Ceiling(f.H * dpi / 96), dpi, dpi, PixelFormats.Pbgra32);
            b.Render(v);
            b.Freeze();
            return b;
        }

        public static byte[] Encode(BitmapSource b)
        {
            var e = new PngBitmapEncoder();
            var plain = new FormatConvertedBitmap(b, PixelFormats.Bgr24, null, 0);
            plain.Freeze();
            e.Frames.Add(BitmapFrame.Create(plain));
            using (var m = new MemoryStream()) { e.Save(m); return m.ToArray(); }
        }
    }
}
