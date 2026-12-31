partial class Shell
{
    StackPanel? installedList, catalogResults;
    Border? emptyHint;

    async Task ApplyContentChange(Func<Store, Task> edit, FrameworkElement? source)
    {
        var anchor = Origin(source ?? Keyboard.FocusedElement as FrameworkElement);
        var previous = pack;
        var next = previous with { Mods = [.. previous.Mods] };
        var root = dir;
        var page = body.Content;
        var surface = (Grid)Content;
        var label = T("Установка…", 14, Ink, true);
        var progress = Card(label, "22372C", 9);
        progress.IsHitTestVisible = false;
        progress.HorizontalAlignment = HorizontalAlignment.Right;
        progress.VerticalAlignment = VerticalAlignment.Bottom;
        progress.MaxWidth = 450; progress.Margin = new(20);
        void ReportInstall(string message) => Dispatcher.InvokeAsync(() => { if (progress.Parent != null) label.Text = message; });
        try
        {
            var install = Task.Run(async () =>
            {
                await edit(new Store(next, ReportInstall));
                if (next.Mods.SequenceEqual(previous.Mods)) return;
                var extras = next.Mods.Skip(previous.Mods.Count).Where(x => x.Kind != 0).ToList();
                if (extras.Count > 0) Store.SyncExtras(root, next with { Mods = extras }, additionsOnly: true);
                Store.Save(root, next);
            });
            if (await Task.WhenAny(install, Task.Delay(300)) != install)
            {
                surface.Children.Add(progress); Appear(progress);
            }
            await install;
        }
        finally { surface.Children.Remove(progress); }
        if (root != dir || pack != previous) return;
        pack = next;
        if (page != body.Content) return;
        var additions = next.Mods.ExceptBy(previous.Mods.Select(x => x.Hash), x => x.Hash).ToList();
        if (packCount != null) packCount.Text = $"Содержимое сборки   {next.Mods.Count}";
        foreach (var m in additions) refreshCatalog?.Invoke(m, true);
        if (additions.Count > 0) Emit(Burst.Added, anchor);
        if (installedList is not { } list) return;

        // A dependency may have been promoted to an explicitly installed mod.
        var promoted = previous.Mods.Zip(next.Mods).Where(t => t.First != t.Second).ToDictionary(t => t.First, t => t.Second);
        if (promoted.Count > 0)
            for (int i = 0; i < list.Children.Count; i++)
                if (list.Children[i] is Border { Tag: Mod old } && promoted.TryGetValue(old, out var updated))
                {
                    list.Children.RemoveAt(i); list.Children.Insert(i, Installed(updated));
                }
        var rows = additions.Where(m => current == 0 || m.Kind == current).Select(Installed).ToArray();
        if (rows.Length == 0) return;
        if (emptyHint != null) { list.Children.Remove(emptyHint); emptyHint = null; }
        var viewport = (ScrollViewer)page;
        var results = catalogResults;
        bool pin = viewport.ScrollableHeight > 0 && results is { IsLoaded: true } && source != null && source.IsDescendantOf(results);
        double y = pin ? results!.TranslatePoint(new Point(), viewport).Y : 0;
        double offset = viewport.VerticalOffset;
        double oldHeight = list.ActualHeight;
        foreach (var row in rows) list.Children.Add(row);
        if (pin)
        {
            // Complete both layout passes before the compositor sees the new rows.
            viewport.UpdateLayout();
            double change = results!.TranslatePoint(new Point(), viewport).Y - y;
            viewport.ScrollToVerticalOffset(offset + change);
            viewport.UpdateLayout();
            if (y > 0 && change > 0 && list.Parent is StackPanel section && SystemParameters.ClientAreaAnimation)
            {
                var motion = new TranslateTransform();
                section.RenderTransform = motion;
                motion.BeginAnimation(TranslateTransform.YProperty, Slide(change, 0));
            }
        }
        else if (results != null && SystemParameters.ClientAreaAnimation && list.IsLoaded)
        {
            list.Measure(new Size(viewport.ViewportWidth, double.PositiveInfinity));
            list.ClipToBounds = true;
            list.BeginAnimation(HeightProperty, Slide(oldHeight, list.DesiredSize.Height));
        }
        foreach (var row in rows.Take(12)) Appear(row);
    }
    static DoubleAnimation Slide(double from, double to) => new(from, to, TimeSpan.FromMilliseconds(225))
    {
        FillBehavior = FillBehavior.Stop,
        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
    };
}
