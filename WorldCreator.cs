using System.Windows.Shapes;
using Path = System.IO.Path;
partial class Shell
{
    static TControl Tip<TControl>(TControl item, string text) where TControl : FrameworkElement
    {
        item.ToolTip = new ToolTip { Content = new TextBlock { Text = text, Foreground = B(Ink), FontFamily = Rounded.Value, TextWrapping = TextWrapping.Wrap, MaxWidth = 290 }, Background = B("192622"), BorderBrush = B("54816B"), Padding = new(12, 9, 12, 9) };
        ToolTipService.SetInitialShowDelay(item, 240);
        ToolTipService.SetShowDuration(item, 16000); return item;
    }
    Button CreatorButton()
    {
        var b = Tip(Btn("UMF World Creator", () => new Creator(this).ShowDialog()), "Создавайте миры до 4096 × 4096 блоков. Рисуйте рельеф, сажайте лес и размещайте постройки в 2D и 3D.");
        b.Height = 45; b.FontSize = 14; b.FontFamily = Rounded.Value; b.FontWeight = FontWeights.Black; b.Padding = new(10, 6, 10, 7);
        b.Background = Texture("214937"); b.BorderThickness = new(1, 1, 1, 3); b.BorderBrush = B("4CA876"); b.Foreground = B("A4FFCD");
        var glow = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(74, 255, 158), BlurRadius = 19, ShadowDepth = 0, Opacity = 0 };
        b.Effect = glow;
        void Shine(double target) => glow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty, new DoubleAnimation(target, TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? 195 : 0)));
        b.MouseEnter += (_, _) => Shine(.82); b.MouseLeave += (_, _) => Shine(0);
        return b;
    }
    sealed partial class Creator : Window
    {
        readonly Shell shell;
        Landscape map;
        readonly MapView view = new();
        readonly Image image = new() { Width = MapView.Width, Height = MapView.Height, Stretch = Stretch.Fill, Cursor = Cursors.Cross };
        readonly Canvas paper = new() { Width = MapView.Width, Height = MapView.Height, ClipToBounds = true };
        readonly Polygon ring = new() { Stroke = Brushes.White, StrokeThickness = 1.6, Fill = new SolidColorBrush(Color.FromArgb(25, 255, 255, 255)), Visibility = Visibility.Hidden, IsHitTestVisible = false };
        readonly TextBlock info = T("", 14, Muted), coords = T("", 14, Ink, true), summary = T("", 14, Muted), tip = T("", 14, Ink), heading = T("", 18, Ink, true);
        readonly TextBox name = Field("", 190);
        readonly StackPanel options = Stack(), tools = Stack(), panel = Stack();
        readonly ComboBox group = new() { ItemsSource = new[] { "Деревья", "Повозки", "Колодцы", "Детали", "Свои" }, SelectedIndex = 0, Margin = new(3) }, pieces = new() { Margin = new(3) };
        readonly CheckBox flatten = new() { Content = "Выровнять основание", Foreground = B(Ink), Margin = new(4, 8, 2, 8), IsChecked = true };
        readonly Dictionary<MapTool, Button> choices = new();
        readonly Dictionary<MapTool, string> descriptions = new();
        readonly Button two, three, terrain, build, cut, rotation;
        int shape, hardness = 15, smoothing = 70; byte biome = 1;
        int radius = 18, power = 5, target = 76, density = 55, rot;
        MapTool tool = MapTool.Raise;
        bool dirty, placing, working, framePending;
        string? path;
        static string Library => Path.Combine(Store.Home, "litematics");
        static string Projects => Path.Combine(Store.Home, "world-projects");
        MapPiece? Selected => pieces.SelectedItem as MapPiece;
        static Button ButtonFor(string text, string hint, Action action, bool active = false)
        {
            var b = Tip(Btn(text, action, active), hint); b.FontSize = 14; b.Padding = new(8, 7, 8, 8); return b;
        }
        static UIElement GridRow(params FrameworkElement[] controls)
        {
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Columns = controls.Length };
            foreach (var c in controls) { if (c.Parent is Panel old) old.Children.Remove(c); grid.Children.Add(c); }
            return grid;
        }
        static void Active(Button b, bool active) { b.Background = active ? Accent() : Buttons.Value[0]; }
        public Creator(Shell owner)
        {
            shell = owner; Owner = owner; Title = "UMF World Creator"; FontFamily = Rounded.Value; FontSize = 15;
            Background = Texture(Tone(Dark)); WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Width = Math.Min(1260, SystemParameters.WorkArea.Width); Height = Math.Min(865, SystemParameters.WorkArea.Height); MinWidth = 990; MinHeight = 650;
            SourceInitialized += (_, _) => ColorCaption(this);
            var stock = MapPiece.Stock(); Directory.CreateDirectory(Projects); Directory.CreateDirectory(Library);
            int skipped = 0;
            try { CustomTrees.Install(Library); } catch (IOException) { skipped++; }
            RefreshFolders("Деревья");
            foreach (var (category, dir) in folders.Prepend(new KeyValuePair<string, string>("Свои", Library)))
                foreach (var f in Directory.EnumerateFiles(dir, "*.litematic"))
                {
                    try
                    {
                        if (stock.Count >= 362 || File.GetAttributes(f).HasFlag(FileAttributes.ReparsePoint)) { skipped++; continue; }
                        var loaded = ReadPiece(f, category);
                        if (stock.Sum(p => p.Blocks.Length) + loaded.Blocks.Length > 2000000) { skipped++; continue; }
                        stock.Add(loaded);
                    }
                    catch { skipped++; }
                }
            map = new Landscape(512, 512, 731, 63, stock); LoadForest(); map.Generate(); view.Reset(map);
            var title = T("UMF World Creator", 21, Ink, true); name.Text = map.Name; name.MaxLength = 64;
            name.TextChanged += (_, _) => { if (map.Name != name.Text) { map.Name = name.Text; dirty = true; } };
            var top = Split(Row(Logo(), title), Row(Tip(name, "Название мира в меню Minecraft"), ButtonFor("Новый", "Размер, ландшафт, сид и уровень моря", NewMap), ButtonFor("Открыть", "Загрузить свой проект .umfworld", LoadProject), ButtonFor("Сохранить", "Сохранить рельеф и постройки • Ctrl+S", () => Save(false)), ButtonFor("Сохранить как…", "Сохранить отдельный проект", () => Save(true)), ButtonFor("Экспорт мира", "Создать мир для выбранной версии Minecraft Java", ExportWorld, true)));
            var layout = new DockPanel { Margin = new(17, 12, 17, 10), Background = Texture(Dark), UseLayoutRounding = true };
            void DockIt(UIElement e, Dock side) { DockPanel.SetDock(e, side); layout.Children.Add(e); }
            DockIt(top, Dock.Top);
            info.Text = "ЛКМ — рисовать   ·   ПКМ — вращать в 3D   ·   СКМ — сдвиг   ·   Колесо — масштаб";
            if (skipped > 0) info.Text = "Пропущено повреждённых схем • " + skipped;
            DockIt(Split(info, coords), Dock.Bottom);
            terrain = ButtonFor("Рельеф", "Высота, вода, кратеры и пещеры", () => Mode(false));
            build = ButtonFor("Постройки", "Вставка Litematic и кисть деревьев", () => Mode(true));
            two = ButtonFor("2D  Сверху", "Рисование по карте высот", () => Switch(false));
            three = ButtonFor("3D  Объём", "Поверните мир правой кнопкой мыши", () => Switch(true));
            cut = ButtonFor("Срез", "Показать породу и пещеры на выбранной высоте Y", () => { view.Cut = !view.Cut; Controls(); Redraw(); });
            rotation = ButtonFor("Поворот  0°", "Повернуть постройку на 90° • R", Turn);
            Tip(group, "Раздел библиотеки"); Tip(pieces, "Выберите схему для вставки");
            Tip(flatten, "Поднять или опустить землю под всей постройкой до высоты точки вставки");
            group.SelectionChanged += (_, _) => { mixed = false; FillPieces(); if (placing) Choose(TreeGroup && !view.Three ? MapTool.Pattern : MapTool.Single); };
            pieces.SelectionChanged += (_, _) => { if (placing) Controls(); };
            FillPieces();
            tip.TextWrapping = TextWrapping.Wrap;
            var side = Stack(GridRow(terrain, build), panel, options, Card(Stack(heading, tip), "20332D", 10));
            var left = Card(Scroll(side), PanelBg, 10); left.Width = 302; left.Margin = new(0, 10, 12, 6); DockIt(left, Dock.Left);
            var right = new DockPanel { Margin = new(0, 9, 0, 6) };
            var toolbar = Split(Row(two, three, cut, ButtonFor("↶  Отменить", "Отменить последний мазок • Ctrl+Z", Undo), ButtonFor("Вписать", "Вернуть центр и масштаб карты", () => { view.Reset(map); Redraw(); })), summary);
            DockPanel.SetDock(toolbar, Dock.Top); right.Children.Add(toolbar);
            image.Source = view.Image; RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
            paper.Children.Add(image); paper.Children.Add(ring);
            var display = new Border { Background = B("111B1D"), Margin = new(2, 7, 2, 0), Child = new Viewbox { Child = paper, Stretch = Stretch.Uniform } };
            right.Children.Add(display); stage.Children.Add(right); layout.Children.Add(stage); Content = layout;
            noticeTimer.Tick += (_, _) => HideNotice(); Closed += (_, _) => HideNotice();
            void Tool(MapTool type, string label, string hint)
            {
                var button = ButtonFor(label, hint, () => Choose(type)); choices[type] = button; descriptions[type] = hint;
            }
            Tool(MapTool.Raise, "Поднять", "Поднимайте землю кистью выбранной формы. Высота указана в блоках.");
            Tool(MapTool.Stone, "Камень", "Рисуйте каменные склоны и скалы. Заменяет верхний блок, сохраняя биом и высоту.");
            Tool(MapTool.Sand, "Песок", "Заменяет верхний блок песком. Высота и биом не меняются.");
            Tool(MapTool.Snow, "Снег", "Заменяет верхний блок снежным блоком. Можно рисовать даже в тёплом биоме.");
            Tool(MapTool.Natural, "Сброс", "Возвращает естественное покрытие под кистью. Высоты, биомы и постройки сохраняются.");
            Tool(MapTool.Biome, "Биом", "Меняет биом по всей высоте с шагом 4 блока. Равнины возвращают исходный биом. Рельеф и блоки сохраняются.");
            Tool(MapTool.Smooth, "Сгладить", "Смягчает резкие перепады высот. Повторите мазок для более плавного склона.");
            Tool(MapTool.Lower, "Опустить", "Углубляйте долины. Ниже уровня моря появится вода.");
            Tool(MapTool.Level, "Выровнять", "Задайте высоту Y и проведите кистью, чтобы сделать площадку.");
            Tool(MapTool.River, "Река", "Проведите линию по карте. Кисть прорежет русло до уровня воды.");
            Tool(MapTool.Lake, "Озеро", "Рисуйте чашу с плавным дном. Глубину меняет сила кисти.");
            Tool(MapTool.Sea, "Море", "Широкая глубокая акватория на общем уровне воды.");
            Tool(MapTool.Crater, "Кратер", "Один щелчок создаст воронку и приподнятый край.");
            Tool(MapTool.Cave, "Пещера", "Нарисуйте тоннель на высоте Y. Для осмотра включите срез. Верхний предел радиуса — 64.");
            Tool(MapTool.Single, "Одиночная", "Щёлкните по суше. Вставка от центра основания. Поворот — R.");
            Tool(MapTool.Pattern, "Паттерн", "Закрасьте участок в 2D. Плотность определяет долю заполненных мест. Вода пропускается.");
            Tool(MapTool.Remove, "Стереть", "Стирает постройки и участки пещер в радиусе кисти. Рельеф сохраняется.");
            Mode(false); Switch(false); InputHandlers();
            Closing += (_, e) => { if (working || !Discard()) e.Cancel = true; };
            Loaded += (_, _) => Appear(layout);
        }
        void FillPieces()
        {
            pieces.ItemsSource = map.Pieces.Where(p => p.Category == (string)group.SelectedItem).ToList(); pieces.SelectedIndex = 0;
        }
        void Mode(bool structures)
        {
            placing = structures; Active(terrain, !placing); Active(build, placing);
            panel.Children.Clear(); tools.Children.Clear(); panel.Children.Add(tools);
            if (!placing)
            {
                tools.Children.Add(T("Высота и вода", 16, Ink, true));
                foreach (var (a, b) in new[] { (MapTool.Raise, MapTool.Lower), (MapTool.Level, MapTool.Crater), (MapTool.River, MapTool.Lake), (MapTool.Sea, MapTool.Cave), (MapTool.Smooth, MapTool.Biome) })
                    tools.Children.Add(GridRow(choices[a], choices[b]));
                tools.Children.Add(T("Покрытие", 14, Muted, true));
                tools.Children.Add(GridRow(choices[MapTool.Sand], choices[MapTool.Snow]));
                tools.Children.Add(GridRow(choices[MapTool.Stone], choices[MapTool.Natural]));
                Choose(MapTool.Raise);
            }
            else
            {
                tools.Children.Add(T("Вставка постройки", 16, Ink, true));
                tools.Children.Add(ButtonFor("+ Папка и разделы", "Создать папку с разделами или вложенный раздел", NewFolder));
                tools.Children.Add(group); tools.Children.Add(pieces);
                tools.Children.Add(GridRow(ButtonFor("+ Свои .litematic", "Добавить одну или несколько схем в библиотеку", ImportPieces), ButtonFor("Библиотека", "Папка пользовательских схем", () => OpenFolder(Library))));
                tools.Children.Add(GridRow(choices[MapTool.Single], choices[MapTool.Pattern]));
                tools.Children.Add(choices[MapTool.Remove]);
                Choose(TreeGroup && !view.Three ? MapTool.Pattern : MapTool.Single);
            }
            Appear(panel);
        }
        void Choose(MapTool next)
        {
            if (next == MapTool.Pattern && view.Three) Switch(false);
            tool = next; view.ShowBiomes = tool == MapTool.Biome;
            if (next == MapTool.Cave) { radius = Math.Min(6, radius); target = map.Superflat ? -62 : map.Sea - 22; view.Cut = true; }
            else if (next != MapTool.Remove) view.Cut = false;
            if (next == MapTool.River) radius = 5;
            if (next == MapTool.Sea) radius = 65;
            if (next == MapTool.Pattern) radius = Math.Max(30, radius);
            if (next == MapTool.Level) target = map.Sea + 3; radius = Math.Min(radius, Math.Min(256, map.W / 2));
            foreach (var (id, b) in choices) Active(b, id == tool);
            heading.Text = choices[tool].Content.ToString(); tip.Text = descriptions[tool];
            Controls(); Redraw();
        }
        void Switch(bool threeD)
        {
            view.Three = threeD;
            Active(two, !threeD); Active(three, threeD);
            if (threeD && tool == MapTool.Pattern) Choose(MapTool.Single);
            Redraw(); Appear(paper);
        }
        void Turn() { rot = (rot + 1) % 4; rotation.Content = "Поворот  " + rot * 90 + "°"; Controls(); }
        void Controls()
        {
            options.Children.Clear(); pieces.IsEnabled = true; Active(cut, view.Cut); view.Slice = target;
            void SliderFor(string label, string hint, int min, int max, int value, Action<int> change, string unit = "")
            {
                var readout = T(value + unit, 14, Green, true);
                var slider = Tip(new Slider { Minimum = min, Maximum = max, TickFrequency = 1, SmallChange = 1, IsSnapToTickEnabled = true, Value = value, Margin = new(4, 0, 4, 6) }, hint);
                slider.ValueChanged += (_, _) => { readout.Text = (int)slider.Value + unit; change((int)slider.Value); };
                options.Children.Add(Split(T(label, 14, Ink, true), readout)); options.Children.Add(slider);
            }
            if (placing && tool != MapTool.Remove)
            {
                bool canMix = tool == MapTool.Pattern;
                if (canMix)
                {
                    options.Children.Add(GridRow(ButtonFor("Одна схема", "Рисовать одной выбранной схемой", () => { mixed = false; Controls(); }, !mixed), ButtonFor("Состав леса", "Смешать породы, возраст и свои схемы", EditForest, mixed)));
                    if (!mixed && forest != null) options.Children.Add(ButtonFor("Включить смесь", "Вернуть сохранённые пропорции", () => { mixed = true; Controls(); }));
                }
                bool useMix = canMix && mixed && forest != null;
                pieces.IsEnabled = !useMix;
                if (useMix)
                {
                    var preview = Stack(); preview.Orientation = Orientation.Horizontal;
                    foreach (var part in forest!.Parts.Take(4))
                    {
                        var icon = Tip(new Image { Width = 57, Height = 63, Source = MapView.Miniature(map.Pieces[part.Entry.Ids[0]], 0) }, part.Entry.Label);
                        preview.Children.Add(Stack(icon, T($"{100.0 * part.Weight / forest.Total:0.#}%", 13, Green, true)));
                    }
                    options.Children.Add(preview);
                    if (forest.Parts.Length > 4) options.Children.Add(T("Ещё позиций • " + (forest.Parts.Length - 4), 13, Muted));
                }
                else
                {
                    var p = Selected;
                    if (p != null) options.Children.Add(new Image { Source = MapView.Miniature(p, tool == MapTool.Pattern ? 0 : rot), Height = 96, Margin = new(3, 5, 3, 2) });
                    options.Children.Add(T(p == null ? "Добавьте схему из файла" : $"{p.Width} × {p.Height} × {p.Length}   ·   {p.Blocks.Length} блоков", 14, Muted));
                }
                if (tool == MapTool.Single) { options.Children.Add(rotation); options.Children.Add(flatten); }
                else SliderFor(TreeGroup ? "Плотность деревьев" : "Плотность", "100% заполняет все подходящие места. 0% не добавляет объекты.", 0, 100, density, v => density = v, "%");
            }
            if (tool == MapTool.Biome)
            {
                var list = new ComboBox { ItemsSource = WorldBiome.All, SelectedIndex = biome, Margin = new(3) };
                var chip = new Border { Width = 24, Height = 24, Margin = new(5), Background = B(WorldBiome.All[biome].Color.ToString("X6")) };
                list.SelectionChanged += (_, _) => { if (list.SelectedIndex < 0) return; biome = (byte)list.SelectedIndex; chip.Background = B(WorldBiome.All[biome].Color.ToString("X6")); };
                options.Children.Add(Split(Tip(list, "Биом для рисования"), chip));
            }
            if (tool != MapTool.Single)
            {
                var form = new ComboBox { ItemsSource = BrushProfile.Names, SelectedIndex = shape, Margin = new(3) };
                form.SelectionChanged += (_, _) => { if (form.SelectedIndex >= 0) shape = form.SelectedIndex; };
                options.Children.Add(Split(Tip(form, "Форма кисти"), T("Форма", 14, Muted)));
                SliderFor("Жёсткость", "0% — плавный спад от центра, 100% — чёткая граница", 0, 100, hardness, v => hardness = v, "%");
            }
            if (tool != MapTool.Single) SliderFor("Радиус кисти", "Расстояние от центра в блоках", 1, tool == MapTool.Cave ? 64 : Math.Min(256, map.W / 2), radius, v => radius = v);
            if (tool == MapTool.Smooth) SliderFor("Сила сглаживания", "Низкая сила сохраняет детали. Высокая сильнее смягчает выступы и ямы.", 1, 100, smoothing, v => smoothing = v, "%");
            if (tool is MapTool.Raise or MapTool.Lower or MapTool.River or MapTool.Sea or MapTool.Lake or MapTool.Crater)
                SliderFor("Сила", "Высота или глубина за одно нажатие", 1, 28, power, v => power = v);
            if (view.Cut || tool is MapTool.Cave or MapTool.Level)
                SliderFor("Высота Y", "Горизонтальный срез или высота инструмента", -63, 315, target, v => { target = view.Slice = v; Schedule(); });
        }
        void Redraw()
        {
            view.Draw(map); summary.Text = $"{map.W} × {map.L}   ·   Объектов {map.Items.Count}   ·   {view.Zoom:P0}";
        }
        void Schedule()
        {
            if (framePending) return; framePending = true;
            Dispatcher.InvokeAsync(() => { framePending = false; Redraw(); }, System.Windows.Threading.DispatcherPriority.Render);
        }
        void Undo() { if (map.Undo()) { dirty = true; Redraw(); } }
        void InputHandlers()
        {
            MouseButton? drag = null; Point last = default; int previous = -1;
            void Paint(int idx)
            {
                if (idx < 0) return;
                int x = idx % map.W, z = idx / map.W;
                int id = Selected == null ? -1 : map.Pieces.IndexOf(Selected);
                if (placing && tool != MapTool.Remove && id < 0 && !(tool == MapTool.Pattern && mixed && forest != null)) { info.Text = "Добавьте файл .litematic или выберите постройку."; return; }
                int px = previous < 0 ? x : previous % map.W, pz = previous < 0 ? z : previous / map.W;
                double length = Math.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));
                int stride = Math.Max(1, radius / 3);
                if (previous >= 0 && (tool is MapTool.Crater or MapTool.Single || length < stride)) return;
                int steps = Math.Clamp((int)Math.Ceiling(length / stride), 1, 512);
                string? error = null;
                for (int s = 1; s <= steps; s++) error = map.Paint(tool, px + (x - px) * s / steps, pz + (z - pz) * s / steps, radius, tool == MapTool.Smooth ? smoothing : power, target, id, rot, density, flatten.IsChecked == true, new BrushProfile(shape, hardness), biome, mixed ? forest : null);
                info.Text = error ?? "ЛКМ — рисовать   ·   ПКМ — вращать в 3D   ·   СКМ — сдвиг   ·   Колесо — масштаб";
                previous = idx; dirty = true; Schedule();
            }
            int Hit(Point pt) => view.Pick((int)pt.X, (int)pt.Y);
            image.MouseDown += (_, e) =>
            {
                last = e.GetPosition(paper); drag = e.ChangedButton; previous = -1; image.CaptureMouse();
                if (drag == MouseButton.Left) { map.Begin(); Paint(Hit(last)); }
                e.Handled = true;
            };
            image.LostMouseCapture += (_, _) => { map.End(); drag = null; };
            image.MouseUp += (_, _) => { map.End(); drag = null; image.ReleaseMouseCapture(); };
            image.MouseLeave += (_, _) => ring.Visibility = Visibility.Hidden;
            image.MouseMove += (_, e) =>
            {
                var point = e.GetPosition(paper); int idx = Hit(point); var delta = point - last; last = point;
                ring.Visibility = idx >= 0 ? Visibility.Visible : Visibility.Hidden;
                if (idx >= 0)
                {
                    int x = idx % map.W, z = idx / map.W; coords.Text = $"X {x}    Y {map.At(x, z)}    Z {z}    ·    {WorldBiome.All[map.BiomeAt(x, z)].Name}";
                    var brush = new BrushProfile(tool == MapTool.Single ? 1 : shape, hardness);
                    double angle = view.Three ? view.Yaw : 0;
                    double size = Math.Max(2.5, view.Scale * (tool == MapTool.Single ? (Selected?.Span ?? 1) * .5 : radius));
                    var outline = new PointCollection(64);
                    for (int k = 0; k < 64; k++)
                    {
                        double a = k * Math.PI / 32, dist = size / brush.Distance(Math.Cos(a), Math.Sin(a));
                        outline.Add(new Point(Math.Cos(a + angle) * dist, Math.Sin(a + angle) * dist * (view.Three ? Math.Sin(view.Pitch) : 1)));
                    }
                    ring.Points = outline;
                    Canvas.SetLeft(ring, point.X); Canvas.SetTop(ring, point.Y);
                }
                if (drag == MouseButton.Left) Paint(idx);
                else if (drag == MouseButton.Right && view.Three)
                {
                    view.Yaw += delta.X * .008; view.Pitch = Math.Clamp(view.Pitch + delta.Y * .006, .22, 1.48); Schedule();
                }
                else if (drag is MouseButton.Middle or MouseButton.Right)
                {
                    double angle = view.Three ? view.Yaw : 0; double dy = delta.Y / (view.Three ? Math.Sin(view.Pitch) : 1);
                    view.X = Math.Clamp(view.X - (delta.X * Math.Cos(angle) + dy * Math.Sin(angle)) / view.Scale, 0, map.W - 1);
                    view.Z = Math.Clamp(view.Z - (-delta.X * Math.Sin(angle) + dy * Math.Cos(angle)) / view.Scale, 0, map.L - 1); Schedule();
                }
            };
            image.MouseWheel += (_, e) =>
            {
                double old = view.Zoom; view.Zoom = Math.Clamp(old * (e.Delta > 0 ? 1.24 : 1 / 1.24), .4, Math.Max(2, 24 * old / view.Scale));
                var p = e.GetPosition(paper);
                if (!view.Three)
                {
                    view.X = Math.Clamp(view.X + (p.X - MapView.Width / 2) * (1 - old / view.Zoom) / view.Scale, 0, map.W - 1);
                    view.Z = Math.Clamp(view.Z + (p.Y - MapView.Height / 2) * (1 - old / view.Zoom) / view.Scale, 0, map.L - 1);
                }
                Schedule(); e.Handled = true;
            };
            PreviewKeyDown += (_, e) =>
            {
                if (working || Keyboard.FocusedElement is TextBox) return;
                if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Z) { Undo(); e.Handled = true; }
                if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.S) { Save(false); e.Handled = true; }
                if (e.Key == Key.R && tool == MapTool.Single) Turn();
            };
        }
    }
}
