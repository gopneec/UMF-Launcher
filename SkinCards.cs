partial class Shell
{
    static bool ValidSkinName(string name) => name.Length is > 0 and <= 64 &&
        name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !name.EndsWith('.') &&
        !Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)", RegexOptions.IgnoreCase);

    string RenameProject(string path, string name)
    {
        name = name.Trim();
        if (!ValidSkinName(name)) throw new IOException("Введите допустимое имя от 1 до 64 символов.");
        var target = Path.Combine(Skins, name + ".atanorskin");
        if (path == target) return path;
        if (!string.Equals(path, target, StringComparison.OrdinalIgnoreCase) && File.Exists(target))
            throw new IOException("Такое имя уже занято. Выберите другое.");
        bool active = string.Equals(path, Draft, StringComparison.OrdinalIgnoreCase);
        if (active) AutoSave();
        File.Move(path, target);
        if (active) editing = target;
        return target;
    }
    void RenameSkin(string path, string oldName, Action<string> renamed)
    {
        var dialog = Dialog("Переименовать скин", 444);
        var field = Field(oldName, 376); field.MaxLength = 64;
        var error = T("", 14, "FFAB98"); error.TextWrapping = TextWrapping.Wrap;
        var save = Btn("Переименовать", () =>
        {
            try
            {
                var target = RenameProject(path, field.Text);
                renamed(target); dialog.DialogResult = true;
            }
            catch (Exception ex) { error.Text = ex.Message; }
        }, true);
        save.IsDefault = true;
        var actions = Row(Btn("Отмена", dialog.Close), save); actions.HorizontalAlignment = HorizontalAlignment.Right;
        dialog.Body = Card(Stack(T("Название в галерее", 16, Ink, true), field, error, actions), PanelBg, 20);
        dialog.Loaded += (_, _) => { field.Focus(); field.SelectAll(); };
        dialog.ShowDialog();
    }

    void DeleteSkinProject(string path)
    {
        File.Delete(path);
        if (!string.Equals(path, Draft, StringComparison.OrdinalIgnoreCase)) return;
        timer.Stop(); dirty = false; editing = null; history.Clear(); modelView = null; NewSkin();
    }
    Button SkinActions(Func<string> path, Func<string> title, Action? edit, Action rename)
    {
        var button = Tip(Btn("•••", () => { }), "Действия со скином");
        var popup = new Popup { PlacementTarget = button, Placement = PlacementMode.Bottom, AllowsTransparency = true, StaysOpen = false, PopupAnimation = PopupAnimation.Slide };
        var panel = Stack(); panel.Width = 186;
        void Entry(string label, Action action, bool danger = false)
        {
            void Invoke() { popup.IsOpen = false; Dispatcher.InvokeAsync(() => { try { action(); } catch (Exception ex) { Error(ex); } }); }
            panel.Children.Add(danger ? Danger(label, Invoke) : Btn(label, Invoke));
        }
        if (edit != null) Entry("Редактировать", edit);
        Entry("Переименовать", rename);
        Entry("Удалить", () =>
        {
            if (!Confirm($"Удалить скин «{title()}» с этого компьютера? Это действие нельзя отменить.", "Удалить", "Отмена", true, "Удаление скина")) return;
            DeleteSkinProject(path()); ShowPage(2);
        }, true);
        popup.Child = Card(panel, "202622", 6);
        panel.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) popup.IsOpen = false; };
        button.Click += (_, _) => { popup.IsOpen = true; panel.Children[0].Focus(); };
        return button;
    }

    Border CreateSkinTile(ModelView renderer, SkinMotion motion)
    {
        var button = Btn("", CreateSkinDialog, true);
        var plus = new Canvas { Width = 15, Height = 17, Margin = new(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center, SnapsToDevicePixels = true };
        var shape = Geometry.Parse("M5,0 H10 V5 H15 V10 H10 V15 H5 V10 H0 V5 H5 Z");
        shape.Freeze();
        foreach (var (offset, fill) in new[] { (2, "104A27"), (0, "F1FFF4") })
        {
            var glyph = new System.Windows.Shapes.Path { Data = shape, Fill = B(fill) };
            RenderOptions.SetEdgeMode(glyph, EdgeMode.Aliased);
            Canvas.SetTop(glyph, offset);
            plus.Children.Add(glyph);
        }
        var label = new TextBlock { Text = "Создать скин", VerticalAlignment = VerticalAlignment.Center };
        button.Content = Row(plus, label);
        System.Windows.Automation.AutomationProperties.SetName(button, "Создать скин");
        var gray = new byte[64 * 64 * 4];
        var outer = renderer.MaskForOuter(false);
        for (int i = 0; i < outer.Length; i++)
        {
            if (outer[i]) continue;
            int x = i % 64, y = i / 64;
            byte shade = y < 16 ? (byte)88 : (y >= 48 ? x < 32 : x < 16) ? (byte)68 : (byte)80;
            gray[4 * i] = gray[4 * i + 1] = gray[4 * i + 2] = shade;
            gray[4 * i + 3] = 255;
        }
        var model = new Image { Source = new WriteableBitmap(renderer.Render(gray, false)), Width = 168, Height = 168 };
        RenderOptions.SetBitmapScalingMode(model, BitmapScalingMode.NearestNeighbor);
        var header = Split(T("Новый скин", 15, Ink, true), new Border());
        header.Height = 30;
        header.Margin = new(0);
        var preview = Card(model, "1B2729", 3);
        var content = Stack(header, preview, button);
        content.Width = 176;
        var card = Card(content, PanelBg, 12);
        card.Height = 280; card.Margin = new(0, 0, 12, 12);
        card.ToolTip = "Создать свой скин или загрузить из файла";
        card.Cursor = Cursors.Hand;
        card.MouseLeftButtonUp += (_, e) =>
        {
            if (button.IsMouseOver) return;
            e.Handled = true;
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
        motion.Attach(card, model, new Project(gray, false));
        return card;
    }

    sealed class SkinMotion
    {
        readonly ModelView renderer = new(168) { Grid = false, Outer = true };
        readonly Stopwatch clock = new();
        Image? active;
        BitmapSource? still;
        Project? project;
        double? released;
        public void Attach(Border card, Image image, Project item)
        {
            card.MouseEnter += (_, _) =>
            {
                if (!SystemParameters.ClientAreaAnimation) return;
                Stop();
                still = (BitmapSource)image.Source;
                active = image; project = item; released = null; clock.Restart();
                CompositionTarget.Rendering += Frame;
            };
            card.MouseLeave += (_, _) => { if (active == image) released = clock.Elapsed.TotalSeconds; };
            card.Unloaded += (_, _) => { if (active == image) Stop(); };
        }
        void Stop()
        {
            if (active == null) return;
            CompositionTarget.Rendering -= Frame;
            active.Source = still; active = null; project = null; still = null; clock.Reset();
        }
        static float Ease(double x)
        {
            float a = (float)Math.Clamp(x, 0, 1);
            return a * a * (3 - 2 * a);
        }
        internal static ModelView.Pose Inspect(double t, float strength)
        {
            float Pulse(double start, double peak, double hold, double end) =>
                strength * Ease((t - start) / (peak - start)) * (1 - Ease((t - hold) / (end - hold)));
            float left = Pulse(.08, .58, .98, 1.52), right = Pulse(1.05, 1.55, 1.99, 2.52);
            float glance = Pulse(0, .42, .93, 1.46) - Pulse(.98, 1.48, 2, 2.49);
            float down = Pulse(.04, .47, 2.08, 2.63);
            return new(-.46f * glance, .5f * down + .14f * Pulse(2.06, 2.27, 2.3, 2.67),
                left * 1.22f + .08f * down, right * 1.22f + .08f * down, .2f * glance, .81f * glance - .48f * down);
        }
        void Frame(object? sender, EventArgs e)
        {
            double t = clock.Elapsed.TotalSeconds;
            if (active == null || project == null || !active.IsVisible || t >= 2.68) { Stop(); return; }
            float strength = released is double start ? 1 - Ease((t - start) / .18) : 1;
            if (strength <= 0) { Stop(); return; }
            var pose = Inspect(released ?? t, strength);
            var frame = renderer.Render(project.Pixels, project.Slim, pose);
            if (active.Source != frame) active.Source = frame;
        }
    }
}
