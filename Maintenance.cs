partial class Store
{
    static bool Matches(string version, string range)
    {
        if (range == "*") return true;
        if (!Version.TryParse(version.Split('+', '-')[0], out var v)) return false;
        foreach (var part in range.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var match = Regex.Match(part, @"^(>=|<=|>|<|=)?(\d+\.\d+(?:\.\d+)?)(\.x)?$");
            if (!match.Success || !Version.TryParse(match.Groups[2].Value, out var n)) return false;
            if (match.Groups[3].Success) { if (n.Major != v.Major || n.Minor != v.Minor) return false; continue; }
            if (!(match.Groups[1].Value switch { ">=" => v >= n, "<=" => v <= n, ">" => v > n, "<" => v < n, _ => v == n })) return false;
        }
        return range.Length > 0;
    }
    public static List<string> Issues(Pack p)
    {
        var result = new List<string>();
        var all = p.Mods.Where(m => m.Kind == 0).ToArray();
        var versions = new Dictionary<string, string> { { "minecraft", p.Game }, { p.Family == "Fabric" ? "fabricloader" : p.Family.ToLowerInvariant(), p.Loader } };
        var data = new List<(Mod, JsonNode)>();
        foreach (var m in all.Where(m => !m.Disabled))
        {
            try
            {
                var meta = Meta(m.Hash, p.Family);
                if (!versions.TryAdd(m.FabricId, m.Number)) result.Add("Повторяется мод " + m.FabricId);
                if (meta["provides"] is JsonArray aliases) foreach (var a in aliases) versions.TryAdd(a!.ToString(), m.Number);
                data.Add((m, meta));
            }
            catch { result.Add(m.Title + " • проверьте JAR и загрузчик"); }
        }
        foreach (var (mod, meta) in data)
        {
            if (meta["jars"] is not JsonArray nested) continue;
            using var jar = ZipFile.OpenRead(Jar(mod.Hash));
            long budget = 64 * 1024 * 1024;
            foreach (var item in nested.Take(256))
            {
                try
                {
                    if (item?["file"]?.ToString() is not string file || jar.GetEntry(file) is not { } child || child.Length > budget) continue;
                    budget -= child.Length;
                    using var bytes = new MemoryStream(Bytes(child, 16777216));
                    using var zip = new ZipArchive(bytes, ZipArchiveMode.Read);
                    if (zip.GetEntry("fabric.mod.json") is not { } entry) continue;
                    var inner = JsonNode.Parse(Bytes(entry, 1048576));
                    if (inner?["id"] is { } name) versions.TryAdd(name.ToString(), inner["version"]?.ToString() ?? "");
                    if (inner?["provides"] is JsonArray provided) foreach (var a in provided) versions.TryAdd(a!.ToString(), "");
                }
                catch { continue; }
            }
        }
        foreach (var (m, j) in data)
        {
            void Dependency(string id, bool conflict, string range = "*")
            {
                if (id == "fabric") id = "fabric-api";
                if (id.StartsWith("fabric-") && id != "fabric-api" && !versions.ContainsKey(id))
                {
                    if (versions.ContainsKey("fabric-api") || conflict) return;
                    if (all.Any(x => x.Disabled && x.FabricId == "fabric-api")) id = "fabric-api";
                }
                if (conflict)
                {
                    if (versions.TryGetValue(id, out var version) && Matches(version, range)) result.Add($"{m.Title} несовместим с {id} {version}");
                }
                else if (!versions.ContainsKey(id))
                {
                    if (all.Any(x => x.Disabled && x.FabricId == id)) result.Add($"{m.Title} требует отключённый мод {id}");

                }
                else if (Regex.IsMatch(range, @"^(>=|<=|>|<|=)?\d+\.\d+(\.\d+)?(\.x)?$") && Version.TryParse(versions[id].Split('+', '-')[0], out _) && !Matches(versions[id], range))
                    result.Add($"{m.Title} требует {id} {range}, установлен {versions[id]}");
            }
            foreach (var key in new[] { "depends", "breaks", "conflicts" })
            {
                if (j[key] is JsonObject deps) foreach (var (id, value) in deps)
                    {
                        if (value is JsonArray ranges) { if (key != "depends") foreach (var r in ranges) Dependency(id, true, r!.ToString()); else Dependency(id, false); }
                        else Dependency(id, key != "depends", value?.ToString() ?? "*");
                    }
                if (j["quilt"]?[key] is JsonArray list) foreach (var d in list)
                    {
                        if (d is JsonValue) Dependency(d.ToString(), key != "depends");
                        if (d is JsonObject obj && obj["id"] is { } qi && obj["optional"]?.ToString() != "true") Dependency(qi.ToString(), key != "depends", obj["versions"]?.ToString() ?? "*");
                    }
            }
            if (j["toml"] is { } raw) foreach (var block in Regex.Split(raw.ToString(), @"(?m)^\s*\[\[dependencies\.[^\]]+\]\]").Skip(1))
                {
                    string Field(string k) => Regex.Match(block.Split("[[")[0], "(?m)^\\s*" + k + "\\s*=\\s*[\"']?([\\w-]+)").Groups[1].Value;
                    if (Field("side") != "SERVER" && Field("modId") != "" && (Field("mandatory") == "true" || Field("type") is "required" or "incompatible")) Dependency(Field("modId"), Field("type") == "incompatible");
                }
        }
        return result.Distinct().ToList();
    }
    public async Task<Dictionary<Mod, Catalog.Choice>> Updates()
    {
        var changes = new Dictionary<Mod, Catalog.Choice>();
        foreach (var m in pack.Mods.Where(x => x.Kind == 0 && x.Source == "Modrinth"))
        {
            status("Проверяю • " + m.Title);
            var versions = await Catalog.Versions(new(m.Source, m.Id, m.Title, ""), pack.Game, 0, m.FabricDependency ? "Fabric" : pack.Family);
            var newer = versions.TakeWhile(v => v.Id != m.Version).FirstOrDefault(v => v.Name.EndsWith("• release"));
            if (newer != null && versions.Any(v => v.Id == m.Version)) changes.Add(m, newer);
        }
        return changes;
    }
    public async Task<Pack> Upgrade(Dictionary<Mod, Catalog.Choice> changes)
    {
        var next = pack with { Mods = pack.Mods.Where(m => !changes.ContainsKey(m)).ToList() };
        var installer = new Store(next, status);
        foreach (var (m, v) in changes.OrderByDescending(x => x.Key.Root))
        {
            await installer.Install(m.Source, m.Id, v.Id, m.Root);
        }
        for (int i = 0; i < next.Mods.Count; i++)
        {
            var item = next.Mods[i];
            if (pack.Mods.Any(x => x.Disabled && x.FabricId == item.FabricId)) next.Mods[i] = item with { Disabled = true };
        }
        return next;
    }
    public static string UndoPath(string root) => Path.Combine(root, "mod-update.json");
    public static void CommitUpdate(string root, Pack before, Pack after)
    {
        Validate(after);
        Atomic(UndoPath(root), JsonSerializer.SerializeToUtf8Bytes(new[] { before, after }));
        Save(root, after);
    }
    public static Pack Undo(string root, Pack current)
    {
        var history = JsonSerializer.Deserialize<Pack[]>(File.ReadAllBytes(UndoPath(root)))!;
        var previous = history[0]; Validate(previous);
        if (!current.Mods.Where(m => m.Kind == 0).SequenceEqual(history[1].Mods.Where(m => m.Kind == 0))) throw new Exception("Список модов изменился после обновления. Откат отменён.");
        var mods = previous.Mods.Where(m => m.Kind == 0).ToList();
        var check = new Store(current, _ => { });
        foreach (var m in mods) check.Inspect(m);
        var next = current with { Mods = [.. mods, .. current.Mods.Where(m => m.Kind != 0)] };
        Save(root, next); File.Delete(UndoPath(root)); return next;
    }
}
partial class Shell
{
    static string Summary(List<string> lines) => string.Join("\n", lines.Take(12)) + (lines.Count > 12 ? $"\nЕщё {lines.Count - 12}" : "");
    void UpdateMods() => Run(async () =>
    {
        var service = new Store(pack, Report);
        var changes = await Task.Run(service.Updates);
        if (changes.Count == 0) { Notice("Для проверенных модов из каталогов новых версий не найдено."); return; }
        var w = Dialog("Обновления модов", 600); var items = Stack();
        var selected = new Dictionary<Mod, CheckBox>();
        foreach (var (m, v) in changes)
        {
            var box = new CheckBox { Content = T(m.Title + "   " + m.Number + "  →  " + v.Name), Foreground = B(Ink), IsChecked = true, Margin = new(4) };
            items.Children.Add(box); selected.Add(m, box);
        }
        var scroll = Scroll(items); scroll.MaxHeight = 310;
        w.Body = Card(Stack(T("Обновления модов", 22, Ink, true), scroll, Row(Btn("Обновить", () => w.DialogResult = true, true), Btn("Отмена", () => w.DialogResult = false))));
        if (w.ShowDialog() != true) return;
        foreach (var (m, b) in selected) if (b.IsChecked != true) changes.Remove(m);
        if (changes.Count == 0) return;
        var next = await Task.Run(() => service.Upgrade(changes));
        if (!await Preflight(next, "Применить обновление?")) return;
        Store.CommitUpdate(dir, pack, next); pack = next; ShowPage(0);
    });
    async Task<bool> Preflight(Pack p, string question)
    {
        var lines = await Task.Run(() => Store.Issues(p));
        return lines.Count == 0 || Confirm(Summary(lines) + "\n\n" + question);
    }
    void Rollback() => Run(async () =>
    {
        if (!Confirm("Вернуть версии модов до последнего обновления?")) return;
        pack = await Task.Run(() => Store.Undo(dir, pack)); ShowPage(0);
    });
    Button ToggleMod(Mod m)
    {
        Button? b = null; b = Btn(m.Disabled ? "○  Выкл" : "●  Вкл", () =>
        {
            var next = pack with { Mods = pack.Mods.Select(x => x == m ? m with { Disabled = !m.Disabled } : x).ToList() };
            Store.Save(dir, next); pack = next;
            if (InstalledCard(b!) is { } row && row.Parent is StackPanel items)
            {
                var index = items.Children.IndexOf(row); var replacement = Installed(m with { Disabled = !m.Disabled });
                items.Children.RemoveAt(index); items.Children.Insert(index, replacement);
            }
        }, !m.Disabled);
        b.Width = 92; b.ToolTip = "Изменить состояние для следующего запуска"; return b;
    }
}
