global using System.Windows;
global using System.Windows.Media.Animation;
global using System.Windows.Controls;
global using System.Windows.Media;
global using System.Windows.Input;
global using Microsoft.Win32;
global using System.Diagnostics;
global using System.Windows.Controls.Primitives;
global using System.Windows.Media.Imaging;
partial class Shell : Window
{
    public static Brush B(string hex) => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#" + hex));
    const string Green = "75DD68", PanelBg = "292929", Muted = "A2B0B9", Ink = "E9EFF1", Dark = "171717";
    static TextBlock T(string s, double size = 15, string color = Ink, bool bold = false) => new() { Text = s, FontSize = size, Foreground = B(color), FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new(3, 5, 3, 5) };
    static StackPanel Stack(params UIElement[] items) { var p = new StackPanel(); foreach (var i in items) p.Children.Add(i); return p; }
    static StackPanel Row(params UIElement[] items) { var p = Stack(items); p.Orientation = Orientation.Horizontal; return p; }
    static readonly Dictionary<string, Brush> tiles = new();
    static Brush Texture(string hex)
    {
        hex = Tone(hex); if (tiles.TryGetValue(hex, out var ready)) return ready;
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
        {
            dc.DrawRectangle(B(hex), null, new Rect(0, 0, 96, 96));
            var random = new Random(40);
            for (int i = 0; i < 42; i++) dc.DrawRectangle(new SolidColorBrush(i % 2 == 0 ? Color.FromArgb(4, 255, 255, 255) : Color.FromArgb(19, 0, 0, 0)), null, new Rect(random.Next(15) * 6, random.Next(16) * 6, random.Next(1, 3) * 6, 6));
        }
        var brush = new DrawingBrush(drawing) { ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 96, 96), TileMode = TileMode.Tile };
        brush.Freeze(); return tiles[hex] = brush;
    }
    static Border Card(UIElement child, string color = PanelBg, int pad = 14) => new() { Background = Texture(color), CornerRadius = new(1), Padding = new(pad), Child = child, Margin = new(0, 5, 0, 5) };
    static TextBox Field(string s, int w)
    {
        var field = new TextBox { Text = s, Width = w, Background = B("393939"), Foreground = B(Ink), CaretBrush = B(Green), Padding = new(10, 8, 10, 8), BorderThickness = new(0), Margin = new(3), VerticalContentAlignment = VerticalAlignment.Center };
        var menu = new ContextMenu();
        void Entry(string label, RoutedUICommand command, string shortcut) => menu.Items.Add(new MenuItem { Header = label, Command = command, CommandTarget = field, InputGestureText = shortcut });
        Entry("Отменить", ApplicationCommands.Undo, "Ctrl+Z");
        Entry("Вырезать", ApplicationCommands.Cut, "Ctrl+X");
        Entry("Копировать", ApplicationCommands.Copy, "Ctrl+C");
        Entry("Вставить", ApplicationCommands.Paste, "Ctrl+V");
        Entry("Выделить всё", ApplicationCommands.SelectAll, "Ctrl+A");
        field.ContextMenu = menu;
        return field;
    }
    static readonly Lazy<FontFamily> Rounded = new(() => new FontFamily(new Uri("pack://application:,,,/"), "./#Nunito"));
    static readonly Lazy<Brush[]> Buttons = new(() => Enumerable.Range(0, 3).Select(i =>
    {
        var brush = new ImageBrush(new BitmapImage(new Uri($"pack://application:,,,/button{i}.png"))) { Stretch = Stretch.Fill }; brush.Freeze(); return (Brush)brush;
    }).ToArray());
    static Button Btn(string label, Action action, bool accent = false)
    {
        var b = new Button { Content = label, FontFamily = new("Segoe UI Semibold"), FontSize = 15, Background = accent ? Accent() : Buttons.Value[0], Foreground = B(Ink), Cursor = Cursors.Hand, Margin = new(3), Padding = new(10, 7, 10, 9), FontWeight = FontWeights.SemiBold, BorderThickness = new(0) };
        var frame = new FrameworkElementFactory(typeof(Border)); frame.SetValue(Border.CornerRadiusProperty, new CornerRadius(1));
        frame.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        frame.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(BorderBrushProperty));
        frame.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(BorderThicknessProperty));
        frame.SetValue(Border.PaddingProperty, new TemplateBindingExtension(PaddingProperty));
        var content = new FrameworkElementFactory(typeof(ContentPresenter)); content.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center); frame.AppendChild(content);
        content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        b.Template = new ControlTemplate(typeof(Button)) { VisualTree = frame };
        RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.NearestNeighbor);
        var lift = new TranslateTransform(); b.RenderTransform = lift;
        void Move(double y) { if (SystemParameters.ClientAreaAnimation) lift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(y, TimeSpan.FromMilliseconds(95)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } }); }
        Brush? saved = null;
        b.MouseEnter += (_, _) => { Move(-1.5); if (Buttons.Value.Contains(b.Background)) { saved = b.Background; b.Background = Buttons.Value[2]; } };
        b.MouseLeave += (_, _) => { Move(0); if (saved != null && b.Background == Buttons.Value[2]) b.Background = saved; saved = null; };
        b.PreviewMouseLeftButtonDown += (_, _) => Move(1.5); b.PreviewMouseLeftButtonUp += (_, _) => Move(b.IsMouseOver ? -1.5 : 0);
        b.Click += (_, _) => { try { action(); } catch (Exception e) { Error(e); } }; return b;
    }
    static DockPanel Split(UIElement left, UIElement right)
    {
        var d = new DockPanel(); DockPanel.SetDock(right, Dock.Right); d.Children.Add(right); d.Children.Add(left); return d;
    }
    static ScrollViewer Scroll(UIElement e) => new() { Content = e, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };


    readonly TextBlock status = T("", 13, Green);
    ContentControl body = new();
    readonly Grid pageHost = new() { ClipToBounds = true };
    readonly DockPanel launcherPanel;
    readonly StackPanel headerBrand;
    readonly StackPanel menu = Row();
    readonly string[] pages = ["Сборки", "Моды", "Скины", "Настройки", "Играть", "Редактор", "Шейдеры", "Текстурпаки"];
    int current; bool busy;
    Pack pack = null!; string dir = "";
    void Report(string s) => Dispatcher.InvokeAsync(() => { if (busy) status.Text = s; });
    async void Run(Func<Task> action, bool quiet = false)
    {
        if (busy) return;
        busy = true; launcherPanel.IsEnabled = false; if (!quiet) status.Text = "Работаю…";
        try { await action(); if (!quiet) status.Text = ""; }
        catch (Exception e) { status.Text = "Операция прервана"; Error(e); }
        finally { busy = false; launcherPanel.IsEnabled = true; }
    }
    public Shell(bool showIntro = false)
    {
        Title = "UMF Launcher " + typeof(Shell).Assembly.GetName().Version!.ToString(2); Width = 1180; Height = 830; MinWidth = 1060; MinHeight = 710; WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = B(Dark); FontFamily = Rounded.Value; FontSize = 15;
        SourceInitialized += (_, _) => ColorCaption(this);
        LoadPrefs(); ApplyTheme(); Directory.CreateDirectory(Store.Packs);
        var first = !string.IsNullOrEmpty(prefs.PackId) && Path.GetFileName(prefs.PackId) == prefs.PackId && prefs.PackId is not ("." or "..")
            ? Path.Combine(Store.Packs, prefs.PackId, "pack.json") : null;
        if (!File.Exists(first)) first = Directory.EnumerateDirectories(Store.Packs).Select(d => Path.Combine(d, "pack.json")).Where(File.Exists).MaxBy(File.GetLastWriteTimeUtc);
        if (first == null) Create(new("Моя сборка", "1.21.1", "0.20.1", [])); else SelectPack(first);
        headerBrand = LaunchScene.CreateHeaderBrand();
        Application.Current.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/Atanor;component/Theme.xaml", UriKind.Relative) });
        var all = launcherPanel = new DockPanel { Background = Texture(Dark), UseLayoutRounding = true }; TextOptions.SetTextFormattingMode(all, TextFormattingMode.Ideal);
        var main = new DockPanel { Margin = new(18, 18, 18, 12) }; var top = Stack(Split(Row(headerBrand, new Border { Width = 6 }, menu), CreatorButton()), new Border { Height = 12 }); DockPanel.SetDock(top, Dock.Top); main.Children.Add(top);
        var hideEmpty = new Style(typeof(TextBlock));
        var empty = new Trigger { Property = TextBlock.TextProperty, Value = "" };
        empty.Setters.Add(new Setter(VisibilityProperty, Visibility.Collapsed)); hideEmpty.Triggers.Add(empty);
        status.Style = hideEmpty;
        DockPanel.SetDock(status, Dock.Bottom); main.Children.Add(status); main.Children.Add(pageHost); all.Children.Add(main);
        var surface = new Grid(); surface.Children.Add(all); surface.Children.Add(particles); Content = surface;
        InitEditor(); ObserveGame(); ShowPage(4);
        if (showIntro && !prefs.SkipIntro && SystemParameters.ClientAreaAnimation) StartIntro(surface);
        Loaded += async (_, _) => { if (!prefs.Offline && File.Exists(Vault.FileName)) await Restore(); };
        Closed += (_, _) => CancelRestore();
        Closing += (_, e) => { if (busy) { e.Cancel = true; status.Text = "Дождитесь завершения операции"; } else try { AutoSave(); } catch (Exception ex) { Error(ex); e.Cancel = true; } };
    }
    void SelectPack(string file) { pack = Store.Read(file); dir = Path.GetDirectoryName(file)!; }
    void Create(Pack p) { string d = Path.Combine(Store.Packs, Regex.Replace(p.Name, @"[^\p{L}\d_-]", "_")[..Math.Min(26, p.Name.Length)] + "-" + Guid.NewGuid().ToString("N")[..10]); Store.Save(d, p); foreach (var sub in new[] { "mods", "saves", "config", "resourcepacks", "shaderpacks" }) Directory.CreateDirectory(Path.Combine(d, sub)); dir = d; pack = p; SavePrefs(prefs); }
    void ShowPage(int n)
    {
        int previous = current;
        if (current == 5) AutoSave();
        refreshAccountPanel = null;
        packCount = null; refreshCatalog = null; installedList = null; catalogResults = null; emptyHint = null;
        if (n == 5 && !Online) n = 2;
        if (!busy) status.Text = ""; current = n; menu.Children.Clear();
        foreach (int i in new[] { 4, 0, 2, 3 })
        {
            string[] glyphs = ["\uE8F1", "\uE74C", "\uE790", "\uE713", "\uE768", "", "\uE706", "\uE91B"];
            var b = IconButton(glyphs[i], pages[i], () => { if (current != i) ShowPage(i); }, i == 3);
            if (i == (n == 5 ? 2 : n is 1 or 6 or 7 ? 0 : n)) b.Background = Accent();
            if (i == 2 && n == 5) b.ToolTip = Path.GetFileNameWithoutExtension(Draft) + " · ЛКМ — рисовать, ПКМ — вращать в 3D или стереть на развёртке";
            b.Padding = new(6, 7, 6, 9); b.Height = 45; menu.Children.Add(b);
        }
        var page = n switch { 0 => Library(), 1 or 6 or 7 => SearchView(n == 1 ? 0 : n), 2 => Gallery(), 5 => Editor(), 4 => Play(), _ => Profile() };
        SwitchPage(previous, n, page);
    }
    Button? playerButton;
    UIElement Play()
    {
        var landscape = new BitmapImage(); landscape.BeginInit(); landscape.DecodePixelWidth = 1672; landscape.UriSource = new Uri("pack://application:,,,/heroHD.png"); landscape.EndInit(); landscape.Freeze(); if (prefs.Wallpaper) try { landscape = BackgroundFile(WallPath); } catch { }
        var img = new Border { Height = 430, Background = new ImageBrush(landscape) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top } };
        img.SizeChanged += (_, _) => { double h = Math.Clamp(img.ActualWidth * .395, 355, 900); if (Math.Abs(h - img.Height) > 1) img.Height = h; };
        img.Loaded += (_, _) =>
        {
            if (!SystemParameters.ClientAreaAnimation) return;
            var scale = new ScaleTransform(1, 1, .5, .5); ((ImageBrush)img.Background).RelativeTransform = scale;
            var a = new DoubleAnimation(1.045, 1, TimeSpan.FromMilliseconds(850)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, a); scale.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        };
        var play = Btn(prefs.Offline ? "ИГРАТЬ ОФЛАЙН" : "ИГРАТЬ", () => Launch(startButton), true); play.Width = 285; play.BorderBrush = B("095027"); play.BorderThickness = new(0, 0, 0, 5); play.Height = 62; play.FontSize = 24; play.FontFamily = new("Segoe UI Black");
        startButton = play; DisplayPresence(inGame);
        var bar = new Grid { Margin = new(0, -29, 0, 8) }; bar.Children.Add(play);
        playerButton = Btn(Player, () => ShowPage(3));
        var line = Split(Picker(), playerButton);
        return Stack(img, bar, Card(line), Split(Row(T("Версия игры", 15, Muted), QuickVersions()), IconButton("\uE838", "Папка сборки", () => OpenFolder(dir))));
    }
    void Change(Func<Store, Task> edit, FrameworkElement? source = null) =>
        Run(() => ApplyContentChange(edit, source), quiet: true);
    void Local()
    {
        var f = new UmfOpenFile { Filter = pack.Family + " |*.jar", Multiselect = true };
        if (f.ShowDialog() == true) { var names = f.FileNames; Change(s => s.Local(names)); }
    }
    void Export()
    {
        var f = new UmfSaveFile { Filter = "UMF Launcher |*.atanor", FileName = "modpack.atanor" };
        if (f.ShowDialog() != true) return;
        if (pack.Mods.Any(m => m.Source == "CurseForge") && !Confirm("В сборке есть файлы из старого каталога. Для импорта на другом ПК они должны быть в кеше получателя. Продолжить?")) return;
        var choice = pack.Mods.Any(x => x.Source == "Local")
            ? Prompt("Экспорт сборки", "Вложить собственные JAR и ZIP? Без них получателю понадобятся те же файлы в кеше.", "Вложить", "Без файлов", allowCancel: true)
            : MessageBoxResult.No;
        if (choice == MessageBoxResult.Cancel) return;
        bool local = choice == MessageBoxResult.Yes;
        string dest = f.FileName; Run(() => Task.Run(() => Store.Export(dest, pack, local)));
    }
    void Import()
    {
        var f = new UmfOpenFile { Filter = "UMF Launcher |*.atanor" }; if (f.ShowDialog() != true) return;
        string dest = f.FileName; var p = Store.Manifest(dest);
        if (!Confirm($"Сборка «{p.Name}», модов — {p.Mods.Count}. Моды могут выполнять код на компьютере. Доверяете автору?")) return;
        Run(async () => { Create(await Task.Run(() => Store.Import(dest, Report))); Store.SyncExtras(dir, pack); ShowPage(0); });
    }
    string query = "";
#if DEBUG
    bool isolatedCatalog = false;
    List<Hit> isolatedHits = new();
#endif
    UIElement SearchView(int kind)
    {
        var q = Field(kind == 0 ? query : "", 245); var results = Stack(); var catalog = T("Modrinth", 17, Green, true);
        int sequence = 0;
        var shown = new HashSet<string>();
        catalogResults = results;
        var buttons = new Dictionary<(string, string), Action<bool>>();
        Button? iris = null;
        var root = dir;
        refreshCatalog = (item, present) =>
        {
            if (buttons.TryGetValue((item.Source, item.Id), out var update)) update(present);
            if (iris != null && item.FabricId == "iris") iris.Visibility = present ? Visibility.Collapsed : Visibility.Visible;
        };
        async void Find(bool recommended, int offset = 0)
        {
            int request = ++sequence;
            var target = pack; if (offset == 0) { query = recommended ? "" : q.Text; results.Children.Clear(); shown.Clear(); buttons.Clear(); }
            var input = query; var waiting = T("Подбор для " + target.Game + "…", 15, Muted); results.Children.Add(waiting);
            try
            {
                if (offset == 0) results.Children.Add(T((recommended ? "Рекомендуем" : "Результаты поиска") + "   /   " + target.Family + " " + target.Game, 19, Ink, true));
#if DEBUG
                if (isolatedCatalog) { Append(isolatedHits); return; }
#endif
                if (target.Family == "Fabric" && kind == 0 && recommended && offset == 0)
                {
                    try { var favorites = await Catalog.Recommendations(target.Game); if (request != sequence || root != dir) return; Append(favorites); } catch (HttpRequestException) { }
                }
                bool more = false;
                var hits = await Catalog.Search("Modrinth", target.Game, input, kind, target.Family, offset, has => more = has);
                if (request != sequence || root != dir) return;
                Append(hits);
                if (shown.Count == 0 && !more) results.Children.Add(T("Ничего не найдено для этой версии"));
                if (more)
                {
                    Button next = null!;
                    next = Btn("Показать ещё  ↓", () => { results.Children.Remove(next); Find(recommended, offset + 20); });
                    results.Children.Add(next);
                }
            }
            catch (Exception e)
            {
                if (request == sequence) { results.Children.Add(T(e.Message, 14, "FFBF8A")); results.Children.Add(Btn("Повторить поиск", () => Find(recommended))); }
            }
            finally { results.Children.Remove(waiting); }
            void Append(List<Hit> hits)
            {
                if (hits.Count > 0) results.Children.Remove(waiting);
                foreach (var hit in hits.Where(h => shown.Add(h.Id)))
                {
                    bool installed = pack.Mods.Any(x => x.Id == hit.Id && x.Source == hit.Source);
                    var version = new ComboBox { DisplayMemberPath = "Name", SelectedValuePath = "Id", Width = 138, MaxDropDownHeight = 280, Padding = new(6), Margin = new(3), VerticalAlignment = VerticalAlignment.Center, ToolTip = "Версия для Minecraft " + target.Game };
                    version.Items.Add(new Catalog.Choice("Автовыбор", "")); version.SelectedIndex = 0;
                    bool loading = false;
                    version.DropDownOpened += async (_, _) =>
                    {
                        if (loading || version.Items.Count > 1) return;
                        loading = true; version.ToolTip = "Загрузка версий…";
                        try
                        {
                            var choices = await Catalog.Versions(hit, target.Game, kind, target.Family);
                            foreach (var option in choices) version.Items.Add(option);
                            version.ToolTip = choices.Count > 0 ? "Доступно версий • " + choices.Count : "Нет доступных файлов";
                        }
                        catch (Exception e) { version.ToolTip = e.Message; }
                        finally { loading = false; }
                    };
                    Button? add = null; add = Btn(installed ? "Установлено" : "+ Добавить", () => { var pin = version.SelectedValue as string ?? ""; Change(s => s.Install(hit.Source, hit.Id, pin, kind: kind, title: hit.Title), add); }, !installed);
                    add.Width = 136;
                    void ShowInstallState(bool present)
                    {
                        add.Content = present ? "Установлено" : "+ Добавить";
                        add.Background = present ? Buttons.Value[0] : Accent();
                        add.IsEnabled = !present;
                        version.Visibility = present ? Visibility.Hidden : Visibility.Visible;
                    }
                    buttons[(hit.Source, hit.Id)] = ShowInstallState;
                    ShowInstallState(installed);
                    var description = WithIcon(Picture(hit.Title, hit.Source + ":" + hit.Id, hit.Icon), Stack(T(hit.Title, 17, Ink, true), T(hit.Description, 14, Muted)));
                    description.Background = Brushes.Transparent; description.Cursor = Cursors.Hand; description.ToolTip = "Описание и перевод";
                    description.MouseLeftButtonUp += (_, _) => ModDetails(hit);
                    results.Children.Add(Card(Split(description, Row(version, add)))); if (results.IsLoaded) Appear(results.Children[results.Children.Count - 1], Math.Min(results.Children.Count * 25, 180));
                }
            }

        }
        q.KeyDown += (_, e) => { if (e.Key == Key.Enter) Find(string.IsNullOrWhiteSpace(q.Text)); };

        if (pack.Family == "Fabric" && kind == 0 && Catalog.HasRecommendations(pack.Game) && q.Text.Length == 0) Find(true); else results.Loaded += (_, _) => { if (sequence == 0) Find(string.IsNullOrWhiteSpace(q.Text)); };
        var section = Stack(Card(Row(catalog, q, Btn("Найти", () => Find(string.IsNullOrWhiteSpace(q.Text)), true), Btn("Подборка", () => { q.Clear(); Find(true); }))));
        if (kind > 0)
        {
            void Zip() { var dialog = new UmfOpenFile { Filter = "ZIP|*.zip", Multiselect = true }; if (dialog.ShowDialog() == true) { var names = dialog.FileNames; Change(s => s.Local(names, kind)); } }
            var folder = kind == 6 ? "shaderpacks" : "resourcepacks";
            var tools = Row(Btn("+ Свой ZIP", Zip), Btn("Папка", () => OpenFolder(Path.Combine(dir, folder))));
            if (kind == 6 && pack.Family != "Forge")
            {
                iris = Btn("Добавить Iris", () => Change(s => s.Install("Modrinth", "YL57xq9U"), iris), true);
                iris.Visibility = pack.Mods.Any(x => x.FabricId == "iris") ? Visibility.Collapsed : Visibility.Visible;
                tools.Children.Add(iris);
            }
            section.Children.Add(Split(T(kind == 6 ? (pack.Family == "Forge" ? "Шейдеры  /  Нужен совместимый мод для шейдеров" : "Шейдеры  /  Включите в настройках Iris") : "Текстурпаки  /  Включите в настройках ресурсов игры", 16, Green, true), tools));
            installedList = Stack();
            foreach (var m in pack.Mods.Where(x => x.Kind == kind)) installedList.Children.Add(Installed(m));
            section.Children.Add(installedList);
        }
        // Clip the installed area independently, so a new row can slide in above a stationary result.
        return Stack(PackHeader(), new Border { Child = section, ClipToBounds = true }, results);
    }
    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            if (args.Length == 3 && args[0] == "--session") { try { SessionStats.Watch(int.Parse(args[1]), long.Parse(args[2])); } catch { } return; }
#if DEBUG
            if (args.Length == 3 && args[0] == "--export-demo")
            {
                var demo = Landscape.Load(File.ReadAllBytes(args[1]), new());
                new MapExport(demo, "1.21.1").Write(args[2], _ => { }, CancellationToken.None);
                return;
            }
            if (args.Length == 2 && args[0] == "--export-trees") { CustomTrees.InstallVariants(args[1]); return; }
            if (args.Contains("--fixture")) { Thread.Sleep(2200); return; }
            if (args.Contains("--test")) { GamePresence.IsolatedTest = true; Test(); return; }
#endif
            using var mutex = new Mutex(true, @"Local\AtanorLauncherDesktop", out bool owns); if (!owns) { Notice("Уже запущен UMF Launcher. Закройте его окно перед открытием другой версии.", "UMF Launcher"); return; }
            var application = new Application(); application.Run(new Shell(showIntro: true));
        }
        catch (Exception e)
        {
#if DEBUG
            if (args.Contains("--test")) { File.WriteAllText("failure.txt", e.ToString()); Environment.ExitCode = 1; return; }
#endif
            Error(e);
        }
    }
}
