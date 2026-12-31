partial class Store
{
    public static async Task MrPack(string destination, Pack pack, Action<string> progress)
    {
        Validate(pack);
        var mods = pack.Mods.Where(m => !m.Disabled).ToList();
        if (mods.Any(m => m.Source is not ("Local" or "Modrinth"))) throw new Exception("Сначала замените файлы из старого каталога на версии Modrinth или свои файлы.");
        var temp = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        string loader = pack.Family switch { "Fabric" => "fabric-loader", "Quilt" => "quilt-loader", "NeoForge" => "neoforge", "Forge" => "forge", _ => throw new InvalidDataException() };
        try
        {
            using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
            {
                var files = new List<object>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var m in mods)
                {
                    progress("Экспорт Modrinth • " + m.Title);
                    string prefix = m.Kind switch { 6 => "shaderpacks/", 7 => "resourcepacks/", _ => "mods/" };
                    var path = prefix + (m.Kind == 0 ? "mod-" + m.FabricId + ".jar" : Regex.Replace(m.Title, @"[^\p{L}\d_-]", "_")[..Math.Min(45, m.Title.Length)] + "-" + m.Hash[..12] + ".zip");
                    if (!seen.Add(path)) throw new Exception("Дублируется путь " + path);
                    using var file = File.OpenRead(Jar(m.Hash));
                    if (Convert.ToHexString(SHA256.HashData(file)) != m.Hash) throw new Exception("Контрольная сумма не совпадает • " + m.Title);
                    file.Position = 0;
                    if (m.Source == "Local")
                    {
                        using var dest = zip.CreateEntry("overrides/" + path, CompressionLevel.NoCompression).Open();
                        await file.CopyToAsync(dest); continue;
                    }
                    var release = await Catalog.Resolve(m.Source, pack.Game, m.Id, m.Version, m.Kind, m.FabricDependency ? "Fabric" : pack.Family);
                    var uri = new Uri(release.Url);
                    var sha1 = Convert.ToHexString(SHA1.HashData(file)).ToLowerInvariant();
                    if (uri.Scheme != "https" || uri.Host != "cdn.modrinth.com" || !sha1.Equals(release.Sha1, StringComparison.OrdinalIgnoreCase)) throw new Exception("Проверьте выпуск " + m.Title);
                    file.Position = 0;
                    var sha512 = Convert.ToHexString(SHA512.HashData(file)).ToLowerInvariant();
                    files.Add(new { path, hashes = new { sha1, sha512 }, downloads = new[] { uri.AbsoluteUri }, fileSize = file.Length, env = new { client = "required", server = "unsupported" } });
                }
                var index = new { formatVersion = 1, game = "minecraft", versionId = "1.0." + DateTime.UtcNow.ToString("yyyyMMddHHmmss"), name = pack.Name, files, dependencies = new Dictionary<string, string> { { "minecraft", pack.Game }, { loader, pack.Loader } } };
                using var output = zip.CreateEntry("modrinth.index.json").Open();
                JsonSerializer.Serialize(output, index);
            }
            File.Move(temp, destination, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
partial class Shell
{
    void ExportModrinth()
    {
        var dialog = new UmfSaveFile { Filter = "Modrinth |*.mrpack", DefaultExt = ".mrpack", FileName = Regex.Replace(pack.Name, @"[^\p{L}\d _-]", "_") + ".mrpack" };
        if (dialog.ShowDialog() != true) return;
        var local = pack.Mods.Count(m => !m.Disabled && m.Source == "Local");
        if (local > 0 && !Confirm($"Вложить локальные файлы ({local}) в overrides? Делитесь ими только с разрешения авторов.")) return;
        var dest = dialog.FileName;
        Run(async () => { await Task.Run(() => Store.MrPack(dest, pack, Report)); Notice("Клиентская сборка сохранена. Отключённые моды, конфиги и миры не включены.\n" + dest, "UMF Launcher"); });
    }
}
