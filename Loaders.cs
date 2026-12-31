using System.Xml.Linq;
using CmlLib.Core;
static class Loaders
{
    public static readonly string[] Names = ["Fabric", "Forge", "NeoForge", "Quilt"];
    public static bool Installer(string family) => family is "Forge" or "NeoForge";
    const string Forge = "https://maven.minecraftforge.net/net/minecraftforge/forge/", Neo = "https://maven.neoforged.net/releases/net/neoforged/neoforge/";
    public static string Meta(string family) => family == "Quilt" ? "https://meta.quiltmc.org/v3" : "https://meta.fabricmc.net/v2";
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string[]> cache = new();
    public static bool ValidGame(string s) => Regex.IsMatch(s, @"\A(?:1|[2-9]\d)\.\d{1,2}(\.\d{1,2})?\z");
    public static bool ValidBuild(string s) => Regex.IsMatch(s, @"\A\d+(?:\.\d+){1,4}(?:-[a-zA-Z0-9.-]{1,48})?\z") && !s.Contains("..");
    public static async Task<string[]> List(string family, string game)
    {
        if (!Names.Contains(family) || !ValidGame(game)) return [];
        var key = family + ":" + game;
        if (cache.TryGetValue(key, out var existing)) return existing;
        IEnumerable<string> values;
        if (!Installer(family))
        {
            var list = (await Catalog.Get(Meta(family) + "/versions/loader/" + game)).AsArray();
            values = list.Select(x => x!["loader"]!["version"]!.ToString());
        }
        else
        {
            var forge = family == "Forge";
            var xml = XDocument.Parse(await Catalog.Metadata((forge ? Forge : Neo) + "maven-metadata.xml"));
            string prefix = forge ? game + "-" : (game.StartsWith("1.") ? game[2..] : game) + (game.Count(x => x == '.') == 1 ? ".0." : ".");
            values = xml.Descendants("version").Select(x => x.Value).Where(x => x.StartsWith(prefix, StringComparison.Ordinal)).Select(x => forge ? x[prefix.Length..] : x);
        }
        return cache[key] = values.Where(ValidBuild).Distinct().OrderBy(x => x.Contains('-')).ThenByDescending(x => Version.TryParse(x.Split('-')[0], out var v) ? v : null).ThenByDescending(x => x).ToArray();
    }
    public static string ForgeUrl(Pack p)
    {
        var id = p.Family == "Forge" ? p.Game + "-" + p.Loader : p.Loader;
        return (p.Family == "Forge" ? Forge : Neo) + id + "/" + p.Family.ToLowerInvariant() + "-" + id + "-installer.jar";
    }
    static string Stamp(Pack p, string root) => Path.Combine(root, $"{p.Family}-{p.Game}-{p.Loader}.installed");
    public static string Id(Pack p, string root)
    {
        if (!Installer(p.Family)) return $"{p.Family.ToLowerInvariant()}-loader-{p.Loader}-{p.Game}";
        if (!File.Exists(Stamp(p, root))) return "";
        var id = File.ReadAllText(Stamp(p, root));
        return Regex.IsMatch(id, @"\A[A-Za-z0-9][A-Za-z0-9_.+-]{1,150}\z") ? id : "";
    }
    public static async Task<string> Setup(Pack p, string root, MinecraftLauncher launcher)
    {
        var id = Id(p, root);
        if (id != "" && File.Exists(Path.Combine(root, "versions", id, id + ".json"))) return id;
        if (!(await List(p.Family, p.Game)).Contains(p.Loader)) throw new Exception($"Нет {p.Family} {p.Loader} для {p.Game}");
        var vanilla = await launcher.GetVersionAsync(p.Game);
        await launcher.InstallAsync(p.Game);
        var java = launcher.GetJavaPath(vanilla) ?? launcher.GetDefaultJavaPath() ?? throw new Exception("Не найдена Java");
        string url = ForgeUrl(p);
        var expected = (await Catalog.Metadata(url + ".sha1")).Trim().Split(' ')[0];
        if (!Regex.IsMatch(expected, "^[0-9a-fA-F]{40}$")) throw new Exception("Ошибка контрольной суммы установщика");
        var location = Path.Combine(Store.Cache, "installers", expected + ".jar");
        var bytes = File.Exists(location) ? await File.ReadAllBytesAsync(location) : Array.Empty<byte>();
        if (!Convert.ToHexString(SHA1.HashData(bytes)).Equals(expected, StringComparison.OrdinalIgnoreCase))
        {
            bytes = await Catalog.Http.GetByteArrayAsync(url);
            if (!Convert.ToHexString(SHA1.HashData(bytes)).Equals(expected, StringComparison.OrdinalIgnoreCase)) throw new Exception("Ошибка проверки установщика");
            Store.Atomic(location, bytes);
        }
        using (var z = new ZipArchive(new MemoryStream(bytes)))
        {
            using var f = (z.GetEntry("version.json") ?? throw new Exception("Устаревший формат установщика")).Open();
            var profile = JsonNode.Parse(f)!;
            id = profile["id"]!.ToString();
            if (!Regex.IsMatch(id, @"\A[A-Za-z0-9][A-Za-z0-9_.+-]{1,150}\z") || profile["inheritsFrom"]?.ToString() != p.Game) throw new Exception("Неверная версия клиента");
        }
        string jar = Path.Combine(root, "installer-" + Guid.NewGuid() + ".jar");
        var profiles = Path.Combine(root, "launcher_profiles.json");
        if (!File.Exists(profiles)) Store.Atomic(profiles, "{\"profiles\":{}}"u8.ToArray());
        var log = Path.Combine(root, "loader-install.log");
        try
        {
            Store.Atomic(jar, bytes);
            var info = new ProcessStartInfo(java) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var arg in new[] { "-Djava.awt.headless=true", "-jar", jar, "--installClient", root }) info.ArgumentList.Add(arg);
            using var proc = Process.Start(info)!;
            var stdout = proc.StandardOutput.ReadToEndAsync(); var stderr = proc.StandardError.ReadToEndAsync();
            await proc.WaitForExitAsync(); await File.WriteAllTextAsync(log, await stdout + "\n" + await stderr);
            if (proc.ExitCode != 0 || !File.Exists(Path.Combine(root, "versions", id, id + ".json"))) throw new Exception("Не удалось установить " + p.Family + ". Журнал • " + log);
            Store.Atomic(Stamp(p, root), System.Text.Encoding.UTF8.GetBytes(id));
            return id;
        }
        finally { File.Delete(jar); }
    }
}
