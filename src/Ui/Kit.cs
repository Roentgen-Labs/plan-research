using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace PlanResearch.Ui
{
    /// <summary>Colours and small parts of the window. Everything is built in code, so that each program stays one single file.</summary>
    internal static class Kit
    {
        public static readonly Brush Page = Of(0xF5F6F8), White = Of(0xFFFFFF), Border = Of(0xD0D4DA), Soft = Of(0xE9ECF0), Ink = Of(0x1E2228), Muted = Of(0x5C6470), Accent = Of(0x1B5EA8), Bad = Of(0x9B1C1C), Good = Of(0x1B6B3A);

        private static readonly Dictionary<int, Brush> Made = new Dictionary<int, Brush>();

        public static Brush Of(int rgb)
        {
            Brush b;
            if (Made != null && Made.TryGetValue(rgb, out b)) return b;
            b = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
            b.Freeze();
            if (Made != null) Made[rgb] = b;
            return b;
        }

        /// <summary>A path without the folder it lies in: short enough to be read, and a picture of the window does not show whose computer it is.</summary>
        public static string Within(string path, string folder)
        {
            if (string.IsNullOrEmpty(folder)) return path;
            string f = folder.TrimEnd('\\') + "\\";
            return path.StartsWith(f, StringComparison.OrdinalIgnoreCase) ? path.Substring(f.Length) : path;
        }

        public static TextBlock Text(string s, double size = 13, bool bold = false, Brush ink = null, double below = 0)
        {
            return new TextBlock
            {
                Text = s ?? "", FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Foreground = ink ?? Ink,
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, below)
            };
        }

        public static StackPanel Column(params UIElement[] parts) { return Stack(Orientation.Vertical, parts); }

        public static StackPanel Row(params UIElement[] parts) { return Stack(Orientation.Horizontal, parts); }

        private static StackPanel Stack(Orientation o, UIElement[] parts)
        {
            var p = new StackPanel { Orientation = o };
            foreach (UIElement e in parts) if (e != null) p.Children.Add(e);
            return p;
        }

        public static T At<T>(T e, double left = 0, double top = 0, double right = 0, double bottom = 0) where T : FrameworkElement
        {
            e.Margin = new Thickness(left, top, right, bottom);
            return e;
        }

        /// <summary>A white card with a coloured bar at its left side.</summary>
        public static Border Card(UIElement content, int bar)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(new Border { Background = Of(bar), CornerRadius = new CornerRadius(4, 0, 0, 4) });
            var inner = new Border { Padding = new Thickness(14, 10, 14, 12), Child = content };
            Grid.SetColumn(inner, 1);
            g.Children.Add(inner);
            return new Border { Background = White, BorderBrush = Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 0, 8), Child = g };
        }

        public static Border Note(string text, int paper, int ink)
        {
            return new Border { Background = Of(paper), CornerRadius = new CornerRadius(4), Padding = new Thickness(12, 7, 12, 7), Margin = new Thickness(0, 0, 0, 6), Child = Text(text, 12.5, false, Of(ink)) };
        }

        // ------------------------------------------------------------ buttons

        private static readonly Style Plain = ButtonStyle(typeof(Button), White, Ink, Border, Of(0xEEF3F9)), Main = ButtonStyle(typeof(Button), Accent, White, Accent, Of(0x164D8A)), Flat = LinkStyle();

        private static Style ButtonStyle(Type type, Brush back, Brush ink, Brush line, Brush over)
        {
            var st = new Style(type);
            st.Setters.Add(new Setter(Control.BackgroundProperty, back));
            st.Setters.Add(new Setter(Control.ForegroundProperty, ink));
            st.Setters.Add(new Setter(Control.BorderBrushProperty, line));
            st.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
            st.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 5, 12, 6)));
            st.Setters.Add(new Setter(Control.FontSizeProperty, 12.5));
            st.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
            st.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, null));
            st.Setters.Add(new Setter(Control.TemplateProperty, Template(type, 4)));
            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Control.BackgroundProperty, over));
            st.Triggers.Add(hover);
            var focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
            focus.Setters.Add(new Setter(Control.BorderBrushProperty, Ink));
            st.Triggers.Add(focus);
            var off = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            off.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45));
            st.Triggers.Add(off);
            return st;
        }

        private static Style LinkStyle()
        {
            var st = new Style(typeof(Button), ButtonStyle(typeof(Button), Brushes.Transparent, Accent, Brushes.Transparent, Of(0xE4EEF9)));
            st.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(6, 3, 6, 4)));
            return st;
        }

        private static ControlTemplate Template(Type type, double corner, bool stretch = false)
        {
            var b = new FrameworkElementFactory(typeof(Border));
            b.SetValue(System.Windows.Controls.Border.CornerRadiusProperty, new CornerRadius(corner));
            b.SetBinding(System.Windows.Controls.Border.BackgroundProperty, Parent("Background"));
            b.SetBinding(System.Windows.Controls.Border.BorderBrushProperty, Parent("BorderBrush"));
            b.SetBinding(System.Windows.Controls.Border.BorderThicknessProperty, Parent("BorderThickness"));
            b.SetBinding(System.Windows.Controls.Border.PaddingProperty, Parent("Padding"));
            var c = new FrameworkElementFactory(typeof(ContentPresenter));
            c.SetValue(FrameworkElement.HorizontalAlignmentProperty, stretch ? HorizontalAlignment.Stretch : HorizontalAlignment.Center);
            c.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            b.AppendChild(c);
            return new ControlTemplate(type) { VisualTree = b };
        }

        private static System.Windows.Data.Binding Parent(string path)
        {
            return new System.Windows.Data.Binding(path) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) };
        }

        private static Button Make(string label, Action click, Style style)
        {
            var b = new Button { Content = label, Style = style, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            b.Click += (s, e) => click();
            return b;
        }

        public static Button Button(string label, Action click) { return Make(label, click, Plain); }

        public static Button MainButton(string label, Action click) { return Make(label, click, Main); }

        public static Button Link(string label, Action click) { return Make(label, click, Flat); }

        private static readonly Style Wide = RowStyle();

        private static Style RowStyle()
        {
            var st = new Style(typeof(Button), ButtonStyle(typeof(Button), White, Ink, Brushes.Transparent, Of(0xF3F6FA)));
            st.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 6, 8, 7)));
            st.Setters.Add(new Setter(Control.TemplateProperty, Template(typeof(Button), 4, true)));
            return st;
        }

        /// <summary>A whole row that can be chosen; the chosen one stands on blue.</summary>
        public static Button RowButton(UIElement content, bool chosen, Action click)
        {
            Button b = Make(null, click, Wide);
            b.Content = content;
            b.Margin = new Thickness(0, 0, 0, 2);
            if (chosen) { b.Background = Of(0xE4EEF9); b.BorderBrush = Accent; }
            return b;
        }

        public static TextBox Input(string text, double width)
        {
            return new TextBox { Text = text ?? "", Width = width, FontSize = 13, Padding = new Thickness(5, 4, 5, 4), BorderBrush = Border, Foreground = Ink, Background = White, VerticalContentAlignment = VerticalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        }

        public static ComboBox Choice(IEnumerable<string> items, string chosen, double width, Action<string> changed)
        {
            var c = new ComboBox { Width = width, FontSize = 12.5, Padding = new Thickness(6, 4, 6, 4), VerticalAlignment = VerticalAlignment.Center };
            foreach (string i in items) c.Items.Add(i);
            c.SelectedItem = chosen;
            c.SelectionChanged += (s, e) => { if (c.SelectedItem != null) changed((string)c.SelectedItem); };
            return c;
        }

        public static CheckBox Tick(string label, bool on, Action<bool> changed)
        {
            var c = new CheckBox { Content = Text(label, 12.5), IsChecked = on, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 0, 4) };
            c.Click += (s, e) => changed(c.IsChecked == true);
            return c;
        }

        /// <summary>A text field of several lines.</summary>
        public static TextBox Lines(string text, double height)
        {
            TextBox t = Input(text, double.NaN);
            t.AcceptsReturn = true;
            t.Height = height;
            t.TextWrapping = TextWrapping.Wrap;
            t.VerticalContentAlignment = VerticalAlignment.Top;
            t.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            return t;
        }

        // ------------------------------------------------------------ tables

        /// <summary>
        /// A plain table. The first row holds the headings. Columns are as wide as their text and the last one takes the rest; for long
        /// texts give shares instead, which always fit the window.
        /// </summary>
        public static Grid Table(List<string[]> rows, params double[] shares)
        {
            var g = new Grid();
            int n = rows[0].Length;
            for (int i = 0; i < n; i++)
                g.ColumnDefinitions.Add(shares.Length == n ? new ColumnDefinition { Width = new GridLength(shares[i], GridUnitType.Star) }
                                      : new ColumnDefinition { Width = i == n - 1 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto, MaxWidth = i == n - 1 ? double.PositiveInfinity : 240 });
            for (int r = 0; r < rows.Count; r++)
            {
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var back = new Border { BorderBrush = Soft, BorderThickness = new Thickness(0, 0, 0, 1) };
                Grid.SetRow(back, r);
                Grid.SetColumnSpan(back, n);
                g.Children.Add(back);
                for (int i = 0; i < rows[r].Length && i < n; i++)
                {
                    TextBlock t = At(Text(rows[r][i], 12.5, r == 0, r == 0 ? Muted : Ink), 6, 4, 11, 4);
                    Grid.SetRow(t, r);
                    Grid.SetColumn(t, i);
                    g.Children.Add(t);
                }
            }
            return g;
        }

        public static ScrollViewer Scroll(UIElement content)
        {
            // The space around belongs to the content, so that the page scrolls right up to the edge.
            return new ScrollViewer { Content = new Border { Padding = new Thickness(18, 14, 18, 14), Child = content }, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
        }
    }

    /// <summary>Two parts side by side when there is room, else one below the other. The second one has a fixed width beside the first.</summary>
    internal sealed class Beside : Panel
    {
        private const double Gap = 16;
        private readonly double second, least;

        public Beside(UIElement first, UIElement other, double secondWidth, double leastFirst)
        {
            second = secondWidth;
            least = leastFirst;
            if (first != null) Children.Add(first);
            if (other != null) Children.Add(other);
        }

        private bool Fits(double w) { return Children.Count == 2 && w >= least + Gap + second; }

        protected override Size MeasureOverride(Size room)
        {
            double w = double.IsInfinity(room.Width) ? least + Gap + second : room.Width, h = 0;
            for (int i = 0; i < Children.Count; i++)
            {
                double mine = !Fits(w) ? w : i == 0 ? w - Gap - second : second;
                Children[i].Measure(new Size(mine, double.PositiveInfinity));
                double t = Children[i].DesiredSize.Height;
                h = Fits(w) ? Math.Max(h, t) : h + t + (i > 0 && t > 0 ? 10 : 0);
            }
            return new Size(w, h);
        }

        protected override Size ArrangeOverride(Size size)
        {
            double y = 0;
            for (int i = 0; i < Children.Count; i++)
            {
                double t = Children[i].DesiredSize.Height;
                if (Fits(size.Width)) Children[i].Arrange(i == 0 ? new Rect(0, 0, size.Width - Gap - second, size.Height) : new Rect(size.Width - second, 0, second, size.Height));
                else { if (i > 0 && t > 0) y += 10; Children[i].Arrange(new Rect(0, y, size.Width, t)); y += t; }
            }
            return size;
        }
    }
}
