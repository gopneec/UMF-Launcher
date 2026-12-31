partial class Shell
{
    record Project(byte[] Pixels, bool Slim);
    Project skin = new(new byte[64 * 64 * 4], false);
    readonly List<Project> history = [];
    readonly System.Windows.Threading.DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(850) };

    string Palette => Path.Combine(Store.Home, "colors.json");
    List<string> colors = ["734536", "DEAA83", "FFD897", "347053", "48AE75", "243451", "D8DBE5", "171923"];
    bool dirty;
    void InitEditor()
    {
        try
        {
            if (File.Exists(Palette))
            {
                var saved = JsonSerializer.Deserialize<List<string>>(File.ReadAllBytes(Palette))!;
                colors = saved.Where(h => h != null && Regex.IsMatch(h, "^[A-Fa-f0-9]{6}([A-Fa-f0-9]{2})?$")).ToList();
            }
            colors = colors.Select(h => (h.Length == 6 ? "FF" + h : h).ToUpperInvariant()).Distinct().ToList();
            NewSkin();
        }
        catch (Exception e) { NewSkin(); Error(e); }
        timer.Tick += (_, _) => { timer.Stop(); try { AutoSave(); } catch (Exception e) { Error(e); } };
    }
    void NewSkin()
    {
        skin = new(new byte[16384], false);
        void Box(int x, int y, int w, int h, string hex)
        {
            var c = ((SolidColorBrush)B(hex)).Color;
            for (int a = x; a < x + w; a++) for (int b = y; b < y + h; b++) Put(a + b * 64, c);
        }
        Box(0, 0, 32, 16, "674433"); Box(8, 10, 8, 6, "DEAA83"); Box(9, 12, 2, 1, "23333B"); Box(13, 12, 2, 1, "23333B"); Box(11, 14, 2, 1, "A36254");
        Box(0, 16, 16, 16, "243451"); Box(16, 48, 16, 16, "243451"); Box(16, 16, 40, 16, "347053"); Box(32, 48, 16, 16, "347053");
        Box(40, 28, 16, 4, "DEAA83"); Box(32, 60, 16, 4, "DEAA83"); Box(20, 20, 8, 1, "48AE75"); Box(23, 21, 2, 4, "48AE75");
        Box(0, 30, 16, 2, "171923"); Box(16, 62, 16, 2, "171923");
    }
    void Put(int i, Color c) { var p = skin.Pixels; i *= 4; p[i] = c.B; p[i + 1] = c.G; p[i + 2] = c.R; p[i + 3] = c.A; }
    void AutoSave() { if (!dirty) return; Store.Atomic(Draft, JsonSerializer.SerializeToUtf8Bytes(skin)); dirty = false; status.Text = "Скин сохранён в галерее"; }
    static Project LoadSkin(string path)
    {
        if (new FileInfo(path).Length > 4000000) throw new Exception("Слишком большой файл");
        if (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            using var f = File.OpenRead(path);
            return ReadPng(f);
        }
        var p = JsonSerializer.Deserialize<Project>(File.ReadAllBytes(path))!;
        if (p.Pixels.Length != 16384) throw new Exception("Повреждён проект"); return p;
    }
    BitmapSource Bitmap() => BitmapSource.Create(64, 64, 96, 96, PixelFormats.Bgra32, null, skin.Pixels, 256);
    byte[] Png()
    {
        var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(Bitmap())); using var ms = new MemoryStream(); png.Save(ms); return ms.ToArray();
    }
    static Image PixelImage(int w, int h) { var img = new Image { Width = w, Height = h, Stretch = Stretch.Fill }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor); return img; }
    ModelView? modelView;
    ModelView view => modelView ??= new();
    bool flat, mirrorLimbs;
    UIElement Editor()
    {
        var img = PixelImage(448, 448); var model = PixelImage(448, 448);
        var tile = new DrawingGroup(); using (var dc = tile.Open())
        {
            dc.DrawRectangle(B("474747"), null, new Rect(0, 0, 14, 14)); dc.DrawRectangle(B("545454"), null, new Rect(0, 0, 7, 7)); dc.DrawRectangle(B("545454"), null, new Rect(7, 7, 7, 7));
        }
        var board = new Grid { Width = 448, Height = 448, Cursor = Cursors.Cross, Background = new DrawingBrush(tile) { ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 14, 14), TileMode = TileMode.Tile } };
        board.Children.Add(img);
        var guides = new DrawingGroup();
        using (var dc = guides.Open())
        {
            var gridPen = new Pen(new SolidColorBrush(Color.FromArgb(48, 0, 0, 0)), .65);
            for (int i = 1; i < 64; i++)
            {
                dc.DrawLine(gridPen, new Point(i * 7, 0), new Point(i * 7, 448));
                dc.DrawLine(gridPen, new Point(0, i * 7), new Point(448, i * 7));
            }
            var pen = new Pen(new SolidColorBrush(Color.FromArgb(160, 239, 250, 255)), 1);
            void Face(int x, int y, int w, int h) => dc.DrawRectangle(null, pen, new Rect(x * 7, y * 7, w * 7, h * 7));
            void Part(int x, int y, int w, int h, int d)
            {
                Face(x + d, y, w, d); Face(x + d + w, y, w, d);
                Face(x, y + d, d, h); Face(x + d, y + d, w, h); Face(x + d + w, y + d, d, h); Face(x + 2 * d + w, y + d, w, h);
            }
            Part(0, 0, 8, 8, 8); Part(32, 0, 8, 8, 8);
            foreach (int y in new[] { 16, 32 }) { Part(0, y, 4, 12, 4); Part(16, y, 8, 12, 4); Part(40, y, skin.Slim ? 3 : 4, 12, 4); }
            foreach (int x in new[] { 0, 16, 32, 48 }) Part(x, 48, x >= 32 && skin.Slim ? 3 : 4, 12, 4);
        }
        guides.Freeze();
        var overlay = new Image { Source = new DrawingImage(guides), Width = 449, Height = 449, Stretch = Stretch.Fill, IsHitTestVisible = false };
        board.Children.Add(overlay);
        var stage = new Grid { Width = 448, Height = 448, ClipToBounds = true, Background = new RadialGradientBrush((Color)ColorConverter.ConvertFromString("#3D5151"), (Color)ColorConverter.ConvertFromString("#192426")) };
        stage.Children.Add(new System.Windows.Shapes.Ellipse { Width = 196, Height = 25, Margin = new(0, 0, 0, 14), VerticalAlignment = VerticalAlignment.Bottom, Fill = new RadialGradientBrush(Color.FromArgb(160, 0, 0, 0), ColorsBlack()) });
        static Color ColorsBlack() => Color.FromArgb(0, 0, 0, 0);
        stage.Children.Add(model); stage.Children.Add(board);
        var toggle = Btn("", () => { });
        var layer = Btn("", () => { });
        bool[] allowed = [];
        var reveal = Btn("", () => { });
        var part = new ComboBox { ItemsSource = new[] { "Вся модель", "Голова", "Тело", "Правая рука", "Левая рука", "Правая нога", "Левая нога" }, SelectedIndex = view.Part + 1, Padding = new(6), Margin = new(3), Width = 148 };
        void RefreshView()
        {
            toggle.Content = flat ? "Открыть 3D" : "Развёртка";
            part.IsEnabled = !flat;
            board.Visibility = flat ? Visibility.Visible : Visibility.Collapsed;
            stage.Cursor = Cursors.Cross;
            layer.Content = (view.Outer ? "" : "✓ ") + "1 · Нижний";
            reveal.Content = (view.Outer ? "✓ " : "") + "2 · Верхний";
            layer.Background = Buttons.Value[view.Outer ? 0 : 1];
            reveal.Background = Buttons.Value[view.Outer ? 1 : 0];
            overlay.Visibility = view.Grid ? Visibility.Visible : Visibility.Hidden;
            if (flat)
            {
                allowed = view.Mask(skin.Slim);
                var filtered = (byte[])skin.Pixels.Clone();
                for (int i = 0; i < 4096; i++) if (!allowed[i]) filtered[4 * i + 3] = 0;
                img.Source = BitmapSource.Create(64, 64, 96, 96, PixelFormats.Bgra32, null, filtered, 256);
            }
            else model.Source = view.Render(skin.Pixels, skin.Slim);
        }
        layer.Click += (_, _) => { view.Outer = false; RefreshView(); Appear(stage); };
        reveal.Click += (_, _) => { view.Outer = true; RefreshView(); Appear(stage); };
        var parts = new UniformGrid { Columns = 3, Width = 448 };
        var checks = new List<CheckBox>();
        foreach (int i in Enumerable.Range(0, 6))
        {
            var box = new CheckBox { Content = part.Items[i + 1], Foreground = B(Ink), Margin = new(3), IsChecked = view.Visible(i) };
            checks.Add(box); parts.Children.Add(box);
            box.Click += (_, _) =>
            {
                int hidden = 0; for (int j = 0; j < 6; j++) if (checks[j].IsChecked != true) hidden |= 1 << j;
                view.Hidden = hidden; part.SelectedIndex = 0;
                foreach (int j in Enumerable.Range(0, 6)) checks[j].IsChecked = view.Visible(j);
                RefreshView(); Appear(stage);
            };
        }
        toggle.Click += (_, _) => { flat = !flat; RefreshView(); };
        part.SelectionChanged += (_, _) => { view.Part = part.SelectedIndex - 1; foreach (int i in Enumerable.Range(0, 6)) checks[i].IsChecked = view.Visible(i); view.PanX = view.PanY = 0; view.Zoom = 1; RefreshView(); };
        var lines = new CheckBox { Content = "Сетка", IsChecked = view.Grid, Foreground = B(Ink), Margin = new(8) };
        lines.Click += (_, _) => { view.Grid = lines.IsChecked == true; RefreshView(); };
        var slim = new CheckBox { Content = "Узкие руки", Foreground = B(Ink), IsChecked = skin.Slim, Margin = new(8), VerticalAlignment = VerticalAlignment.Center };
        var mirror = Tip(new CheckBox { Content = "Зеркально на руках и ногах", IsChecked = mirrorLimbs, Foreground = B(Ink), Margin = new(6) }, "Повторять мазки и заливку на парной конечности, даже если она скрыта");
        mirror.Click += (_, _) => mirrorLimbs = mirror.IsChecked == true;
        var surface = ModelView.SurfaceFor(skin.Slim);
        var paintPanel = PaintPanel(() => { if (history.Count > 0) { var prev = skin.Slim; skin = history[^1]; history.RemoveAt(history.Count - 1); slim.IsChecked = skin.Slim; Draw(); if (prev != skin.Slim) ShowPage(5); } }, out var pick);
        void Draw(bool changed = true) { RefreshView(); if (changed) { dirty = true; timer.Stop(); timer.Start(); } }
        void Remember() { history.Add(skin with { Pixels = [.. skin.Pixels] }); if (history.Count > 50) history.RemoveAt(0); }
        int last = -1;
        var touched = new bool[4096]; PaintTool strokeTool = default; Color ink = default; int strength = 0; bool remembered = false, filled = false;
        void BeginStroke(bool erase = false) { filled = false; Array.Clear(touched); last = -1; strokeTool = erase ? PaintTool.Eraser : paintTool; ink = paintColor; strength = intensity; remembered = false; }
        bool InkPixel(int id)
        {
            if (strokeTool == PaintTool.Pick) { pick(ReadPixel(id)); return false; }
            bool ApplyPair(int pixel)
            {
                bool changed = ApplyPixel(pixel);
                int pair = surface.Mirror(pixel);
                if (mirrorLimbs && pair >= 0) changed |= ApplyPixel(pair);
                return changed;
            }
            if (strokeTool != PaintTool.Fill) return ApplyPair(id);
            if (filled) return false;
            filled = true;
            bool any = false;
            foreach (int pixel in surface.Region(id, ReadPixel)) any |= ApplyPair(pixel);
            return any;
        }
        bool ApplyPixel(int id)
        {
            Color prev = ReadPixel(id);

            if (touched[id]) return false; touched[id] = true;
            Color next = PaintResult(prev, strokeTool, ink, strength);
            if (prev == next) return false;
            if (!remembered) { Remember(); remembered = true; }
            Put(id, next); return true;
        }
        void Paint(MouseEventArgs e)
        {
            var p = e.GetPosition(board); if (p.X < 0 || p.Y < 0 || p.X >= 448 || p.Y >= 448) { last = -1; return; }
            int x = (int)p.X / 7, y = (int)p.Y / 7, i = x + y * 64;
            if (!allowed[i]) { last = -1; return; }
            if (i == last) return;
            if (strokeTool == PaintTool.Pick) { last = i; pick(ReadPixel(i)); return; }
            bool changed = false;
            if (last < 0) last = i;
            int dx = x - last % 64, dy = y - last / 64, len = Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dy)));
            for (int k = 0; k <= len; k++) { int dest = last + dx * k / len + 64 * (dy * k / len); if (allowed[dest]) changed |= InkPixel(dest); }
            last = i; if (changed) Draw();
        }
        board.MouseDown += (_, e) => { if (e.ChangedButton is not (MouseButton.Left or MouseButton.Right)) return; BeginStroke(e.ChangedButton == MouseButton.Right); Paint(e); board.CaptureMouse(); e.Handled = true; };
        board.MouseMove += (_, e) => { if (board.IsMouseCaptured) Paint(e); }; board.MouseUp += (_, _) => board.ReleaseMouseCapture();
        Point anchor = default; MouseButton? drag = null;

        var spin = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        void ResetView()
        {
            spin.Stop(); if (!SystemParameters.ClientAreaAnimation) { view.Yaw = .48; view.Pitch = .19; view.PanX = view.PanY = 0; view.Zoom = 1; RefreshView(); return; }
            double y = Math.IEEERemainder(view.Yaw, Math.PI * 2), pitch = view.Pitch, z = view.Zoom, x = view.PanX, h = view.PanY;
            var watch = Stopwatch.StartNew();
            spin = new() { Interval = TimeSpan.FromMilliseconds(16) };
            spin.Tick += (_, _) =>
            {
                double f = Math.Pow(Math.Max(0, 1 - watch.Elapsed.TotalMilliseconds / 230), 3);
                view.Yaw = .48 + (y - .48) * f; view.Pitch = .19 + (pitch - .19) * f; view.Zoom = 1 + (z - 1) * f; view.PanX = x * f; view.PanY = h * f;
                RefreshView(); if (f <= 0) spin.Stop();
            }; spin.Start();
        }
        void Stroke(Point pos)
        {
            var delta = pos - anchor; int n = Math.Clamp((int)delta.Length + 1, 1, 700); bool changed = false;
            for (int step = 1; step <= n; step++)
            {
                int id = view.Hit(anchor + delta * (step / (double)n));
                if (id < 0 || id == last) continue; last = id;
                changed |= InkPixel(id);
            }
            if (changed) Draw();
        }
        stage.MouseDown += (_, e) =>
        {
            if (flat || drag != null) return;
            spin.Stop(); anchor = e.GetPosition(stage); last = -1;
            if (e.ChangedButton == MouseButton.Left)
            {
                if (view.Hit(anchor) < 0) return;
                BeginStroke(); Stroke(anchor);
            }
            drag = e.ChangedButton; stage.CaptureMouse(); e.Handled = true;
        };
        stage.MouseMove += (_, e) =>
        {
            if (flat || drag == null) return; var pos = e.GetPosition(stage); var delta = pos - anchor;
            if (drag == MouseButton.Left) Stroke(pos);
            else
            {
                if (drag == MouseButton.Right) { view.Yaw -= delta.X * .012; view.Pitch = Math.Clamp(view.Pitch + delta.Y * .012, -Math.PI / 2, Math.PI / 2); }
                else { view.PanX += delta.X; view.PanY += delta.Y; }
                RefreshView();
            }
            anchor = pos;
        };
        stage.MouseUp += (_, e) => { if (!flat && drag == e.ChangedButton) { drag = null; stage.ReleaseMouseCapture(); } };
        stage.LostMouseCapture += (_, _) => drag = null;
        stage.PreviewMouseWheel += (_, e) =>
        {
            if (flat) return; spin.Stop(); var p = e.GetPosition(stage); double z = Math.Clamp(view.Zoom * Math.Pow(1.15, e.Delta / 120.0), .5, 6);
            view.PanX += (p.X - 224 - view.PanX) * (1 - z / view.Zoom); view.PanY += (p.Y - 224 - view.PanY) * (1 - z / view.Zoom);
            view.Zoom = z; RefreshView(); e.Handled = true;
        };
        void Save(bool png)
        {
            var f = new UmfSaveFile { Filter = png ? "PNG|*.png" : "UMF|*.atanorskin", FileName = Path.GetFileNameWithoutExtension(Draft) };
            if (f.ShowDialog() == true) { Store.Atomic(f.FileName, png ? Png() : JsonSerializer.SerializeToUtf8Bytes(skin)); status.Text = "Сохранено • " + f.FileName; }
        }
        slim.Click += (_, _) => { Remember(); skin = skin with { Slim = slim.IsChecked == true }; Draw(); ShowPage(5); };
        Draw(false);
        var rename = SkinActions(() => Draft, () => Path.GetFileNameWithoutExtension(Draft), null, () => RenameSkin(Draft, Path.GetFileNameWithoutExtension(Draft), newPath =>
        {
            status.Text = "Новое имя • " + Path.GetFileNameWithoutExtension(newPath);
            foreach (Button tab in menu.Children) if (tab.ToolTip is string hint && hint.Contains("ЛКМ")) tab.ToolTip = Path.GetFileNameWithoutExtension(newPath) + " · ЛКМ — рисовать, ПКМ — вращать в 3D или стереть на развёртке";
        }));
        var settings = Card(Stack(Split(Row(part, toggle), Btn("Сброс вида", ResetView)), Split(Row(layer, reveal), Row(slim, lines)), Split(T("Колесо — масштаб  ·  СКМ — сдвиг", 13, Muted), Btn("Показать все части", () => { view.Hidden = 0; part.SelectedIndex = 0; foreach (var box in checks) box.IsChecked = true; RefreshView(); Appear(stage); }))), PanelBg, 9); settings.Width = 508;
        var sidebar = Stack(settings, paintPanel); sidebar.Width = 508;
        return Stack(Row(Btn("‹ Мои скины", () => ShowPage(2)), rename, Btn("Сохранить", () => Save(false)), Btn("Экспорт PNG", () => Save(true)), Btn("Применить скин", Upload, true)),
        Row(Stack(Card(stage, PanelBg, 8), Card(Stack(parts, mirror), PanelBg, 4)), new Border { Width = 12 }, sidebar));
    }
}
