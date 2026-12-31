partial class Shell
{
    static int theme;
    static string custom = "";
    static Brush CustomBrush()
    {
        var c = (Color)ColorConverter.ConvertFromString("#" + custom);
        var scale = Math.Min(1, 110 / Math.Max(1, c.R * .21 + c.G * .72 + c.B * .07));
        return new SolidColorBrush(Color.FromRgb((byte)(c.R * scale), (byte)(c.G * scale), (byte)(c.B * scale)));
    }
    static string Tone(string hex) => (theme, hex) switch
    {
        (1, Dark) => "0F1825",
        (1, PanelBg) => "1E2C42",
        (1, "22372C") => "203B55",
        (2, Dark) => "1D1220",
        (2, PanelBg) => "322238",
        (2, "22372C") => "432A45",
        _ => hex
    };
    static Brush Accent() => custom != "" ? CustomBrush() : theme switch { 1 => Texture("22649F"), 2 => Texture("963E78"), _ => Buttons.Value[1] };
    void ApplyTheme()
    {
        theme = prefs.Theme; custom = Regex.IsMatch(prefs.AccentColor ?? "", "^[A-Fa-f0-9]{6}$") ? prefs.AccentColor! : ""; Background = B(Tone(Dark));
        ColorCaption(this);
        if (Content is Grid grid && grid.Children[0] is DockPanel panel) panel.Background = Texture(Dark);
        status.Foreground = B(theme switch { 1 => "86D7FF", 2 => "FF9DD7", _ => Green });
    }
    static Canvas BrandMark()
    {
        var canvas = new Canvas { Width = 64, Height = 64 };
        canvas.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M32,0 60,16 50,22 32,12 14,22 4,16 Z"), Fill = B("ABFFCC") });
        canvas.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M4,16 14,22 14,42 32,52 32,64 4,48 Z"), Fill = B("43DF95") });
        canvas.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M60,16 50,22 50,42 32,52 32,64 60,48 Z"), Fill = B("1CA578") });
        canvas.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M20,24 28,20 28,36 32,39 36,36 36,20 44,24 44,40 32,47 20,40 Z"), Fill = B("E5FFF3") });
        return canvas;
    }
    static UIElement Logo()
    {
        var canvas = BrandMark();
        var spin = new RotateTransform();
        var mark = new Viewbox { Width = 40, Height = 40, Child = canvas, RenderTransformOrigin = new(.5, .5), RenderTransform = spin, ToolTip = "Universal Minecraft Features" };
        mark.MouseEnter += (_, _) => { if (SystemParameters.ClientAreaAnimation) spin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(-60, 0, TimeSpan.FromMilliseconds(440)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = .55 }, FillBehavior = FillBehavior.Stop }); };
        return mark;
    }
    static string WallPath => Path.Combine(Store.Home, "wallpaper.img");
    static BitmapImage BackgroundFile(string path)
    {
        if (new FileInfo(path).Length > 25000000) throw new Exception("Выберите изображение до 25 МБ.");
        using var stream = File.OpenRead(path);
        var img = new BitmapImage(); img.BeginInit(); img.CacheOption = BitmapCacheOption.OnLoad; img.DecodePixelWidth = 1672; img.StreamSource = stream; img.EndInit(); img.Freeze(); return img;
    }
    UIElement Appearance()
    {
        void Set(Preferences p) { SavePrefs(p); ApplyTheme(); ShowPage(3); }
        var choices = Row();
        foreach (var (id, name) in new[] { (0, "Изумруд"), (1, "Лазурит"), (2, "Аметист") })
        {
            var b = Btn((prefs.Theme == id ? "✓  " : "") + name, () => Set(prefs with { Theme = id, AccentColor = "" }));
            b.Background = Texture(new[] { "237739", "22649F", "963E78" }[id]); choices.Children.Add(b);
        }
        var color = Field(custom == "" ? "#3686BF" : "#" + custom, 98); color.MaxLength = 7;
        choices.Children.Add(color);
        choices.Children.Add(Btn("Цвет кнопок", () =>
        {
            var hex = color.Text.Trim().TrimStart('#');
            if (!Regex.IsMatch(hex, "^[A-Fa-f0-9]{6}$")) throw new Exception("Укажите цвет в формате #3686BF");
            Set(prefs with { AccentColor = hex });
        }, true));
        var choose = Btn("Свой фон", () =>
        {
            var d = new UmfOpenFile { Filter = "PNG, JPEG |*.jpg;*.jpeg;*.png" };
            if (d.ShowDialog() != true) return;
            _ = BackgroundFile(d.FileName); Store.Atomic(WallPath, File.ReadAllBytes(d.FileName));
            SavePrefs(prefs with { Wallpaper = true }); ShowPage(4);
        });
        var effects = Tip(new CheckBox { Content = "Пиксельные частицы при запуске, установке и удалении", IsChecked = !prefs.HideParticles, Foreground = B(Ink), Margin = new(4, 8, 4, 4) }, "Эффекты учитывают настройку анимаций Windows.");
        effects.Click += (_, _) =>
        {
            try { SavePrefs(prefs with { HideParticles = effects.IsChecked != true }); if (prefs.HideParticles) particles.Stop(); }
            catch (Exception ex) { effects.IsChecked = !prefs.HideParticles; Error(ex); }
        };
        var skip = new CheckBox { Content = "Пропускать заставку при запуске", IsChecked = prefs.SkipIntro, Foreground = B(Ink), Margin = new(4, 8, 4, 4) };
        skip.Click += (_, _) =>
        {
            try { SavePrefs(prefs with { SkipIntro = skip.IsChecked == true }); }
            catch (Exception ex) { skip.IsChecked = prefs.SkipIntro; Error(ex); }
        };
        return Card(Stack(T("Оформление", 18, Ink, true), Split(choices, Row(choose, Btn("Вернуть фон", () => Set(prefs with { Wallpaper = false })))), effects, skip));
    }
}
