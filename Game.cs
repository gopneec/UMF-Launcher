using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.Auth.Microsoft;
using CmlLib.Core.Auth.Microsoft.Sessions;
using CmlLib.Core.ProcessBuilder;
using XboxAuthNet.Game.Accounts;
partial class Shell
{
    MSession? session;
    int memory = 3072;
    JsonArray capes = [];
    const string Api = "https://api.minecraftservices.com/minecraft/profile";
    async Task<string> Account(HttpMethod method, string suffix = "", HttpContent? body = null)
    {
        if (!Online) throw new Exception("Сначала войдите через Microsoft во вкладке «Профиль».");
        using var request = new HttpRequestMessage(method, Api + suffix) { Content = body };
        request.Headers.Authorization = new("Bearer", session!.AccessToken);
        using var res = await Catalog.Http.SendAsync(request);
        res.EnsureSuccessStatusCode(); return await res.Content.ReadAsStringAsync();
    }
    async Task Login()
    {
        await Connect(false);
        ShowPage(3);
        await Refresh();
    }
    Project? accountSkin;
    async Task Refresh()
    {
        var profile = JsonNode.Parse(await Account(HttpMethod.Get))!;
        capes = profile["capes"]?.AsArray() ?? [];
        var active = profile["skins"]?.AsArray().FirstOrDefault(s => s!["state"]?.ToString() == "ACTIVE");
        if (active != null && Uri.TryCreate(active["url"]?.ToString(), UriKind.Absolute, out var url) && url.Host == "textures.minecraft.net")
        {
            var link = new UriBuilder(url) { Scheme = "https", Port = 443 }.Uri;
            using var response = await Catalog.Http.GetAsync(link, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode(); await response.Content.LoadIntoBufferAsync(4000000);
            using var png = new MemoryStream(await response.Content.ReadAsByteArrayAsync());
            accountSkin = ReadPng(png) with { Slim = active["variant"]?.ToString() == "SLIM" };
        }
        ShowPage(current);
    }
    UIElement Profile() => Stack(Accounts(), Settings(), Appearance());
    void Upload()
    {
        if (!Online) return;
        if (!Confirm("Применить открытый скин к профилю Minecraft?")) return;
        Run(async () =>
        {
            using var data = new MultipartFormDataContent();
            data.Add(new StringContent(skin.Slim ? "slim" : "classic"), "variant");
            var file = new ByteArrayContent(Png()); file.Headers.ContentType = new("image/png"); data.Add(file, "file", "skin.png");
            await Account(HttpMethod.Post, "/skins", data); accountSkin = skin with { Pixels = [.. skin.Pixels] }; Notice("Скин применён.");
        });
    }
    static async Task<string> Fabric(Pack p, string root)
    {
        if (Loaders.Installer(p.Family)) return await Loaders.Setup(p, root, Launcher(root, false));
        string id = Loaders.Id(p, root);
        var path = Path.Combine(root, "versions", id, id + ".json");
        if (!File.Exists(path))
        {
            var profile = await Catalog.Get($"{Loaders.Meta(p.Family)}/versions/loader/{p.Game}/{p.Loader}/profile/json");
            if (profile["id"]!.ToString() != id) throw new Exception("Некорректный профиль Fabric");
            Store.Atomic(path, JsonSerializer.SerializeToUtf8Bytes(profile));
        }
        return id;
    }
    static MinecraftLauncher Launcher(string root, bool offline)
    {
        var paths = new MinecraftPath(root);
        var options = MinecraftLauncherParameters.CreateDefault(paths);
        if (offline) options.VersionLoader = new CmlLib.Core.VersionLoader.LocalJsonVersionLoader(paths);
        return new MinecraftLauncher(options);
    }
    void PrepareOffline() => Run(async () =>
    {
        if (SessionStats.Running(dir)) throw new Exception("Сначала закройте игру."); var p = pack; var root = dir;
        await Task.Run(async () =>
        {
            MigrateShared(root);
            await new Store(p, Report).EnsureContent(root);
            var id = await Fabric(p, root);
            var installer = Launcher(root, false);
            installer.FileProgressChanged += (_, a) => { if (a.ProgressedTasks % 50 == 0) Report($"Загрузка игры   {a.ProgressedTasks} / {a.TotalTasks}"); };
            await installer.InstallAsync(id);
            using var check = await LocalProcess(root, id, new MLaunchOption { Session = MSession.CreateOfflineSession("Player"), MaximumRamMb = memory });
        });
        Notice("Файлы сборки готовы для запуска без сети.", "UMF Launcher");
    });
    static async Task<Process> LocalProcess(string root, string id, MLaunchOption options)
    {
        const string missing = "Не хватает файлов Minecraft. Для установки подключитесь к интернету и нажмите «Играть».";
        var launcher = Launcher(root, true);
        if (!File.Exists(Path.Combine(root, "versions", id, id + ".json"))) throw new Exception(missing);
        var version = await launcher.GetVersionAsync(id);
        var jar = version.MainJarId;
        if (string.IsNullOrEmpty(jar) || !File.Exists(Path.Combine(root, "versions", jar, jar + ".jar"))) throw new Exception(missing);
        return launcher.BuildProcess(version, options);
    }
    static bool AssetsReady(string root, string index)
    {
        var assets = Path.Combine(root, "assets");
        string path = Path.Combine(assets, "indexes", index + ".json");
        if (!File.Exists(path)) return false;
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        var required = new Dictionary<string, long>();
        foreach (var entry in doc.RootElement.GetProperty("objects").EnumerateObject())
        {
            var hash = entry.Value.GetProperty("hash").GetString()!;
            required[hash] = entry.Value.GetProperty("size").GetInt64();
        }
        var objects = Path.Combine(assets, "objects");
        if (!Directory.Exists(objects)) return false;
        foreach (var folder in new DirectoryInfo(objects).EnumerateDirectories())
        {
            if (folder.Name.Length != 2 || folder.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
            foreach (var f in folder.EnumerateFiles())
            {
                if (f.Name.StartsWith(folder.Name, StringComparison.Ordinal) && required.TryGetValue(f.Name, out long length) && f.Length == length) required.Remove(f.Name);
            }
        }
        return required.Count == 0;
    }
    static bool RuntimeReady(ProcessStartInfo start, string root)
    {
        if (!File.Exists(start.FileName)) return false;
        var args = start.ArgumentList.Count > 0 ? start.ArgumentList.ToArray() : Regex.Matches(start.Arguments, "\"[^\"]*\"|\\S+").Select(m => m.Value.Trim('"')).ToArray();
        int cp = Array.FindIndex(args, a => a is "-cp" or "-classpath" or "--class-path") + 1;
        int ai = Array.IndexOf(args, "--assetIndex") + 1;
        return cp > 0 && cp < args.Length && args[cp].Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).All(f => new FileInfo(Path.GetFullPath(f, root)) is { Exists: true, Length: > 0 }) && ai > 0 && ai < args.Length && AssetsReady(root, args[ai]);
    }
    static async Task<Process> PrepareGame(Pack p, string root, MLaunchOption options, Action<string> report)
    {
        report("Проверка файлов игры…");
        var id = Loaders.Id(p, root);
        if (id.Length > 0 && File.Exists(Path.Combine(root, "versions", id, id + ".json")))
        {
            Process? local = null;
            try
            {
                local = await LocalProcess(root, id, options);
                if (RuntimeReady(local.StartInfo, root)) { report("Запуск игры…"); return local; }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            local?.Dispose();
        }
        report("Установка Minecraft и загрузчика…");
        id = await Fabric(p, root);
        var launcher = Launcher(root, false);
        launcher.FileProgressChanged += (_, a) => { if (a.ProgressedTasks % 50 == 0) report($"Установка игры   {a.ProgressedTasks} / {a.TotalTasks}"); };
        var process = await launcher.InstallAndBuildProcessAsync(id, options);
        report("Запуск игры…");
        return process;
    }
    void Launch(FrameworkElement? source) => Run(async () =>
        {
            if (!Online && !prefs.Offline) { ShowPage(3); return; }
            var anchor = Origin(source);
            if (await Task.Run(GamePresence.Active)) { DisplayPresence(true); return; }
            Emit(Burst.Trade, anchor);
            var player = prefs.Offline ? MSession.CreateOfflineSession(prefs.Nick) : session!;
            var p = pack; var root = dir;
            await Task.Run(async () =>
            {
                Report("Проверка модов…"); MigrateShared(root); await new Store(p, Report).EnsureContent(root);
                using var process = await PrepareGame(p, root, new MLaunchOption { Session = player, MaximumRamMb = memory }, Report);
                SessionStats.Start(process, root);
            });
            DisplayPresence(GamePresence.Current());
            AutoSave(); if (prefs.CloseAfterLaunch && inGame) _ = Application.Current.Dispatcher.InvokeAsync(() => Application.Current.Shutdown());
        });
    static void MigrateShared(string root)
    {
        var shared = Path.Combine(Store.Root, "shared"); var marker = Path.Combine(root, ".standalone");
        if (File.Exists(marker)) return;
        if (Directory.Exists(Path.Combine(root, "versions")) && Directory.Exists(shared))
        {
            var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false };
            foreach (var file in Directory.EnumerateFiles(shared, "*", options))
            {
                var target = Path.Combine(root, Path.GetRelativePath(shared, file));
                if (File.Exists(target)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                var tmp = target + "." + Guid.NewGuid(); File.Copy(file, tmp); File.Move(tmp, target);
            }
        }
        Store.Atomic(marker, []);
    }
}
