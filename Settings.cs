partial class Shell
{
    static void Appear(UIElement target, int delay = 0)
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        var anim = new DoubleAnimation(.35, 1, TimeSpan.FromMilliseconds(185)) { BeginTime = TimeSpan.FromMilliseconds(delay), FillBehavior = FillBehavior.Stop };
        target.BeginAnimation(OpacityProperty, anim);
    }
    static void Hover(FrameworkElement element)
    {
        var zoom = new ScaleTransform(); element.RenderTransformOrigin = new Point(.5, .5); element.RenderTransform = zoom;
        void Scale(double to)
        {
            if (!SystemParameters.ClientAreaAnimation) return;
            var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(175)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty, a); zoom.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }
        element.MouseEnter += (_, _) => Scale(1.055); element.MouseLeave += (_, _) => Scale(1);
    }
    static Button IconButton(string glyph, string label, Action action, bool gear = false)
    {
        var b = Btn("", action); var icon = T(glyph, 19, Ink); icon.FontFamily = new("Segoe MDL2 Assets");
        b.Content = Row(icon, T(label, 14, Ink, true)); b.ToolTip = label;
        if (!gear) Hover(icon);
        else
        {
            var rotate = new RotateTransform(); icon.RenderTransform = rotate; icon.RenderTransformOrigin = new(.5, .5);
            b.MouseEnter += (_, _) => { if (SystemParameters.ClientAreaAnimation) rotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 120, TimeSpan.FromMilliseconds(420)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); };
        }
        return b;
    }
    static void CopyGame(string source, string target)
    {
        var from = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
        var to = Path.TrimEndingDirectorySeparator(Path.GetFullPath(target));
        if ((to + "\\").StartsWith(from + "\\", StringComparison.OrdinalIgnoreCase) || Directory.EnumerateFileSystemEntries(to).Any())
            throw new Exception("Выберите пустую папку за пределами текущей папки игры.");
        void CopyFolder(string src, string dest)
        {
            if (!Directory.Exists(src)) return;
            if (File.GetAttributes(src).HasFlag(FileAttributes.ReparsePoint)) throw new Exception("Обнаружена ссылка на папку. Копирование прервано.");
            Directory.CreateDirectory(dest);
            foreach (string file in Directory.EnumerateFiles(src))
            {
                if (File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint)) throw new Exception("Обнаружена ссылка на файл.");
                File.Copy(file, Path.Combine(dest, Path.GetFileName(file)));
            }
            foreach (string sub in Directory.EnumerateDirectories(src)) CopyFolder(sub, Path.Combine(dest, Path.GetFileName(sub)));
        }
        foreach (var name in new[] { "packs", "shared", "cache" }) CopyFolder(Path.Combine(from, name), Path.Combine(to, name));
    }
    void ChangeRoot()
    {
        if (Directory.EnumerateDirectories(Store.Packs).Any(SessionStats.Running)) throw new Exception("Сначала закройте игру."); var dialog = new UmfFolder { Title = "Выберите пустую папку для Minecraft" };
        if (dialog.ShowDialog() != true) return; var path = dialog.FolderName;
        if (!Confirm("Закройте Minecraft. Скопировать сборки, миры, библиотеки и кеш в выбранную папку? Исходные файлы останутся на месте.\n" + path)) return;
        Run(async () =>
        {
            status.Text = "Копирую файлы игры…";
            await Task.Run(() => CopyGame(Store.Root, path));
            var newDir = Path.Combine(path, "packs", Path.GetFileName(dir));
            var updated = Store.Read(Path.Combine(newDir, "pack.json"));
            SavePrefs(prefs with { Root = path }); Store.RootOverride = path; dir = newDir; pack = updated; ShowPage(3);
        });
    }
    UIElement Settings()
    {
        var keep = new CheckBox { Content = "Оставлять лаунчер открытым после запуска игры", Foreground = B(Ink), Margin = new(5, 9, 5, 9), IsChecked = !prefs.CloseAfterLaunch };
        keep.Click += (_, _) => { try { SavePrefs(prefs with { CloseAfterLaunch = keep.IsChecked != true }); Appear(keep); } catch (Exception ex) { keep.IsChecked = !prefs.CloseAfterLaunch; Error(ex); } };
        var ram = Field(memory.ToString(), 86);
        var slider = new Slider { Minimum = 1024, Maximum = Math.Max(16384, memory), TickFrequency = 512, IsSnapToTickEnabled = true, Value = memory, Width = 230, VerticalAlignment = VerticalAlignment.Center, Margin = new(8) };
        slider.ValueChanged += (_, _) => ram.Text = ((int)slider.Value).ToString();
        var path = T(Store.Root, 14, Muted); path.ToolTip = Store.Root;
        return Card(Stack(T("Настройки игры", 18, Ink, true), keep, Row(T("Лимит Java, МБ"), slider, ram, Btn("Сохранить", () =>
        {
            if (!int.TryParse(ram.Text, out var mb) || mb < 1024 || mb > 65536) throw new Exception("Допустимый лимит от 1024 до 65536 МБ.");
            SavePrefs(prefs with { Ram = mb }); memory = mb; ShowPage(3); status.Text = "Лимит сохранён • " + mb + " МБ";
        }, true)), path, Row(IconButton("\uE838", "Открыть папку игры", () => OpenFolder(Store.Root)), IconButton("\uE8B7", "Изменить папку игры", ChangeRoot), IconButton("\uE838", "Папка сборки", () => Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true })))));
    }
}
