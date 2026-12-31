partial class Shell
{
    static Button TextureTab(Action open)
    {
        var tab = Btn("", open);
        var art = new Canvas { Width = 29, Height = 27, Margin = new(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
        var cube = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M1,6 L11,1 L21,6 L11,11 Z M1,6 V18 L11,24 L21,18 V12 M11,11 V24 M6,4 L16,9 M6,9 V14 L9,16 V12"),
            Stroke = B(Ink),
            StrokeThickness = 1.6,
            StrokeLineJoin = PenLineJoin.Round
        };
        var move = new TranslateTransform();
        var brush = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M17,12 L25,2 Q27,0 28,3 L20,15 Z M16,13 L19,16 L17,18 L14,15 Z M13,16 Q16,16 16,19 Q15,22 9,22 Q11,21 11,19 Z"),
            Fill = B(Ink),
            RenderTransform = move
        };
        art.Children.Add(cube); art.Children.Add(brush);
        tab.Content = Row(art, T("Текстурпаки", 14, Ink, true));
        tab.MouseEnter += (_, _) =>
        {
            if (!SystemParameters.ClientAreaAnimation) return;
            var stroke = new DoubleAnimation(0, -4, TimeSpan.FromMilliseconds(190)) { AutoReverse = true, FillBehavior = FillBehavior.Stop, EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut } };
            move.BeginAnimation(TranslateTransform.XProperty, stroke); var dy = stroke.Clone(); dy.To = 3; move.BeginAnimation(TranslateTransform.YProperty, dy);
        };
        return tab;
    }
    static void OpenFolder(string path) { Directory.CreateDirectory(path); Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
    static void Enter(FrameworkElement node, int delay = 0)
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        var translate = new TranslateTransform(); node.RenderTransform = translate;
        var slide = new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(225)) { BeginTime = TimeSpan.FromMilliseconds(delay), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop };
        translate.BeginAnimation(TranslateTransform.YProperty, slide); Appear(node, delay);
    }
    UmfDialog Dialog(string title, int width) => new(title, width, this);
    ComboBox VersionChoice()
    {
        var c = new ComboBox { Margin = new(3), ItemsSource = new[] { pack.Game, "1.21.1", "1.20.1", "1.19.2", "1.18.2", "1.16.5" }.Distinct().ToList(), SelectedIndex = 0 };
        c.Loaded += async (_, _) =>
        {
            try
            {
                var all = await Catalog.Games(); var selected = c.SelectedItem as string ?? pack.Game;
                c.ItemsSource = all.Contains(selected) ? all : all.Prepend(selected).ToArray(); c.SelectedItem = selected;
            }
            catch { c.ToolTip = "Список версий недоступен. Показаны основные версии."; }
        };
        return c;
    }
    ComboBox QuickVersions()
    {
        var c = VersionChoice(); c.Width = 150;
        c.SelectionChanged += (_, _) =>
        {
            if (!c.IsLoaded || c.SelectedItem is not string v || v == pack.Game) return;
            c.SelectedItem = pack.Game;
            var found = Directory.GetDirectories(Store.Packs).Select(p => Path.Combine(p, "pack.json")).Where(File.Exists).FirstOrDefault(p => Store.Read(p).Game == v);
            Run(async () =>
            {
                if (found != null) { SelectPack(found); SavePrefs(prefs); }
                else { NewPack(v); return; }
                await Task.CompletedTask;
                ShowPage(4);
            });
        };
        c.ToolTip = "Выбрать установленную сборку или создать чистую для этой версии";
        return c;
    }
    void NewPack(string? requested = null)
    {
        var win = Dialog("Новая сборка", 444); var name = Field("", 364); name.MaxLength = 80;
        var game = VersionChoice(); var custom = Field("", 170); custom.ToolTip = "Своя версия Minecraft, например 1.21.1"; var error = T("", 13, "FF9999");
        if (requested != null) { game.ItemsSource = new[] { requested, pack.Game }; game.SelectedIndex = 0; name.Text = "Minecraft " + requested; }
        var family = new ComboBox { ItemsSource = Loaders.Names, SelectedItem = pack.Family, Margin = new(3) };
        var build = new ComboBox { Margin = new(3) };
        int generation = 0;
        string Game() => string.IsNullOrWhiteSpace(custom.Text) ? game.SelectedItem as string ?? "" : custom.Text.Trim();
        void Accept()
        {
            if (string.IsNullOrWhiteSpace(name.Text) || build.SelectedIndex < 0) { error.Text = "Укажите название и версию загрузчика"; return; }
            win.DialogResult = true;
        }
        var accept = Btn("Создать", Accept, true);
        async void Update()
        {
            var seq = ++generation; var v = Game(); var loader = (string)family.SelectedItem;
            accept.IsEnabled = false; build.ItemsSource = null; error.Text = "Загрузка версий…";
            try
            {
                await Task.Delay(180); if (seq != generation) return;
                var builds = await Loaders.List(loader, v); if (seq != generation) return;
                build.ItemsSource = builds; build.SelectedIndex = builds.Length > 0 ? 0 : -1;
                error.Text = builds.Length == 0 ? "Нет выпуска для этой версии Minecraft" : "";
                accept.IsEnabled = builds.Length > 0; Appear(build);
            }
            catch { if (generation == seq) error.Text = "Не удалось загрузить версии. Проверьте сеть."; }
        }
        family.SelectionChanged += (_, _) => Update(); game.SelectionChanged += (_, _) => Update(); custom.TextChanged += (_, _) => Update();
        var content = Stack(T("Новая сборка", 24, Ink, true), T("Название", 14, Muted), name, T("Версия Minecraft", 14, Muted), game, Row(T("Или своя версия", 14, Muted), custom), T("Загрузчик модов", 14, Muted), family, T("Версия загрузчика", 14, Muted), build, error, Row(accept, Btn("Отмена", () => win.DialogResult = false)));
        content.Margin = new(26); win.Body = content; win.Loaded += (_, _) => { name.Focus(); Update(); };
        if (win.ShowDialog() != true) return;
        Create(new(name.Text.Trim(), Game(), (string)build.SelectedItem, [], Family: (string)family.SelectedItem)); ShowPage(current);
    }
    static Button Danger(string text, Action action) { var b = Btn(text, action); b.Background = B("B52F34"); b.Foreground = Brushes.White; return b; }
    void RemovePack(FrameworkElement source)
    {
        if (SessionStats.Running(dir)) throw new Exception("Сначала закройте игру."); var w = Dialog("Удалить сборку", 465);
        var panel = Stack(T("Вы уверены?", 24, Ink, true), T(pack.Name, 18), T("Сборка и её миры переместятся в папку deleted.", 14, Muted), Row(Btn("Отмена", () => w.DialogResult = false), Danger("Удалить", () => w.DialogResult = true)));
        panel.Margin = new(24); w.Body = panel; if (w.ShowDialog() != true) return;
        var trash = Path.Combine(Store.Root, "deleted"); Directory.CreateDirectory(trash);
        if (!Directory.GetDirectories(Store.Packs).Contains(dir) || File.GetAttributes(dir).HasFlag(FileAttributes.ReparsePoint)) throw new Exception("Недопустимый путь сборки");
        Directory.Move(dir, Path.Combine(trash, Path.GetFileName(dir) + "-" + Guid.NewGuid().ToString("N")));
        Emit(Burst.Broken, Origin(source));
        var next = Directory.GetDirectories(Store.Packs).Select(p => Path.Combine(p, "pack.json")).FirstOrDefault(File.Exists);
        if (next == null) Create(new("Моя сборка", pack.Game, pack.Loader, [], Family: pack.Family)); else { SelectPack(next); SavePrefs(prefs); }
        ShowPage(current);
    }
    Button Actions()
    {
        var opener = Btn("•••", () => { }); opener.ToolTip = "Действия со сборкой";
        var popup = new Popup { PlacementTarget = opener, Placement = PlacementMode.Bottom, AllowsTransparency = true, StaysOpen = false, PopupAnimation = PopupAnimation.Slide };
        var panel = Stack(); panel.Width = 238;
        void Entry(string text, Action action, bool danger = false)
        {
            void Invoke() { popup.IsOpen = false; Dispatcher.InvokeAsync(() => { try { action(); } catch (Exception ex) { Error(ex); } }); }
            panel.Children.Add(danger ? Danger(text, Invoke) : Btn(text, Invoke));
        }
        Entry("Играть", () => Launch(opener)); Entry("Открыть папку игры", () => OpenFolder(Store.Root)); Entry("Папка сборки", () => OpenFolder(dir));
        Entry("Добавить JAR", Local); Entry("Добавить моды", () => ShowPage(1)); Entry("Импорт", Import); Entry("Экспорт .atanor", Export); Entry("Экспорт .mrpack", ExportModrinth); Entry("Удалить", () => RemovePack(opener), true);
        popup.Child = Card(panel, "202622", 7); opener.Click += (_, _) => popup.IsOpen = true;
        return opener;
    }
    StackPanel Picker()
    {
        var c = new ComboBox { Width = 273, Margin = new(3), ToolTip = "Сборка и версия Minecraft" };
        static string Label(Pack p) => p.Name + "   /   " + p.Game + " · " + p.Family;
        var active = Path.Combine(dir, "pack.json");
        var files = new List<string> { active };
        c.Items.Add(Label(pack));
        c.SelectedIndex = 0;
        c.DropDownOpened += (_, _) =>
        {
            if (files.Count > 1) return;
            foreach (var folder in Directory.EnumerateDirectories(Store.Packs))
            {
                var file = Path.Combine(folder, "pack.json");
                if (string.Equals(file, active, StringComparison.OrdinalIgnoreCase) || !File.Exists(file)) continue;
                try
                {
                    var item = Store.Read(file);
                    files.Add(file); c.Items.Add(Label(item));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { continue; }
            }
        };


        c.SelectionChanged += (_, _) => { if (c.SelectedIndex >= 0) { SelectPack(files[c.SelectedIndex]); SavePrefs(prefs); ShowPage(current); } };
        var plus = Btn("+", () => NewPack(), true); plus.FontSize = 21; plus.Width = 46; plus.ToolTip = "Новая сборка";
        return Row(PackImage(), c, plus, Actions());
    }
    Button ItemMenu(Mod m)
    {
        var btn = Btn("•••", () => { }); var pop = new Popup { PlacementTarget = btn, StaysOpen = false, AllowsTransparency = true, PopupAnimation = PopupAnimation.Slide };
        pop.Child = Card(Danger("Убрать из сборки", () => { pop.IsOpen = false; RemoveItem(m, btn); }), PanelBg, 4);
        btn.Click += (_, _) => pop.IsOpen = true; return btn;
    }
    Border Installed(Mod m)
    {
        string type = m.Kind == 6 ? "Шейдер" : m.Kind == 7 ? "Текстурпак" : m.Root ? "Мод" : m.FabricDependency ? "Зависимость Fabric для Quilt" : "Зависимость";
        var label = WithIcon(Picture(m.Title, m.Source + ":" + m.Id, hash: m.Hash), Stack(T(m.Title + "   " + m.Number, 16, Ink, true), T((m.Source == "CurseForge" ? "Из кеша" : m.Source) + "    /    " + type, 13, Muted)));
        label.Background = Brushes.Transparent; label.Cursor = Cursors.Hand; label.ToolTip = "Описание";
        label.MouseLeftButtonUp += async (_, _) =>
        {
            if (!label.IsEnabled) return;
            label.IsEnabled = false;
            try
            {
                var text = $"{type} • {m.Number} • {m.FabricId}";
                string? icon = null;
                if (m.Source == "Modrinth" && Regex.IsMatch(m.Id, "^[a-zA-Z0-9_-]+$"))
                {
                    try
                    {
                        var data = await Catalog.Get("https://api.modrinth.com/v2/project/" + m.Id);
                        text = data["description"]?.ToString() ?? text; icon = data["icon_url"]?.ToString();
                    }
                    catch { text += "\nОписание Modrinth сейчас недоступно."; }
                }
                if (label.IsLoaded) ModDetails(new Hit(m.Source, m.Id, m.Title, text, icon));
            }
            catch (Exception ex) { Error(ex); }
            finally { label.IsEnabled = true; }
        };
        var card = Card(Split(label, m.Kind == 0 ? Row(ToggleMod(m), ItemMenu(m)) : ItemMenu(m)));
        card.Tag = m; return card;
    }
    Border PackHeader()
    {
        var tabs = Row();
        foreach (var (index, glyph, label) in new[] { (0, "\uE8F1", "Обзор"), (1, "\uE74C", "Моды"), (6, "\uE706", "Шейдеры"), (7, "", "Текстурпаки") })
        {
            void Open() { if (index != current) ShowPage(index); }
            var tab = index == 7 ? TextureTab(Open) : IconButton(glyph, label, Open);
            tab.Padding = new(7, 5, 7, 7); tab.Height = 41;
            if (index == current) tab.Background = Accent();
            tabs.Children.Add(tab);
        }
        var picker = Picker();
        picker.ToolTip = pack.Family + " " + pack.Loader;
        return Card(Split(picker, tabs), "22372C", 9);
    }
    UIElement Library()
    {
        packCount = T($"Содержимое сборки   {pack.Mods.Count}", 21, Ink, true);
        var list = Stack(PackHeader(), ToolsBar(), packCount);
        installedList = Stack();
        if (pack.Mods.Count == 0) installedList.Children.Add(emptyHint = EmptyPack());
        foreach (var m in pack.Mods.OrderBy(x => x.Kind).ThenBy(x => x.Title)) installedList.Children.Add(Installed(m));
        list.Children.Add(installedList);
        return list;
    }
}
