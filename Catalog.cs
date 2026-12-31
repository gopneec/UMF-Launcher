global using System.IO;
global using System.Net.Http;
global using System.Text.Json;
global using System.Text.Json.Nodes;
global using System.IO.Compression;
global using System.Security.Cryptography;
global using System.Text.RegularExpressions;
record Hit(string Source, string Id, string Title, string Description, string? Icon = null);
record Mod(string Source, string Id, string Version, string Title, string Hash, string FabricId, string Number, bool Root, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] int Kind = 0, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool FabricDependency = false, bool Disabled = false);
record Pack(string Name, string Game, string Loader, List<Mod> Mods, int Format = 1, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] byte[]? Avatar = null, string Family = "Fabric");
record Release(string Id, string Version, string Url, string Sha1, List<(string id, string version)> Requires);
class MissingRelease(string message) : Exception(message);
static class Catalog
{
    public static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(90) };
    static Catalog() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("UMFLauncher/1.0 (Windows; personal Minecraft launcher)");
    const string MR = "https://api.modrinth.com/v2/";
    static readonly SemaphoreSlim slots = new(4);
    public static async Task<JsonNode> Get(string path)
    {
        if (!path.StartsWith("https://api.modrinth.com/", StringComparison.Ordinal)) return JsonNode.Parse(await Metadata(path))!;
        var file = Path.Combine(Store.Home, "modrinth", Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(path))) + ".json");
        bool cached = File.Exists(file);
        if (cached && File.GetLastWriteTimeUtc(file) > DateTime.UtcNow.AddMinutes(-20))
            try { return JsonNode.Parse(await File.ReadAllBytesAsync(file))!; } catch { cached = false; }
        await slots.WaitAsync();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        try
        {
            using var res = await Http.GetAsync(path, deadline.Token); res.EnsureSuccessStatusCode();
            var bytes = await res.Content.ReadAsByteArrayAsync(deadline.Token); var json = JsonNode.Parse(bytes)!;
            try { if (bytes.Length <= 4000000) Store.Atomic(file, bytes); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return json;
        }
        catch (Exception e) when (cached && e is HttpRequestException or TaskCanceledException)
        {
            return JsonNode.Parse(await File.ReadAllBytesAsync(file))!;
        }
        finally { slots.Release(); }
    }
    internal static async Task<string> Metadata(string url)
    {
        var file = Path.Combine(Store.Home, "versions-cache", Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(url))));
        if (File.Exists(file) && File.GetLastWriteTimeUtc(file) > DateTime.UtcNow.AddHours(-6)) return await File.ReadAllTextAsync(file);
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            var text = await Http.GetStringAsync(url, timeout.Token);
            if (url.EndsWith(".xml")) System.Xml.Linq.XDocument.Parse(text);
            else if (!url.EndsWith(".sha1")) JsonNode.Parse(text);
            Store.Atomic(file, System.Text.Encoding.UTF8.GetBytes(text)); return text;
        }
        catch (Exception e) when (File.Exists(file) && e is HttpRequestException or TaskCanceledException or JsonException or System.Xml.XmlException) { return await File.ReadAllTextAsync(file); }
    }
    static string Esc(string s) => Uri.EscapeDataString(s);
    static string[]? games;
    public static async Task<string[]> Games()
    {
        if (games != null) return games;
        var list = (await Get("https://meta.fabricmc.net/v2/versions/game")).AsArray();
        return games = list.Where(v => (bool)v!["stable"]!).Select(v => v!["version"]!.ToString()).Where(x => Regex.IsMatch(x, @"\A(?:1|[2-9]\d)\.\d{1,2}(\.\d{1,2})?\z")).ToArray();
    }
    static readonly Dictionary<string, List<Hit>> recs = [];
    public static bool HasRecommendations(string game) => recs.ContainsKey(game);
    public static async Task<List<Hit>> Recommendations(string game)
    {
        if (recs.TryGetValue(game, out var cached)) return cached;
        (string id, string title, string text)[] choices = [
            ("AANobbMI","Sodium","Графика   /   Оптимизация отрисовки мира и частоты кадров"),
            ("gvQqBUqZ","Lithium","Производительность   /   Оптимизация игровой логики"),
            ("uXXizFIs","FerriteCore","Память   /   Уменьшение расхода оперативной памяти"),
            ("mOgUt4GM","Mod Menu","Интерфейс   /   Список модов и доступ к их настройкам"),
            ("EsAfCjCV","AppleSkin","Интерфейс   /   Показывает насыщение и ценность еды"),
            ("YL57xq9U","Iris Shaders","Графика   /   Поддержка шейдеров"),
            ("P7dR8mSH","Fabric API","Библиотеки   /   Общая основа для многих модов")
        ];
        async Task<Hit?> Compatible((string id, string title, string text) item)
        {
            var files = await Get(MR + "project/" + item.id + "/version?loaders=" + Esc("[\"fabric\"]") + "&game_versions=" + Esc("[\"" + game + "\"]"));
            return files.AsArray().Count == 0 ? null : new Hit("Modrinth", item.id, item.title, item.text);
        }
        var all = await Task.WhenAll(choices.Select(Compatible));
        return recs[game] = await Icons(all.OfType<Hit>().ToList());
    }
    public static async Task<string> Loader(string game)
    {
        var all = (await Get("https://meta.fabricmc.net/v2/versions/loader/" + game)).AsArray();
        return all.Select(x => x!["loader"]!).First(x => (bool)x["stable"]!)["version"]!.ToString();
    }
    static async Task<List<Hit>> Icons(List<Hit> hits)
    {
        if (hits.Count == 0 || hits.All(h => h.Icon != null)) return hits;
        try
        {
            var data = await Get("https://api.modrinth.com/v3/projects?ids=" + Esc(JsonSerializer.Serialize(hits.Select(h => h.Id))));
            var icons = data.AsArray().ToDictionary(x => x!["id"]!.ToString(), x => x!["raw_icon_url"]?.ToString() ?? x["icon_url"]?.ToString());
            return hits.Select(h => h with { Icon = icons.GetValueOrDefault(h.Id) ?? h.Icon }).ToList();
        }
        catch { return hits; }
    }
    public static async Task<List<Hit>> Search(string source, string game, string query, int kind = 0, string family = "Fabric", int offset = 0, Action<bool>? more = null)
    {
        var hits = await SearchProjects(source, game, query, kind, family, offset, more);
        if (kind != 0) return hits;
        using var limit = new SemaphoreSlim(3);
        var matches = await Task.WhenAll(hits.Select(async h =>
        {
            await limit.WaitAsync();
            try { return (await Versions(h, game, kind, family)).Count != 0 ? h : null; }
            finally { limit.Release(); }
        }));
        return matches.OfType<Hit>().ToList();
    }
    static async Task<List<Hit>> SearchProjects(string source, string game, string query, int kind, string family, int offset, Action<bool>? more)
    {
        if (source == "Modrinth")
        {
            var facets = kind > 0 ? Esc(JsonSerializer.Serialize(new[] { new[] { kind == 6 ? "project_type:shader" : "project_type:resourcepack" }, new[] { "versions:" + game }, new[] { kind == 6 ? "categories:iris" : "categories:minecraft" } })) : Esc($"[[\"project_type:mod\"],[\"categories:{family.ToLowerInvariant()}\"],[\"versions:{game}\"],[\"client_side!=unsupported\"]]");
            var page = await Get(MR + "search?limit=20&offset=" + offset + "&index=" + (string.IsNullOrEmpty(query) ? "downloads" : "relevance") + "&query=" + Esc(query) + "&facets=" + facets);
            more?.Invoke(offset + 20 < page["total_hits"]!.GetValue<int>());
            return await Icons(page["hits"]!.AsArray()
             .Select(x => new Hit(source, x!["project_id"]!.ToString(), x["title"]!.ToString(), x["description"]!.ToString(), x["icon_url"]?.ToString())).ToList());
        }
        throw new Exception("Поддерживается только Modrinth.");
    }
    public record Choice(string Name, string Id) { public override string ToString() => Name; }
    public static async Task<List<Choice>> Versions(Hit hit, string game, int kind = 0, string family = "Fabric")
    {
        if (!Regex.IsMatch(hit.Id, @"\A[a-zA-Z0-9_-]{1,128}\z")) throw new Exception("Некорректный ID");
        if (hit.Source == "Modrinth")
        {
            var versions = await Get(MR + "project/" + hit.Id + "/version?loaders=" + Esc(JsonSerializer.Serialize(new[] { kind == 6 ? "iris" : kind == 7 ? "minecraft" : family.ToLowerInvariant() })) + "&game_versions=" + Esc("[\"" + game + "\"]"));
            return versions.AsArray().Where(v => v!["files"]!.AsArray().Any(f => f!["filename"]!.ToString().EndsWith(kind == 0 ? ".jar" : ".zip", StringComparison.OrdinalIgnoreCase)))
                .Select(v => new Choice(v!["version_number"] + " • " + v["version_type"], v["id"]!.ToString())).ToList();
        }
        throw new Exception("Поддерживается только Modrinth.");
    }
    public static async Task<Release> Resolve(string source, string game, string id, string pin, int kind = 0, string family = "Fabric")
    {
        if (!Regex.IsMatch(id, @"\A[a-zA-Z0-9_-]{1,128}\z") || !Regex.IsMatch(pin, @"\A[a-zA-Z0-9_-]{0,128}\z")) throw new Exception("Некорректный ID");
        List<(string, string)> deps = [];
        if (source == "Modrinth")
        {
            JsonNode v;
            if (pin != "") v = await Get(MR + "version/" + pin);
            else
            {
                var vs = (await Get(MR + "project/" + id + "/version?loaders=" + Esc(JsonSerializer.Serialize(new[] { kind == 6 ? "iris" : kind == 7 ? "minecraft" : family.ToLowerInvariant() })) + "&game_versions=" + Esc("[\"" + game + "\"]"))).AsArray();
                v = vs.FirstOrDefault(x => x!["version_type"]!.ToString() == "release") ?? vs.FirstOrDefault() ?? throw new MissingRelease("Нет версии " + family + " для " + id + " / " + game);
            }
            if (!v["game_versions"]!.AsArray().Any(n => n!.ToString() == game) || !v["loaders"]!.AsArray().Any(n => n!.ToString() == (kind == 6 ? "iris" : kind == 7 ? "minecraft" : family.ToLowerInvariant())) || (pin != "" && id != v["project_id"]!.ToString())) throw new MissingRelease("Несовместимая версия " + id);
            foreach (var d in v["dependencies"]!.AsArray().Where(x => x!["dependency_type"]!.ToString() == "required"))
                deps.Add((d!["project_id"]?.ToString() ?? throw new Exception("Внешняя зависимость " + d), d["version_id"]?.ToString() ?? ""));
            var f = v["files"]!.AsArray().OrderByDescending(x => (bool)x!["primary"]!).First(x => x!["filename"]!.ToString().EndsWith(kind == 0 ? ".jar" : ".zip", StringComparison.OrdinalIgnoreCase))!;
            return new(v["project_id"]!.ToString(), v["id"]!.ToString(), f["url"]!.ToString(), f["hashes"]!["sha1"]!.ToString(), deps);
        }
        throw new Exception("Поддерживается только Modrinth.");
    }
}

















