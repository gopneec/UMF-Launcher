partial class Shell
{
    string Templates => Directory.CreateDirectory(Path.Combine(Store.Home, "templates")).FullName;
    void CreateSkinDialog()
    {
        if (!Online) return;
        var dialog = Dialog("Создать скин", 480);

        var name = Field("", 235); name.MaxLength = 48;
        var slim = new CheckBox { Content = "Узкие руки", Foreground = B(Ink), Margin = new(8) };
        bool import = false;
        var panel = Stack(T("Создать скин", 24, Ink, true), T("Использовать готовый файл", 15, Muted),
            IconButton("\uE8E5", "Загрузить PNG или проект", () => { import = true; dialog.DialogResult = true; }),
            new Border { Height = 14 }, T("Создать свой", 17, Ink, true), Row(T("Название"), name), slim,
            Row(Btn("Создать свой", () => dialog.DialogResult = true, true), Btn("Отмена", () => dialog.DialogResult = false)));
        panel.Margin = new(24);
        dialog.Body = panel; dialog.Loaded += (_, _) => { Appear(panel); name.Focus(); };
        if (dialog.ShowDialog() != true) return;
        if (import) ImportSkin(); else EditSkin(new Project(new byte[64 * 64 * 4], slim.IsChecked == true), name.Text);
    }
    static readonly HashSet<string> Defaults = new(StringComparer.OrdinalIgnoreCase) { "steve", "alex", "ari", "efe", "kai", "makena", "noor", "sunny", "zuri" };
    int ImportDefaultSkins(string path)
    {
        if (!path.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
        {
            var id = Path.GetFileNameWithoutExtension(path);
            if (!Defaults.Contains(id)) return 0;
            var project = LoadSkin(path) with { Slim = id.ToLowerInvariant() is "alex" or "ari" or "kai" or "sunny" };
            Store.Atomic(Path.Combine(Templates, id + ".atanorskin"), JsonSerializer.SerializeToUtf8Bytes(project)); return 1;
        }
        using var jar = ZipFile.OpenRead(path);
        int count = 0;
        foreach (var entry in jar.Entries)
        {
            var match = Regex.Match(entry.FullName, @"^assets/minecraft/textures/entity/(?:player/(wide|slim)/)?([a-z]+)\.png$");
            if (!match.Success || entry.Length > 1000000 || !Defaults.Contains(match.Groups[2].Value)) continue;
            var id = match.Groups[2].Value;
            bool slim = match.Groups[1].Success ? match.Groups[1].Value == "slim" : id == "alex";
            using var png = new MemoryStream(); using (var f = entry.Open()) f.CopyTo(png); png.Position = 0;
            var project = ReadPng(png) with { Slim = slim };
            string name = char.ToUpperInvariant(id[0]) + id[1..] + (slim ? " · Slim" : " · Classic");
            Store.Atomic(Path.Combine(Templates, name + ".atanorskin"), JsonSerializer.SerializeToUtf8Bytes(project)); count++;
        }
        return count;
    }
    List<(string name, Project skin)> InstalledTemplates()
    {
        var result = new List<(string, Project)>();
        var paths = Directory.GetDirectories(Store.Packs).Prepend(dir).Distinct().Select(d => Path.Combine(d, "versions")).Where(Directory.Exists);
        foreach (var folder in paths)
        {
            foreach (var version in Directory.GetDirectories(folder).OrderByDescending(Directory.GetLastWriteTimeUtc))
            {
                var file = Path.Combine(version, Path.GetFileName(version) + ".jar");
                if (!File.Exists(file)) continue;
                try
                {
                    using var archive = ZipFile.OpenRead(file);
                    foreach (var id in Defaults.OrderBy(x => x == "steve" ? 0 : x == "alex" ? 1 : 2))
                    {
                        foreach (string type in id is "alex" or "ari" or "kai" or "sunny" ? new[] { "slim", "wide" } : new[] { "wide", "slim" })
                        {
                            var entry = archive.GetEntry($"assets/minecraft/textures/entity/player/{type}/{id}.png");
                            if (entry == null || entry.Length > 1000000) continue;
                            using var png = new MemoryStream(); using (var f = entry.Open()) f.CopyTo(png); png.Position = 0;
                            result.Add((char.ToUpperInvariant(id[0]) + id[1..] + (type == "slim" ? " · Slim" : " · Classic"), ReadPng(png) with { Slim = type == "slim" }));
                        }
                    }
                    if (result.Count > 0) return result;
                }
                catch { result.Clear(); }
            }
        }
        return result;
    }
}
