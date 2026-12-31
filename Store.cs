partial class Store
{
    public static string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AtanorLauncher");
    public static string? RootOverride;
    public static string Root => RootOverride ?? Home;
    public static string Packs => Path.Combine(Root, "packs");
    public static string Cache => Path.Combine(Root, "cache");
    public static string Jar(string hash) => Path.Combine(Cache, hash + ".jar");
    public static void Atomic(string dest, byte[] data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        string temp = dest + ".tmp-" + Guid.NewGuid().ToString("N");
        File.WriteAllBytes(temp, data); File.Move(temp, dest, true);
    }
    public static void Validate(Pack p)
    {
        if (p.Avatar?.Length > 200000 || p.Format != 1 || string.IsNullOrWhiteSpace(p.Name) || p.Name.Length > 80 || !Regex.IsMatch(p.Game, @"\A(?:1|[2-9]\d)\.\d{1,2}(\.\d{1,2})?\z") || !Loaders.Names.Contains(p.Family) || !Loaders.ValidBuild(p.Loader) || p.Mods.Count > 600 || p.Mods.Any(x => x.Kind is not (0 or 6 or 7) || !Regex.IsMatch(x.FabricId, @"\A[a-z][a-z0-9_-]{0,63}\z") || !Regex.IsMatch(x.Hash, @"\A[A-F0-9]{64}\z") || x.Source is not ("Local" or "Modrinth" or "CurseForge"))) throw new Exception("Некорректный манифест или версия игры");
    }
    public static Pack Read(string file)
    {
        var p = JsonSerializer.Deserialize<Pack>(File.ReadAllBytes(file))!; Validate(p); return p;
    }
    public static void Save(string dir, Pack p)
    {
        Validate(p); Atomic(Path.Combine(dir, "pack.json"), JsonSerializer.SerializeToUtf8Bytes(p));
    }
    static string ExtraPath(string dir, Mod m)
    {
        var title = Regex.Replace(m.Title, @"[^\p{L}0-9 _-]", "").Trim();
        return Path.Combine(dir, m.Kind == 6 ? "shaderpacks" : "resourcepacks", "Atanor-" + title[..Math.Min(45, title.Length)] + "-" + m.Hash[..12] + ".zip");
    }
    public static void SyncExtras(string dir, Pack p, bool additionsOnly = false)
    {
        foreach (int kind in new[] { 6, 7 })
        {
            string folder = Path.Combine(dir, kind == 6 ? "shaderpacks" : "resourcepacks");
            var wanted = new HashSet<string>();
            foreach (var m in p.Mods.Where(m => m.Kind == kind))
            {
                Directory.CreateDirectory(folder);
                var path = ExtraPath(dir, m);
                wanted.Add(path);
                if (File.Exists(path)) { using var old = File.OpenRead(path); if (Convert.ToHexString(SHA256.HashData(old)) == m.Hash) continue; throw new Exception("Файл изменён вручную • " + path); }
                using var input = File.OpenRead(Jar(m.Hash));
                if (Convert.ToHexString(SHA256.HashData(input)) != m.Hash) throw new Exception("Повреждён кеш • " + m.Title);
                input.Position = 0; var tmp = path + "." + Guid.NewGuid(); using (var dst = File.Create(tmp)) input.CopyTo(dst); File.Move(tmp, path);
            }
            if (!additionsOnly && Directory.Exists(folder)) foreach (var path in Directory.GetFiles(folder, "Atanor-*.zip"))
                {
                    if (wanted.Contains(path)) continue;
                    string hash; using (var file = File.OpenRead(path)) hash = Convert.ToHexString(SHA256.HashData(file));
                    if (path.EndsWith("-" + hash[..12] + ".zip") && File.Exists(Jar(hash))) File.Move(path, path + "." + Guid.NewGuid() + ".disabled");
                }
        }
    }
    public async Task EnsureContent(string dir)
    {
        foreach (var m in pack.Mods.Where(m => m.Kind != 0 || !m.Disabled))
        {
            if (File.Exists(Jar(m.Hash))) continue;
            string local = m.Kind == 0 ? Path.Combine(dir, "mods", "mod-" + m.FabricId + ".jar") : ExtraPath(dir, m);
            if (File.Exists(local) && new FileInfo(local).Length <= 268435456)
            {
                var bytes = await File.ReadAllBytesAsync(local);
                if (Convert.ToHexString(SHA256.HashData(bytes)) == m.Hash) { Put(bytes, m.Hash); continue; }
            }
            if (m.Source != "Modrinth") throw new IOException("Добавьте исходный файл в сборку: " + m.Title);
            status("Установка • " + m.Title);
            var release = await Catalog.Resolve(m.Source, pack.Game, m.Id, m.Version, m.Kind, m.FabricDependency && pack.Family == "Quilt" ? "Fabric" : pack.Family);
            await Fetch(release, m.Hash);
        }
        Prepare(dir, pack);
    }
    public static void Prepare(string dir, Pack p)
    {
        SyncExtras(dir, p);
        p = p with { Mods = p.Mods.Where(x => x.Kind == 0 && !x.Disabled).ToList() };
        var target = Path.Combine(dir, "mods");
        if (Directory.Exists(target) && Directory.GetFileSystemEntries(target).Length == p.Mods.Count && p.Mods.All(m =>
        {
            string file = Path.Combine(target, "mod-" + m.FabricId + ".jar"); if (!File.Exists(file)) return false;
            using var stream = File.OpenRead(file); return Convert.ToHexString(SHA256.HashData(stream)) == m.Hash;
        })) return; var temp = Path.Combine(dir, "stage-" + Guid.NewGuid());
        Directory.CreateDirectory(temp);
        try
        {
            foreach (var m in p.Mods)
            {
                using var s = File.OpenRead(Jar(m.Hash));
                if (Convert.ToHexString(SHA256.HashData(s)) != m.Hash) throw new Exception("Повреждён файл " + m.Title);
                s.Position = 0; using var dst = File.Create(Path.Combine(temp, "mod-" + m.FabricId + ".jar")); s.CopyTo(dst);
            }
            var previous = Path.Combine(dir, "previous-" + Guid.NewGuid());
            if (Directory.Exists(target)) Directory.Move(target, previous);
            try { Directory.Move(temp, target); } catch { if (Directory.Exists(previous)) Directory.Move(previous, target); throw; }
            if (Directory.Exists(previous))
            {
                foreach (var old in Directory.GetFiles(previous, "mod-*.jar"))
                {
                    if (File.GetAttributes(old).HasFlag(FileAttributes.ReparsePoint)) continue;
                    string hash; using (var input = File.OpenRead(old)) hash = Convert.ToHexString(SHA256.HashData(input));
                    if (File.Exists(Jar(hash))) File.Delete(old);
                }
                if (!Directory.EnumerateFileSystemEntries(previous).Any()) Directory.Delete(previous);
            }
        }
        finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
    }
    public static void Export(string dest, Pack p, bool local)
    {
        var tmp = dest + ".tmp-" + Guid.NewGuid();
        using (var zip = ZipFile.Open(tmp, ZipArchiveMode.Create))
        {
            using (var stream = zip.CreateEntry("pack.json").Open()) JsonSerializer.Serialize(stream, p);
            if (local) foreach (var m in p.Mods.Where(x => x.Source == "Local")) zip.CreateEntryFromFile(Jar(m.Hash), m.Hash + ".jar", CompressionLevel.NoCompression);
        }
        File.Move(tmp, dest, true);
    }
    static byte[] Bytes(ZipArchiveEntry entry, int limit)
    {
        if (entry.Length > limit) throw new Exception("Слишком большой файл");
        using var s = entry.Open(); byte[] b = new byte[(int)entry.Length]; s.ReadExactly(b); return b;
    }
    public static Pack Manifest(string dest)
    {
        using var zip = ZipFile.OpenRead(dest); var p = JsonSerializer.Deserialize<Pack>(Bytes(zip.GetEntry("pack.json")!, 4000000))!;
        Validate(p); return p;
    }
    public static async Task<Pack> Import(string dest, Action<string> progress)
    {
        var p = Manifest(dest);
        using var zip = ZipFile.OpenRead(dest);
        var output = p with { Mods = [] }; var installer = new Store(output, progress);
        foreach (var m in p.Mods)
        {
            progress(m.Title);
            if (!File.Exists(Jar(m.Hash)))
            {
                if (m.Source == "CurseForge") throw new Exception($"Нет файла «{m.Title}» из старого каталога. Добавьте исходный JAR или ZIP в другую сборку и повторите импорт.");
                if (m.Source == "Local")
                {
                    var entry = zip.GetEntry(m.Hash + ".jar") ?? throw new Exception("Нужен локальный JAR «" + m.Title + "». Добавьте его в другую сборку или экспортируйте с файлами.");
                    installer.Put(Bytes(entry, 268435456), m.Hash);
                }
                else
                {
                    var r = await Catalog.Resolve(m.Source, p.Game, m.Id, m.Version, m.Kind, m.FabricDependency && p.Family == "Quilt" ? "Fabric" : p.Family);
                    await installer.Fetch(r, m.Hash);
                }
            }
            var actual = installer.Inspect(m);
            if (actual.FabricId != m.FabricId || output.Mods.Any(x => x.FabricId == actual.FabricId)) throw new Exception("Ошибка ID " + m.Title);
            output.Mods.Add(actual);
        }
        return output;
    }
    readonly Pack pack; readonly Action<string> status;
    public Store(Pack p, Action<string> report) { pack = p; status = report; Directory.CreateDirectory(Cache); }
    string Put(byte[] b, string expected = "")
    {
        var hash = Convert.ToHexString(SHA256.HashData(b));
        if (expected != "" && expected != hash) throw new Exception("SHA-256 не совпадает с манифестом");
        Atomic(Jar(hash), b); return hash;
    }
    async Task<string> Fetch(Release r, string expected = "")
    {
        var u = new Uri(r.Url);
        if (u.Scheme != "https" || u.Host != "cdn.modrinth.com") throw new Exception("Неизвестный CDN");
        if (!Regex.IsMatch(r.Sha1, "^[0-9A-Fa-f]{40}$")) throw new InvalidDataException();
        var link = Path.Combine(Cache, "index", r.Sha1.ToUpperInvariant());
        if (File.Exists(link))
        {
            var id = await File.ReadAllTextAsync(link);
            if (Regex.IsMatch(id, "^[A-F0-9]{64}$") && (expected == "" || id == expected) && File.Exists(Jar(id)))
            {
                using var existing = File.OpenRead(Jar(id));
                if (Convert.ToHexString(SHA1.HashData(existing)).Equals(r.Sha1, StringComparison.OrdinalIgnoreCase)) return id;
            }
        }
        using var res = await Catalog.Http.GetAsync(u, HttpCompletionOption.ResponseHeadersRead);
        res.EnsureSuccessStatusCode(); await res.Content.LoadIntoBufferAsync(268435456);
        var b = await res.Content.ReadAsByteArrayAsync();
        if (!Convert.ToHexString(SHA1.HashData(b)).Equals(r.Sha1, StringComparison.OrdinalIgnoreCase)) throw new Exception("Хеш не совпадает с каталогом");
        var stored = Put(b, expected); Atomic(link, System.Text.Encoding.ASCII.GetBytes(stored)); return stored;
    }
    public static string? RequiredBy(Pack p, Mod dep)
    {
        foreach (var other in p.Mods.Where(x => x != dep && x.Kind == 0))
        {
            if (Meta(other.Hash, p.Family)["depends"] is JsonObject deps && deps.Any(pair => pair.Key == dep.FabricId ||
            dep.FabricId == "fabric-api" && (pair.Key == "fabric" || pair.Key.StartsWith("fabric-")))) return other.Title;
        }
        return null;
    }
    public static byte[]? ModIcon(string hash)
    {
        var icon = Meta(hash)["icon"];
        var path = icon is JsonObject sizes ? sizes.FirstOrDefault().Value?.ToString() : icon?.ToString();
        if (string.IsNullOrEmpty(path)) return null;
        using var jar = ZipFile.OpenRead(Jar(hash));
        return jar.GetEntry(path) is { } e ? Bytes(e, 4000000) : null;
    }
    static JsonNode Meta(string hash, string family = "Fabric")
    {
        using var z = ZipFile.OpenRead(Jar(hash));
        if (Loaders.Installer(family))
        {
            var entry = z.GetEntry(family == "Forge" ? "META-INF/mods.toml" : "META-INF/neoforge.mods.toml");
            if (entry == null && family == "NeoForge") entry = z.GetEntry("META-INF/mods.toml");
            if (entry == null) throw new Exception("Нет описания мода " + family);
            string raw = System.Text.Encoding.UTF8.GetString(Bytes(entry, 1048576));
            string section = Regex.Split(raw, @"(?m)^\s*\[\[mods\]\]")[1];
            string Read(string key) => Regex.Match(section, "(?m)^\\s*" + key + "\\s*=\\s*[\"']([^\"']+)").Groups[1].Value;
            var id = Read("modId"); var version = Read("version");
            return new JsonObject { ["toml"] = raw, ["id"] = id, ["name"] = Read("displayName") == "" ? id : Read("displayName"), ["version"] = version.Contains((char)36) ? "" : version };
        }
        if (family == "Quilt" && z.GetEntry("quilt.mod.json") is { } q)
        {
            var loader = JsonNode.Parse(Bytes(q, 1048576))!["quilt_loader"]!;
            return new JsonObject { ["quilt"] = loader.DeepClone(), ["id"] = loader["id"]!.ToString(), ["name"] = loader["metadata"]?["name"]?.ToString(), ["version"] = loader["version"]!.ToString() };
        }
        return JsonNode.Parse(Bytes(z.GetEntry("fabric.mod.json") ?? throw new Exception("В JAR отсутствует fabric.mod.json"), 1048576), documentOptions: new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip })!;
    }
    Mod Inspect(Mod m)
    {
        using (var f = File.OpenRead(Jar(m.Hash))) if (Convert.ToHexString(SHA256.HashData(f)) != m.Hash) throw new Exception("Повреждён кеш");
        if (m.Kind != 0)
        {
            using var zip = ZipFile.OpenRead(Jar(m.Hash));
            if (m.Kind == 6 ? !zip.Entries.Any(e => e.FullName.StartsWith("shaders/", StringComparison.Ordinal)) : zip.GetEntry("pack.mcmeta") == null)
                throw new Exception("ZIP не соответствует выбранному типу • " + m.Title);
            return m with { FabricId = "asset" + m.Hash[..24].ToLowerInvariant() };
        }
        var j = Meta(m.Hash, pack.Family); string id = j["id"]!.ToString();
        if (!Regex.IsMatch(id, @"\A[a-z][a-z0-9_-]{0,63}\z")) throw new Exception("Неверный идентификатор мода");
        return m with { FabricId = id, Title = j["name"]?.ToString() ?? id, Number = j["version"]!.ToString() };
    }
    bool Add(Mod m)
    {
        int i = pack.Mods.FindIndex(x => x.FabricId == m.FabricId);
        if (i < 0) { pack.Mods.Add(m); return true; }
        var old = pack.Mods[i];
        if (old.Hash != m.Hash) throw new Exception($"Конфликт {m.FabricId} • {old.Number} и {m.Number}. Оставьте одну версию.");
        if (m.Root) pack.Mods[i] = old with { Root = true }; return false;
    }
    public async Task Install(string source, string id, string pin = "", bool root = true, int depth = 0, int kind = 0, string title = "")
    {
        if (depth > 60 || pack.Mods.Count >= 600) throw new Exception("Слишком много зависимостей");
        int i = pack.Mods.FindIndex(x => x.Source == source && x.Id == id);
        if (i >= 0)
        {
            var m = pack.Mods[i];
            if (pin != "" && pin != m.Version) throw new Exception("Требуется другая версия " + m.Title);
            if (root) pack.Mods[i] = m with { Root = true }; return;
        }
        status($"Поиск • {source} / {id}");
        Release r; bool fabricDependency = false;
        try { r = await Catalog.Resolve(source, pack.Game, id, pin, kind, pack.Family); }
        catch (MissingRelease) when (pack.Family == "Quilt" && !root && kind == 0)
        {
            r = await Catalog.Resolve(source, pack.Game, id, pin, kind, "Fabric"); fabricDependency = true;
        }
        var mod = Inspect(new(source, r.Id, r.Version, title == "" ? id : title, await Fetch(r), "", r.Version, root, kind, fabricDependency));
        if (!Add(mod)) return;
        foreach (var d in r.Requires) await Install(source, d.id, d.version, false, depth + 1, kind);
    }
    public async Task Local(string[] paths, int kind = 0)
    {
        foreach (string path in paths)
        {
            if (new FileInfo(path).Length > 268435456) throw new Exception("JAR больше 256 МБ");
            var hash = Put(await File.ReadAllBytesAsync(path));
            Add(Inspect(new("Local", hash, "", Path.GetFileNameWithoutExtension(path), hash, "", "ZIP", true, kind)));
        }
        if (kind != 0 || pack.Family != "Fabric") return; foreach (var m in pack.Mods.Where(x => x.Source == "Local" && x.Kind == 0).ToArray())
        {
            if (Meta(m.Hash, pack.Family)["depends"] is not JsonObject deps) continue;
            foreach (var (id, range) in deps)
            {
                if (id is "minecraft" or "java" or "fabricloader" || pack.Mods.Any(x => x.FabricId == id)) continue;
                var name = id == "fabric" || id.StartsWith("fabric-") ? "fabric-api" : id;
                if (pack.Mods.Any(x => x.FabricId == name)) continue;
                await Install("Modrinth", name, "", false);
                if (!pack.Mods.Any(x => x.FabricId == name)) throw new Exception("Добавьте вручную " + id + " " + range);
            }
        }
    }
}
