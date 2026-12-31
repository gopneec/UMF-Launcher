partial class Shell
{
    enum PaintTool { Brush, Fill, Eraser, Pick, Lighten, Darken }
    PaintTool paintTool;
    Color paintColor = Color.FromRgb(72, 174, 117);
    int intensity = 20;
    static string ColorKey(Color c) => $"{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
    static string HexRgb(Color c) => "#" + ColorKey(c)[2..];
    static int Transparency(Color c) => (int)Math.Round((255 - c.A) * 100 / 255.0);
    Color ReadPixel(int i)
    {
        var b = skin.Pixels; i *= 4; return Color.FromArgb(b[i + 3], b[i + 2], b[i + 1], b[i]);
    }
    static Color PaintResult(Color pixel, PaintTool tool, Color ink, int amount)
    {
        if (tool == PaintTool.Eraser) return Color.FromArgb(0, 0, 0, 0);
        if (tool is PaintTool.Brush or PaintTool.Fill) return ink;
        if (pixel.A == 0 || tool == PaintTool.Pick) return pixel;
        int target = tool == PaintTool.Lighten ? 255 : 0;
        byte Mix(byte value) => (byte)((value * (100 - amount) + target * amount + 50) / 100);
        return Color.FromArgb(pixel.A, Mix(pixel.R), Mix(pixel.G), Mix(pixel.B));
    }
    static DrawingBrush SampleBrush(Color color, bool split = true)
    {
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            var baseColor = Color.FromRgb(color.R, color.G, color.B);
            var checker = new DrawingGroup();
            using (var g = checker.Open())
            {
                g.DrawRectangle(B("A4A9A7"), null, new Rect(0, 0, 10, 10));
                g.DrawRectangle(B("606766"), null, new Rect(0, 0, 5, 5));
                g.DrawRectangle(B("606766"), null, new Rect(5, 5, 5, 5));
            }
            var box = new Rect(0, 0, split ? 32 : 180, 14 + (split ? 18 : 0));
            dc.DrawRectangle(new DrawingBrush(checker) { ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 10, 10), TileMode = TileMode.Tile }, null, box);
            if (split)
            {
                dc.DrawRectangle(new SolidColorBrush(color), null, box);
                dc.DrawGeometry(new SolidColorBrush(baseColor), null, Geometry.Parse("M0,0 L32,0 0,32 Z"));
                dc.DrawLine(new Pen(B("27302C"), .8), new Point(0, 32), new Point(32, 0));
            }
            else dc.DrawRectangle(new LinearGradientBrush(baseColor, Color.FromArgb(0, color.R, color.G, color.B), 0), null, box);
        }
        group.Freeze(); return new DrawingBrush(group) { Stretch = Stretch.Fill };
    }
    static Color HueColor(double hue, double saturation = 1, double value = 1, byte alpha = 255)
    {
        double h = hue / 60;
        byte Channel(int n)
        {
            double k = (n + h) % 6;
            return (byte)Math.Round(255 * value * (1 - saturation * Math.Clamp(Math.Min(k, 4 - k), 0, 1)));
        }
        return Color.FromArgb(alpha, Channel(5), Channel(3), Channel(1));
    }
    static Slider TrackSlider(int max, int value, string label)
    {
        var slider = new Slider
        {
            Minimum = 0,
            Maximum = max,
            Value = value,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
            SmallChange = 1,
            Style = (Style)Application.Current.FindResource("ColorTrack"),
            Margin = new(3, 0, 3, 0)
        };
        System.Windows.Automation.AutomationProperties.SetName(slider, label);
        return Tip(slider, label);
    }
    FrameworkElement PaintPanel(Action undo, out Action<Color> pick)
    {
        const double squareW = 158, squareH = 134;
        var tools = new UniformGrid { Rows = 1, Columns = 6 };
        var power = TrackSlider(100, intensity, "Сила осветления и затемнения за один мазок");
        power.Minimum = 1; power.Width = 152; power.Background = new LinearGradientBrush(Color.FromRgb(53, 56, 59), Colors.White, 0);
        var percent = T(intensity + "%", 14, Green, true); percent.Width = 43;
        power.ValueChanged += (_, _) => { intensity = (int)power.Value; percent.Text = intensity + "%"; };
        var strength = Row(T("Интенсивность", 14, Ink, true), power, percent);
        var help = T("", 13, Muted); help.TextTrimming = TextTrimming.CharacterEllipsis;
        var modeInfo = new Grid(); modeInfo.Children.Add(help); modeInfo.Children.Add(strength);
        void SetTool(PaintTool tool)
        {
            paintTool = tool;
            foreach (Button button in tools.Children) button.Background = (PaintTool)button.Tag == tool ? Accent() : Buttons.Value[0];
            bool shade = tool is PaintTool.Lighten or PaintTool.Darken;
            strength.Visibility = shade ? Visibility.Visible : Visibility.Hidden;
            help.Visibility = shade ? Visibility.Hidden : Visibility.Visible;
            help.Text = tool switch { PaintTool.Fill => "Залить смежные пиксели одного цвета", PaintTool.Eraser => "Стирает пиксели выбранного слоя", PaintTool.Pick => "Выберите пиксель для копирования цвета", _ => "Кисть заменяет цвет и прозрачность пикселя" };
        }
        string[] labels = ["Кисть", "Заливка", "Ластик", "Пипетка", "Осветлить", "Затемнить"];
        string[] hints = ["Рисуйте выбранным цветом", "Залить область на одной части тела, включая соседние грани", "Полностью убрать пиксель активного слоя", "Взять цвет и прозрачность с активного слоя", "Смешать цвет с белым, сохраняя прозрачность", "Смешать цвет с чёрным, сохраняя прозрачность"];
        foreach (PaintTool tool in Enum.GetValues<PaintTool>())
        {
            var b = Tip(Btn(labels[(int)tool], () => SetTool(tool)), hints[(int)tool]);
            b.Tag = tool; b.FontSize = 13; b.Padding = new(1, 7, 1, 8); tools.Children.Add(b);
        }
        SetTool(paintTool);
        var undoButton = Btn("↶  Отменить штрих", undo); undoButton.FontSize = 14;
        var pane = Stack(tools, Split(modeInfo, undoButton));
        var square = new Grid { Width = squareW, Height = squareH, Cursor = Cursors.Cross, ClipToBounds = true, Margin = new(3) };
        var hueBase = new Border(); square.Children.Add(hueBase);
        square.Children.Add(new Border { Background = new LinearGradientBrush(Colors.White, Color.FromArgb(0, 255, 255, 255), 0) });
        square.Children.Add(new Border { Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, 90) });
        var dot = new Grid { Width = 12, Height = 12, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left };
        dot.Children.Add(new System.Windows.Shapes.Ellipse { Stroke = Brushes.Black, StrokeThickness = 4 });
        dot.Children.Add(new System.Windows.Shapes.Ellipse { Stroke = Brushes.White, StrokeThickness = 2, Margin = new(1) });
        var pos = new TranslateTransform(); dot.RenderTransform = pos; square.Children.Add(dot);
        Tip(square, "По горизонтали — насыщенность, по вертикали — яркость");
        var hue = TrackSlider(360, 0, "Цветовой тон");
        var rainbow = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 0) };
        for (int i = 0; i <= 6; i++) rainbow.GradientStops.Add(new GradientStop(HueColor(60 * i), i / 6.0));
        hue.Background = rainbow;
        var panel = Stack(); panel.Width = 304;
        var swatch = Tip(new Border { Width = 35, Height = 35, Margin = new(3) }, "Слева сверху — цвет, справа снизу — с прозрачностью");
        var hex = Tip(Field("", 99), "HEX в формате #RRGGBB"); hex.MaxLength = 7;
        var palette = new WrapPanel();
        double h = 0, s = 0, v = 0;
        bool updating = false;
        var channels = new Slider[4]; var numbers = new TextBox[4];
        void Refresh(Color c, bool fromSquare = false, TextBox? origin = null)
        {
            if (updating) return;
            updating = true;
            paintColor = c;
            if (!fromSquare)
            {
                double high = Math.Max(c.R, Math.Max(c.G, c.B)), low = Math.Min(c.R, Math.Min(c.G, c.B)), delta = high - low;
                if (delta > 0) h = (360 + 60 * (high == c.R ? (c.G - c.B) / delta : high == c.G ? 2 + (c.B - c.R) / delta : 4 + (c.R - c.G) / delta)) % 360;
                s = high > 0 ? delta / high : 0; v = high / 255.0;
            }
            pos.X = s * (squareW - 12); pos.Y = (1 - v) * (squareH - 12);
            hueBase.Background = new SolidColorBrush(HueColor(h)); hue.Value = h;
            swatch.Background = SampleBrush(c);
            if (origin != hex) hex.Text = HexRgb(c);
            int[] values = [c.R, c.G, c.B, Transparency(c)];
            for (int i = 0; i < 4; i++)
            {
                channels[i].Value = values[i];
                if (numbers[i] != origin) numbers[i].Text = values[i].ToString();
                if (i == 3) { channels[i].Background = SampleBrush(c, false); continue; }
                Color End(byte a) => Color.FromRgb(i == 0 ? a : c.R, i == 1 ? a : c.G, i == 2 ? a : c.B);
                channels[i].Background = new LinearGradientBrush(End(0), End(255), 0);
            }
            updating = false;
        }
        void Pick(Color c) { Refresh(c); if (paintTool != PaintTool.Fill) SetTool(PaintTool.Brush); }
        pick = Pick;
        void SyncChannel(int i, int number, TextBox? origin = null)
        {
            if (updating) return;
            var c = paintColor;
            switch (i)
            {
                case 0: c.R = (byte)number; break;
                case 1: c.G = (byte)number; break;
                case 2: c.B = (byte)number; break;
                default: c.A = (byte)Math.Round(255 * (100 - number) / 100.0); break;
            }
            Refresh(c, i == 3, origin);
        }
        for (int i = 0; i < 4; i++)
        {
            int k = i, limit = k == 3 ? 100 : 255;
            string name = new[] { "Красный", "Зелёный", "Синий", "Прозрачность в процентах" }[i];
            var channel = channels[i] = TrackSlider(limit, 0, name);
            var input = numbers[i] = Tip(Field("", 51), name); input.MaxLength = 3; input.Padding = new(5, 3, 5, 4); input.Height = 29; input.TextAlignment = TextAlignment.Center;
            channel.ValueChanged += (_, _) => SyncChannel(k, (int)channel.Value);
            input.TextChanged += (_, _) => { if (!updating && int.TryParse(input.Text, out int n) && n >= 0 && n <= limit) SyncChannel(k, n, input); };
            input.LostKeyboardFocus += (_, _) => Refresh(paintColor, true);
            input.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Refresh(paintColor, true); input.SelectAll(); e.Handled = true; } };
            var label = T(new[] { "R", "G", "B", "Прозрачность" }[i], 14, new[] { "FF938C", "94EA90", "87BEFF", Ink }[i], true); label.Width = k == 3 ? 107 : 43;
            var unit = T(k == 3 ? "%" : "", 13, Muted); unit.Width = 14;
            var row = Split(channel, Row(input, unit)); DockPanel.SetDock(label, Dock.Left); row.Children.Insert(0, label);
            panel.Children.Add(row);
        }
        hex.TextChanged += (_, _) =>
        {
            if (updating || !Regex.IsMatch(hex.Text, @"^#?[0-9A-Fa-f]{6}$")) return;
            var c = (Color)ColorConverter.ConvertFromString("#" + hex.Text.TrimStart('#')); c.A = paintColor.A; Refresh(c, false, hex);
        };
        hex.LostKeyboardFocus += (_, _) => Refresh(paintColor, true);
        hue.ValueChanged += (_, _) => { if (updating) return; h = hue.Value; Refresh(HueColor(h, s, v, paintColor.A), true); };
        void Sample(Point p)
        {
            s = Math.Clamp((p.X - 6) / (squareW - 12), 0, 1); v = 1 - Math.Clamp((p.Y - 6) / (squareH - 12), 0, 1);
            Refresh(HueColor(h, s, v, paintColor.A), true);
        }
        square.MouseLeftButtonDown += (_, e) => { square.CaptureMouse(); Sample(e.GetPosition(square)); };
        square.MouseMove += (_, e) => { if (square.IsMouseCaptured) Sample(e.GetPosition(square)); };
        square.MouseLeftButtonUp += (_, _) => square.ReleaseMouseCapture();
        void SaveColors() { Store.Atomic(Palette, JsonSerializer.SerializeToUtf8Bytes(colors)); }
        void FillPalette()
        {
            palette.Children.Clear();
            foreach (var key in colors)
            {
                var c = (Color)ColorConverter.ConvertFromString("#" + key);
                var b = Tip(Btn("", () => Pick(c)), HexRgb(c) + "   ·   Прозрачность " + Transparency(c) + "%   ·   ПКМ — удалить");
                b.Background = SampleBrush(c); b.Width = b.Height = 32; b.Padding = new(0); b.Margin = new(3);
                b.MouseRightButtonUp += (_, e) => { e.Handled = true; try { colors.Remove(key); SaveColors(); FillPalette(); } catch (Exception ex) { Error(ex); } };
                palette.Children.Add(b);
            }
        }
        var add = Btn("+ В палитру", () => { var key = ColorKey(paintColor); if (!colors.Contains(key)) { colors.Add(key); SaveColors(); FillPalette(); } }, true);
        add.FontSize = 14;
        panel.Children.Add(Split(Row(swatch, hex), add));
        Refresh(paintColor); FillPalette();
        var left = Stack(square, hue);
        var preview = Split(panel, left); DockPanel.SetDock(left, Dock.Left);
        var paletteScroll = Scroll(palette); paletteScroll.MaxHeight = 82;
        var colorsBox = Stack(T("Цвет  ·  RGB", 17, Ink, true), preview, Split(T("Палитра", 15, Ink, true), T("ПКМ — удалить", 13, Muted)), paletteScroll);
        var result = Stack(Card(pane, PanelBg, 9), Card(colorsBox, PanelBg, 11)); result.Width = 508; return result;
    }
}
