partial class Store
{
    public static Pack RemoveContent(string root, Pack pack, Mod item)
    {
        if (item.Kind == 0 && RequiredBy(pack, item) is string other)
            throw new Exception("Сначала уберите зависимый мод • " + other);
        var next = pack with { Mods = pack.Mods.Where(x => x != item).ToList() };
        if (item.Kind == 0) { Save(root, next); return next; }
        var file = ExtraPath(root, item);
        if (!File.Exists(file) || next.Mods.Any(x => x.Kind == item.Kind && ExtraPath(root, x) == file))
        {
            Save(root, next); return next;
        }
        // Never move manually changed or linked files, or the user's only copy.
        if (File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Файл является ссылкой • " + file);
        using (var input = File.OpenRead(file))
        {
            if (Convert.ToHexString(SHA256.HashData(input)) != item.Hash) throw new IOException("Файл изменён вручную • " + file);
        }
        if (!File.Exists(Jar(item.Hash))) { Save(root, next); return next; }
        var disabled = file + "." + Guid.NewGuid() + ".disabled";
        File.Move(file, disabled);
        try { Save(root, next); }
        catch { File.Move(disabled, file); throw; }
        return next;
    }
}
partial class Shell
{
    TextBlock? packCount;
    Action<Mod, bool>? refreshCatalog;
    static Border? InstalledCard(FrameworkElement source)
    {
        for (DependencyObject? node = source; node != null; node = VisualTreeHelper.GetParent(node))
            if (node is Border { Tag: Mod } row) return row;
        return null;
    }
    void RemoveItem(Mod m, FrameworkElement source)
    {
        if (busy || InstalledCard(source) is not { } row || row.Parent is not StackPanel list) return;
        if (!Confirm($"Убрать «{m.Title}» из сборки?", "Убрать", "Отмена", true, "Удаление из сборки")) return;
        if (!source.IsLoaded || !pack.Mods.Contains(m)) return;
        Run(() => ApplyRemoval(m, source), quiet: true);
    }
    async Task ApplyRemoval(Mod m, FrameworkElement source)
    {
        if (InstalledCard(source) is not { Parent: StackPanel list } row || !pack.Mods.Contains(m)) return;
        var snapshot = pack; var root = dir;
        pack = await Task.Run(() => Store.RemoveContent(root, snapshot, m));
        refreshCatalog?.Invoke(m, false);
        if (packCount != null) packCount.Text = $"Содержимое сборки   {pack.Mods.Count}";
        Emit(Burst.Broken, Origin(source));
        if (SystemParameters.ClientAreaAnimation && row.IsLoaded)
        {
            var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var duration = TimeSpan.FromMilliseconds(225);
            var shrink = new DoubleAnimation(row.ActualHeight, 0, duration) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } };
            shrink.Completed += (_, _) => done.TrySetResult();
            row.ClipToBounds = true;
            row.BeginAnimation(OpacityProperty, new DoubleAnimation(row.Opacity, 0, TimeSpan.FromMilliseconds(145)));
            row.BeginAnimation(MarginProperty, new ThicknessAnimation(row.Margin, new Thickness(0), duration) { EasingFunction = shrink.EasingFunction });
            row.BeginAnimation(HeightProperty, shrink);
            await Task.WhenAny(done.Task, Task.Delay(460));
        }
        list.Children.Remove(row);
        if (current == 0 && pack.Mods.Count == 0)
        {
            var hint = emptyHint = EmptyPack(); list.Children.Add(hint); Appear(hint);
        }
    }
    static Border EmptyPack() => Card(T("Откройте «Моды», «Шейдеры» или «Текстурпаки» рядом с выбором сборки.", 15, Muted));
}
