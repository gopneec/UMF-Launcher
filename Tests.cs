partial class Shell
{
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);

    static void Test()
    {
        Store.Home = Path.GetFullPath("test-" + Guid.NewGuid());

        if (Environment.GetCommandLineArgs().Contains("--localcheck"))
        {
            var root = Environment.GetEnvironmentVariable("UMF_TEST_PACK")!;
            var p = Store.Read(Path.Combine(root, "pack.json"));
            using var proc = LocalProcess(root, Loaders.Id(p, root), new CmlLib.Core.ProcessBuilder.MLaunchOption { Session = CmlLib.Core.Auth.MSession.CreateOfflineSession("TestUser"), MaximumRamMb = 2048 }).GetAwaiter().GetResult();
            var localTimer = Stopwatch.StartNew();
            var ready = RuntimeReady(proc.StartInfo, root);
            if (!ready) throw new InvalidDataException("Local test pack incomplete");
            proc.StartInfo.Arguments = proc.StartInfo.Arguments.Replace(".jar", ".jar.missing");
            if (RuntimeReady(proc.StartInfo, root)) throw new InvalidDataException("Missing library not detected");
            File.WriteAllText("ready.txt", $"Ready {ready} in {localTimer.ElapsedMilliseconds}ms, java {File.Exists(proc.StartInfo.FileName)}, args {proc.StartInfo.ArgumentList.Count}, raw {proc.StartInfo.Arguments.Length}");
            return;
        }
        var bootStart = Process.GetCurrentProcess().StartTime;
        var app = new Application();
        if (Environment.GetCommandLineArgs().Contains("--bake-intro")) { LaunchScene.BakeCube(); return; }
        var w = new Shell();
        if (Environment.GetCommandLineArgs().Contains("--intro-live"))
        {
            w.WindowStartupLocation = WindowStartupLocation.Manual;
            w.Left = SystemParameters.VirtualScreenLeft - w.Width - 100;
            w.Top = SystemParameters.VirtualScreenTop;
            w.ShowActivated = false;
            w.ShowInTaskbar = false;
            var surface = (Grid)w.Content;
            w.StartIntro(surface);
            var samples = new List<double>();
            var bootColors = new List<string>();
            void SampleStartup(string phase)
            {
                var hwnd = new System.Windows.Interop.WindowInteropHelper(w).Handle;
                var target = System.Windows.Interop.HwndSource.FromHwnd(hwnd)!.CompositionTarget!;
                DwmGetWindowAttribute(hwnd, 14, out int cloaked, sizeof(int));
                bootColors.Add($"{phase} {target.BackgroundColor} cloaked={cloaked} {(DateTime.Now - bootStart).TotalMilliseconds:F0} ms");
            }
            w.SourceInitialized += (_, _) => SampleStartup("HWND");
            w.ContentRendered += (_, _) => SampleStartup("ContentRendered");
            surface.Children.OfType<LaunchScene>().Single().Unloaded += (_, _) => SampleStartup("Intro ended");
            var introWatch = new Stopwatch();
            void IntroSample(object? sender, EventArgs e) => samples.Add(introWatch.Elapsed.TotalMilliseconds);
            w.Loaded += async (_, _) =>
            {
                SampleStartup("Loaded");
                introWatch.Start();
                CompositionTarget.Rendering += IntroSample;
                await Task.Delay(3200);
                CompositionTarget.Rendering -= IntroSample;
                var deltas = samples.Zip(samples.Skip(1), (a, b) => b - a).Order().ToArray();
                var report = $"Frames {samples.Count}, median {deltas[deltas.Length / 2]:F1}ms, p95 {deltas[deltas.Length * 95 / 100]:F1}ms";
                File.WriteAllLines("intro-live.txt", bootColors.Append(report));
                Check(!surface.Children.OfType<LaunchScene>().Any() && w.current == 4, "intro completed");
                w.StartIntro(surface);
                await Task.Delay(140);
                var overlay = surface.Children.OfType<LaunchScene>().Single();
                overlay.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent });
                Check(!surface.Children.OfType<LaunchScene>().Any() && w.current == 4 && w.headerBrand.Opacity == 1, "intro skipped");
                var pendingLogin = w.Restore();
                Check(w.launcherPanel.IsEnabled && w.restoring != null, "navigation during restore");
                w.Offline("Builder_12");
                await pendingLogin;
                Check(w.restoring == null && w.prefs.Offline && !w.Online && w.startButton!.IsEnabled, "offline cancels pending restore");
                var firstFolder = w.dir;
                w.Create(new("Second", "1.21.1", "0.20.1", []));
                w.ShowPage(4);
                await Task.Delay(350);
                var playPage = (StackPanel)((ScrollViewer)w.body.Content).Content;
                var pickerRow = (DockPanel)((Border)playPage.Children[2]).Child;
                var packMenu = (ComboBox)pickerRow.Children.OfType<StackPanel>().Single().Children[1];
                packMenu.IsDropDownOpen = true;
                await Task.Delay(100);
                Check(packMenu.Items.Count == 2, "pack choices loaded on open");
                packMenu.IsDropDownOpen = false;
                packMenu.SelectedIndex = 1;
                Check(w.dir == firstFolder, "pack selection");
                w.SavePrefs(w.prefs with { SkipIntro = true });
                var fast = new Shell(showIntro: true);
                Check(!((Grid)fast.Content).Children.OfType<LaunchScene>().Any() && fast.dir == firstFolder, "skip intro and remember pack");
                fast.Close();
                w.Close();
            };
            app.Run(w);
            return;
        }
        if (Environment.GetCommandLineArgs().Contains("--intro"))
        {
            var scene = new LaunchScene(w.headerBrand);
            const int width = 812, height = 546;
            w.SavePrefs(new()); w.session = new CmlLib.Core.Auth.MSession { Username = "UMF" };
            w.ShowPage(4);
            var root = (Grid)w.Content;
            root.Children.Add(scene);
            root.Measure(new Size(1160, 780));
            root.Arrange(new Rect(0, 0, 1160, 780));
            root.UpdateLayout();
            using var previewFrames = File.Create("intro.bgra");
            var buffer = new byte[width * height * 4];
            for (int i = 0; i <= Math.Ceiling(LaunchScene.Duration * 25); i++)
            {
                scene.Seek(i / 25.0);
                root.UpdateLayout();
                var image = new RenderTargetBitmap(width, height, 67.2, 67.2, PixelFormats.Pbgra32);
                image.Render(root);
                image.CopyPixels(buffer, width * 4, 0);
                previewFrames.Write(buffer);
                if (i is 0 or 5 or 12 or 15 or 17 or 20 or 24 or 28 or 30 or 32 or 36 or 38 or 40 or 42 or 43 or 44 or 45 or 46 or 47 or 48 or 49 or 50)
                {
                    var keyframe = new PngBitmapEncoder(); keyframe.Frames.Add(BitmapFrame.Create(image));
                    using var file = File.Create($"intro{i}.png"); keyframe.Save(file);
                }
            }
            byte[] HeaderPixels()
            {
                var header = new RenderTargetBitmap(122, 76, 96, 96, PixelFormats.Pbgra32);
                header.Render(root);
                var data = new byte[122 * 76 * 4];
                header.CopyPixels(data, 122 * 4, 0);
                return data;
            }
            foreach (var size in new Size[] { new(1060, 710), new(1160, 780), new(1920, 1080), new(2560, 1080), new(1100, 1450) })
            {
                w.headerBrand.Opacity = 0;
                scene.Visibility = Visibility.Visible;
                root.Measure(size);
                root.Arrange(new Rect(new Point(), size));
                root.UpdateLayout();
                scene.Seek(LaunchScene.Duration);
                var landed = HeaderPixels();
                scene.Visibility = Visibility.Hidden;
                w.headerBrand.Opacity = 1;
                root.UpdateLayout();
                var normal = HeaderPixels();
                var mismatch = landed.Zip(normal, (a, b) => Math.Abs(a - b)).Sum();
                Check(mismatch < 2500, $"header landing at {size} delta {mismatch}");
            }
            return;
        }
        if (Environment.GetCommandLineArgs().Contains("--jitter")) { w.CheckContentJitter(app); return; }
        if (Environment.GetCommandLineArgs().Contains("--bench"))
        {
            w.Loaded += async (_, _) =>
            {
                await Task.Delay(3500);
                using var proc = Process.GetCurrentProcess();
                var start = proc.TotalProcessorTime;
                await Task.Delay(5000); proc.Refresh();
                File.WriteAllText("bench.txt", $"CPU ms {(proc.TotalProcessorTime - start).TotalMilliseconds}, WS {proc.WorkingSet64 / 1048576.0:F1} MiB, private {proc.PrivateMemorySize64 / 1048576.0:F1} MiB");
                w.Close();
            }; app.Run(w); return;
        }
        void Check(bool success, string item) { if (!success) throw new Exception(item); File.AppendAllText("checks.txt", item + "\n"); }
        if (Environment.GetCommandLineArgs().Contains("--maps")) { _ = new System.Windows.Interop.WindowInteropHelper(w).EnsureHandle(); new Creator(w).Verify(Check); return; }
        foreach (var weight in new[] { FontWeights.Normal, FontWeights.Bold, FontWeights.Black })
        {
            var font = new Typeface(Rounded.Value, FontStyles.Normal, weight, FontStretches.Normal);
            Check(font.TryGetGlyphTypeface(out var face) && face.FamilyNames.Values.Any(x => x.StartsWith("Nunito")) && face.CharacterToGlyphMap.ContainsKey('Я'), "Nunito Russian " + weight + " " + face?.Weight);
        }
        Check(GamePresence.ClientWindow("Minecraft 1.21.1") && !GamePresence.ClientWindow("Minecraft Launcher"), "client window filter");
        Check(!w.prefs.CloseAfterLaunch && !JsonSerializer.Deserialize<Preferences>("{\"KeepOpen\":false}")!.CloseAfterLaunch, "keep open for new and existing profiles");
        var nestedPack = new Pack("Test", "1.21.1", "0.20.1", []);
        Directory.CreateDirectory(Store.Cache);
        var fixtureHash = new string('A', 64);
        using (var archive = ZipFile.Open(Store.Jar(fixtureHash), ZipArchiveMode.Create))
        {
            using (var meta = new StreamWriter(archive.CreateEntry("fabric.mod.json").Open()))
                meta.Write("""{"id":"fabric-api","version":"0.170.1","jars":[{"file":"module.jar"}],"depends":{"fabric-render-api":">=2.0.0","mixinextras":"*"}}""");
            using var nested = new ZipArchive(archive.CreateEntry("module.jar").Open(), ZipArchiveMode.Create);
            using var info = new StreamWriter(nested.CreateEntry("fabric.mod.json").Open());
            info.Write("""{"id":"fabric-render-api","version":"2.1.0"}""");
        }
        nestedPack.Mods.Add(new Mod("Local", "fixture", "", "API", fixtureHash, "fabric-api", "0.170.1", true));
        var cached = nestedPack with { Mods = nestedPack.Mods.Select(m => m with { Source = "CurseForge" }).ToList() };
        Store.Validate(cached);
        Check(new Store(cached, _ => { }).Updates().GetAwaiter().GetResult().Count == 0, "legacy mods skip online updates");
        Check(Store.Issues(nestedPack).Count == 0, "nested Fabric module version and optional providers");
        var game = new Process { StartInfo = new ProcessStartInfo(Environment.ProcessPath!, "--fixture") { UseShellExecute = false, CreateNoWindow = true } };
        SessionStats.Start(game, w.dir);
        Check(GamePresence.Current(), "instant game detection");
        bool blocked = false;
        try { SessionStats.Start(new Process(), Path.Combine(Store.Home, "another-pack")); } catch (InvalidOperationException ex) { blocked = ex.Message.Contains("Minecraft"); }
        Check(blocked, "second pack start blocked");
        w.DisplayPresence(true); Check(w.startButton is { IsEnabled: false, Content: "В ИГРЕ" }, "in game indicator");
        game.WaitForExit(); Check(!GamePresence.Current(), "exit clears game status");
        w.DisplayPresence(false); Check(w.startButton!.IsEnabled, "play available after exit");
        SpinWait.SpinUntil(() => SessionStats.Read(w.dir).Starts > 0, 4000);
        Check(SessionStats.Read(w.dir) is { Starts: 1, Seconds: >= 2, Code: 0 }, "watcher elapsed time");
        var logs = Path.Combine(w.dir, "logs"); Directory.CreateDirectory(logs);
        File.WriteAllText(Path.Combine(logs, "latest.log"), "java.lang.OutOfMemoryError");
        SessionStats.Finish(w.dir, DateTime.UtcNow.AddSeconds(-120), DateTime.UtcNow, 1);
        Check(SessionStats.Read(w.dir).Reason.Contains("памяти"), "crash report");
        SessionStats.Finish(w.dir, DateTime.UtcNow.AddSeconds(-120), DateTime.UtcNow, 0);
        var world = Path.Combine(w.dir, "saves", "Test"); Directory.CreateDirectory(world); File.WriteAllText(Path.Combine(world, "level.dat"), "ok");
        MoveWorld(world, Store.Home); Check(!Directory.Exists(world) && File.Exists(Path.Combine(Store.Home, "saves", "Test", "level.dat")), "world transfer");
        var vault = new Vault { Data = new JsonObject { ["test"] = "only-a-local-fixture" } };
        vault.Commit();
        Check(!System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(Vault.FileName)).Contains("only-a-local-fixture"), "protected account on disk");
        var reopened = new Vault(); reopened.Load(); Check(reopened.Data!["test"]!.ToString() == "only-a-local-fixture", "DPAPI roundtrip");
        var accountData = new Vault();
        var manager = Manager(accountData); _ = manager.GetAccounts();
        var demo = manager.NewAccount();
        demo.SessionStorage.Set("JEProfile", new CmlLib.Core.Auth.Microsoft.Sessions.JEProfile { Username = "LocalFixture", UUID = "11111111111111111111111111111111" });
        manager.SaveAccounts(); accountData.Commit();
        var again = new Vault(); again.Load();
        Check(((CmlLib.Core.Auth.Microsoft.Sessions.JEGameAccount)Manager(again).GetDefaultAccount()).Profile?.Username == "LocalFixture", "CmlLib profile persisted");
        Check(!ValidNick("x") && !ValidNick("bad name") && ValidNick("Builder_12"), "nickname validation");
        w.Offline("Builder_12"); var next = new Shell();
        Check(next.prefs.Offline && next.prefs.Nick == "Builder_12" && File.Exists(Vault.FileName), "offline preference across restart");
        next.ShowPage(5); Check(next.current == 2 && !next.Online, "locked editor");
        next.Forget(); Check(!File.Exists(Vault.FileName), "forget");
        w.SavePrefs(new()); w.session = new CmlLib.Core.Auth.MSession { Username = "UMF" };
        w.EditSkin(w.TemplateSkin(1), "Временный проект");
        var tempSkin = w.Draft; w.dirty = true; w.timer.Start();
        w.DeleteSkinProject(tempSkin); w.ShowPage(2); w.AutoSave();
        Check(!File.Exists(tempSkin) && !w.timer.IsEnabled && !w.dirty && w.editing == null, "skin delete without autosave resurrection");
        foreach (bool slimArms in new[] { true, false })
        {
            var surface = ModelView.SurfaceFor(slimArms);
            for (int part = 0; part < 6; part++) foreach (bool outer in new[] { true, false })
                {
                    var mesh = new ModelView(8) { Part = part, Outer = outer };
                    var mask = mesh.Mask(slimArms);
                    var pixels = surface.Region(Array.IndexOf(mask, true), _ => Colors.Red);
                    Check(pixels.Count == mask.Count(b => b) && pixels.All(id => mask[id]), "fill seams and layer isolation");
                    if (part < 2) { Check(pixels.All(id => surface.Mirror(id) < 0), "no head/body mirror"); continue; }
                    mesh.Part = part ^ 1; var other = mesh.Mask(slimArms);
                    Check(pixels.All(id => other[surface.Mirror(id)] && surface.Mirror(surface.Mirror(id)) == id), "paired limbs");
                }
            Check(surface.Mirror(44 + 20 * 64) == (slimArms ? 38 : 39) + 52 * 64, "arm reflection orientation");
            Check(surface.Region(44 + 20 * 64, i => i == 44 + 20 * 64 ? Colors.Red : Colors.Blue).Count == 1, "fill stops at color boundary");
        }
        w.EditSkin(w.TemplateSkin(1), "Мой скин");
        var old = w.Draft; w.dirty = true; w.ShowPage(2); w.EditSkin(w.TemplateSkin(2), "Второй скин");
        Check(old != w.Draft && File.Exists(old) && File.Exists(w.Draft), "independent gallery projects");
        var originalDraft = w.Draft;
        var originalBytes = File.ReadAllBytes(old);
        bool collision = false;
        try { w.RenameProject(originalDraft, Path.GetFileNameWithoutExtension(old)); } catch (IOException) { collision = true; }
        Check(collision && File.Exists(originalDraft) && File.ReadAllBytes(old).SequenceEqual(originalBytes), "skin rename collision");
        var renamed = w.RenameProject(originalDraft, "Новый образ");
        w.dirty = true; w.AutoSave();
        Check(w.Draft == renamed && !File.Exists(originalDraft) && LoadSkin(renamed).Pixels.SequenceEqual(w.skin.Pixels), "renamed skin autosave");
        w.RenameProject(renamed, Path.GetFileNameWithoutExtension(originalDraft));
        var motion = new ModelView(168) { Grid = false, Outer = true };
        var poses = new PngBitmapEncoder();
        var strip = new byte[168 * 168 * 4 * 4];
        var frames = new List<byte[]>();
        foreach (double time in new[] { 0, .8, 1.8, 2.68 })
        {
            var pixels = new byte[168 * 168 * 4];
            motion.Render(w.skin.Pixels, false, SkinMotion.Inspect(time, 1)).CopyPixels(pixels, 168 * 4, 0);
            for (int y = 0; y < 168; y++) Buffer.BlockCopy(pixels, y * 168 * 4, strip, (y * 4 + frames.Count) * 168 * 4, 168 * 4);
            frames.Add(pixels);
        }
        Check(frames[0].SequenceEqual(frames[3]) && !frames[0].SequenceEqual(frames[1]) && !frames[1].SequenceEqual(frames[2]), "inspection poses and reset");
        poses.Frames.Add(BitmapFrame.Create(BitmapSource.Create(672, 168, 96, 96, PixelFormats.Bgra32, null, strip, 672 * 4)));
        using (var file = File.Create("skin-motion.png")) poses.Save(file);
        var tint = Color.FromArgb(153, 72, 174, 117);
        Check(PaintResult(tint, PaintTool.Lighten, default, 50) == Color.FromArgb(153, 164, 215, 186)
            && PaintResult(tint, PaintTool.Darken, default, 20) == Color.FromArgb(153, 58, 139, 94)
            && PaintResult(tint, PaintTool.Eraser, default, 100).A == 0, "shade intensity and erase");
        w.paintColor = tint;
        w.colors.Add(ColorKey(tint));
        w.paintTool = PaintTool.Lighten;
        // The screenshot numbers are stable filenames, not navigation indices.
        foreach (var (shot, tabIndex) in new (int, int)[] {
            (4, 4), (0, 0), (1, 1), (2, 2), (3, 3), (5, 5), (9, 6), (10, 7),
            (6, 3), (7, 2), (8, 4)
        })
        {
            if (shot == 6) w.Offline("Builder_12");
            w.ShowPage(tabIndex);
            var v = (FrameworkElement)w.Content;
            v.Measure(new Size(1160, 780)); v.Arrange(new Rect(0, 0, 1160, 780)); v.UpdateLayout();
            Check(w.current == tabIndex && w.body.TranslatePoint(new Point(), v).Y < 90 && w.status.Visibility == Visibility.Collapsed, "compact header page " + w.pages[tabIndex]);
            var img = new RenderTargetBitmap(1160, 780, 96, 96, PixelFormats.Pbgra32);
            img.Render(v); var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(img));
            using var stream = File.Create("ui" + shot + ".png"); enc.Save(stream);
        }
        w.SavePrefs(new()); w.session = new CmlLib.Core.Auth.MSession { Username = "UMF" };
        var oldPixel = w.ReadPixel(44 + 12 * 64);
        w.Put(44 + 12 * 64, tint);
        w.dirty = true; w.AutoSave(); Check(LoadSkin(w.Draft).Pixels.SequenceEqual(w.skin.Pixels), "autosave");
        File.WriteAllBytes("skin.png", w.Png()); Check(LoadSkin("skin.png").Pixels.SequenceEqual(w.skin.Pixels), "PNG");
        w.Put(44 + 12 * 64, oldPixel);
        using (var z = ZipFile.Open(Path.Combine(Store.Home, "fixture.jar"), ZipArchiveMode.Create))
        {
            using var pngFile = z.CreateEntry("assets/minecraft/textures/entity/player/slim/alex.png").Open(); pngFile.Write(w.Png());
        }
        Check(w.ImportDefaultSkins(Path.Combine(Store.Home, "fixture.jar")) == 1 && LoadSkin(Directory.GetFiles(w.Templates)[0]).Slim, "user template import");
        var templateDir = Directory.CreateDirectory(Path.Combine(w.dir, "versions", "fixture")).FullName;
        File.Copy(Path.Combine(Store.Home, "fixture.jar"), Path.Combine(templateDir, "fixture.jar"));
        Check(w.InstalledTemplates().Count == 1, "automatic templates");
        var target = Path.Combine(Path.GetDirectoryName(Store.Home)!, "root-" + Guid.NewGuid()); Directory.CreateDirectory(target);
        CopyGame(Store.Root, target); Check(File.Exists(Path.Combine(target, "packs", Path.GetFileName(w.dir), "pack.json")), "game copy");
        w.SavePrefs(w.prefs with { Ram = 4608, Root = target, CloseAfterLaunch = false, Theme = 1, AccentColor = "6244BF", Wallpaper = true });
        File.Copy("ui4.png", WallPath); var updated = new Shell(); Check(updated.prefs.Theme == 1 && custom == "6244BF" && BackgroundFile(WallPath).PixelWidth == 1672, "appearance persistence"); updated.ShowPage(3); Check(!updated.prefs.CloseAfterLaunch && updated.memory == 4608 && Store.Root == target, "RAM and folder persistence"); Store.RootOverride = null;
        w.ApplyTheme();
        if (Environment.GetCommandLineArgs().Contains("--smoke"))
        {
            if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) && !SystemParameters.HighContrast)
            {
                w.prefs = w.prefs with { Theme = 0 }; w.ApplyTheme();
                _ = new System.Windows.Interop.WindowInteropHelper(w).EnsureHandle();
                Check(ColorCaption(w) == (0, 0x171717), "Windows accepted dark caption");
                w.prefs = w.prefs with { Theme = 1 }; w.ApplyTheme();
                Check(ColorCaption(w) == (0, 0x25180F), "Windows accepted blue caption");
            }
            return;
        }
        var model = w.view; model.Yaw = model.Pitch = 0; model.Grid = false;
        var center = new Point(226, 82);
        model.Render(w.skin.Pixels, false); Check(model.Hit(center) == 12 + 12 * 64, "front UV");
        model.EditOuter = true; model.Render(w.skin.Pixels, false); Check(model.Hit(center) == 44 + 12 * 64, "outer UV");
        var copy = w.skin.Pixels.ToArray();
        w.Put(model.Hit(center), Colors.Magenta);
        int[] sample = new int[1];
        void Sample() { model.Render(w.skin.Pixels, false).CopyPixels(new Int32Rect(226, 82, 1, 1), sample, 4, 0); }
        Sample(); Check(sample[0] == unchecked((int)0xffff00ff), "outer visible");
        model.Outer = false; model.EditOuter = false; Sample(); Check(sample[0] != unchecked((int)0xffff00ff), "outer hidden");
        model.Outer = true; Sample(); Check(sample[0] == unchecked((int)0xffff00ff), "outer restored");
        w.skin = w.skin with { Pixels = copy };
        Check(model.Hit(center) == 44 + 12 * 64, "reactivated layer targets upper UV");
        model.Outer = false;
        model.Hidden = 1; model.Render(copy, false); Check(model.Hit(center) == -1, "hidden head excluded from picking"); model.Hidden = 0;
        var lower = model.Mask(false); model.Outer = true; var upper = model.Mask(false);
        Check(lower[12 + 12 * 64] && upper[44 + 12 * 64] && !lower.Where((v, i) => v && upper[i]).Any(), "disjoint UV masks"); model.Outer = false;
        model.Yaw = Math.PI; model.Render(copy, false); Check(model.Hit(center) == 28 + 12 * 64, "back UV");
        model.Yaw = 0; model.Part = 2; model.Render(copy, true); Check(model.Hit(new Point(224, 224)) == 45 + 26 * 64, "slim arm UV");
        model.Part = 0;
        var watch = Stopwatch.StartNew();
        foreach (bool slim in new[] { false, true }) foreach (bool outer in new[] { false, true }) for (int part = -1; part < 6; part++)
                {
                    model.Yaw = .3 * part; model.Pitch = .25; model.Part = part; model.EditOuter = outer; model.Render(copy, slim);
                    if (model.Hit(new Point(224, 224)) < 0) throw new Exception("3D picking");
                }
        Check(true, "28 views " + watch.ElapsedMilliseconds + " ms");
        var previews = Store.Home;
        var capeTest = BitmapSource.Create(64, 32, 96, 96, PixelFormats.Bgra32, null, new byte[64 * 32 * 4], 256);
        var capeCrop = Decode(Encode(capeTest), true);
        Check(capeCrop.PixelWidth == 10 && capeCrop.PixelHeight == 16, "cape texture preview");
        Task.Run(async () =>
        {
            var p = w.pack;
            var oldJson = JsonNode.Parse(JsonSerializer.Serialize(p))!.AsObject(); oldJson.Remove("Family");
            Check(oldJson.Deserialize<Pack>()!.Family == "Fabric", "legacy pack default");
            var separateA = Launcher(Path.Combine(Store.Home, "A"), true).MinecraftPath; var separateB = Launcher(Path.Combine(Store.Home, "B"), true).MinecraftPath;
            Check(separateA.Runtime != separateB.Runtime && separateA.Assets != separateB.Assets && separateA.Library != separateB.Library, "per pack paths");
            foreach (string family in Loaders.Names)
            {
                var builds = await Loaders.List(family, p.Game);
                Check(builds.Length > 0, family + " " + builds.FirstOrDefault());
                var test = p with { Family = family, Loader = builds[0], Mods = [] };
                string root = Path.Combine(Store.Home, family); Store.Save(root, test);
                if (!Loaders.Installer(family))
                {
                    var profile = await Fabric(test, root); Check(profile.StartsWith(family.ToLowerInvariant()), "profile " + family);
                }
                else
                {
                    using var response = await Catalog.Http.GetAsync(Loaders.ForgeUrl(test), HttpCompletionOption.ResponseHeadersRead);
                    Check(response.IsSuccessStatusCode, "installer " + family);
                }
                var matched = await Catalog.Search("Modrinth", p.Game, family == "Quilt" ? "Iris Shaders" : "Cloth Config", 0, family);
                Check(matched.Count > 0, "filtered search " + family);
                var list = await Catalog.Versions(matched[0], p.Game, 0, family);
                var release = await Catalog.Resolve("Modrinth", p.Game, matched[0].Id, list[0].Id, 0, family);
                Check(release.Version == list[0].Id, "matching release " + family);
                var samplePack = test with { Mods = [] };
                var sampleStore = new Store(samplePack, _ => { });
                await sampleStore.Install("Modrinth", matched[0].Id, list[0].Id);
                Check(samplePack.Mods.Count > 0, "real metadata " + family + " " + samplePack.Mods[0].Title);
                string fixtureJar = Path.Combine(root, "fixture.jar");
                using (var zip = ZipFile.Open(fixtureJar, ZipArchiveMode.Create))
                {
                    var file = family switch { "Fabric" => "fabric.mod.json", "Quilt" => "quilt.mod.json", "NeoForge" => "META-INF/neoforge.mods.toml", _ => "META-INF/mods.toml" };
                    using var writer = new StreamWriter(zip.CreateEntry(file).Open());
                    writer.Write(family switch { "Fabric" => "{\"id\":\"fixture\",\"version\":\"1\"}", "Quilt" => "{\"quilt_loader\":{\"id\":\"fixture\",\"version\":\"1\"}}", _ => "[[mods]]\nmodId=\"fixture\"\nversion=\"1\"" });
                }
                var managerTest = new Store(test, _ => { }); await managerTest.Local([fixtureJar]);
                Store.Export(Path.Combine(root, "fixture.atanor"), test, true);
                var clone = await Store.Import(Path.Combine(root, "fixture.atanor"), _ => { });
                Check(clone.Family == family && clone.Loader == test.Loader && clone.Mods.Single().FabricId == "fixture", "manifest " + family);
            }
            var extra = p with { Mods = [] }; var installerExtra = new Store(extra, _ => { });
            foreach (var kind in new[] { 6, 7 })
            {
                var results = await Catalog.Search("Modrinth", p.Game, "", kind);
                var options = await Catalog.Versions(results.First(), p.Game, kind);
                Check(options.Count > 0, "zip catalog " + kind);
                var release = await Catalog.Resolve("Modrinth", p.Game, results.First().Id, options.First().Id, kind); Check(release.Url.Length > 0, "pinned ZIP release " + kind);
                var path = Path.Combine(Store.Home, kind + ".zip");
                using (var zip = ZipFile.Open(path, ZipArchiveMode.Create)) zip.CreateEntry(kind == 6 ? "shaders/sample.fsh" : "pack.mcmeta");
                await installerExtra.Local([path], kind);
            }
            Store.Export("extras.atanor", extra, true);
            var extras = await Store.Import("extras.atanor", _ => { });
            Store.Prepare(Store.Home, extras);
            Check(Directory.GetFiles(Path.Combine(Store.Home, "shaderpacks"), "*.zip").Length == 1 && Directory.GetFiles(Path.Combine(Store.Home, "resourcepacks"), "*.zip").Length == 1, "zip routing");
            var games = await Catalog.Games(); Check(games.Contains("1.21.1"), "versions " + games.Length);
            var recs = await Catalog.Recommendations("1.21.1"); Check(recs.Count >= 5, "recommendations " + recs.Count);
            var thumbs = await Task.WhenAll(recs.Select(h => FetchIcon(h.Source + ":" + h.Id, h.Icon)));
            Check(thumbs.Count(x => x != null) >= 5, "downloaded mod icons " + thumbs.Count(x => x != null));
            var withAvatar = p with { Avatar = Encode(thumbs.First(x => x != null)!) };
            Store.Export("avatar.atanor", withAvatar, false); Check(Store.Manifest("avatar.atanor").Avatar!.SequenceEqual(withAvatar.Avatar), "pack avatar roundtrip");
            var choices = await Catalog.Versions(recs.First(x => x.Title == "AppleSkin"), "1.21.1");
            Check(choices.Count > 0, "mod versions " + choices.Count);
            var hits = await Catalog.Search("Modrinth", p.Game, "AppleSkin"); Check(hits.Count > 0, "search");
            var s = new Store(p, x => File.AppendAllText("checks.txt", x + "\n"));
            await s.Install("Modrinth", "EsAfCjCV", choices.First(x => x.Name.Contains("release")).Id); await s.Install("Modrinth", "continuity");
            Check(p.Mods.Count == 3 && p.Mods.Count(m => m.FabricId == "fabric-api") == 1, "shared dependency");
            await s.Local([Store.Jar(p.Mods[0].Hash)]); Check(p.Mods.Count == 3, "local dedup");
            Check(Store.RequiredBy(p, p.Mods.Single(m => m.FabricId == "fabric-api")) != null, "dependency removal guard");
            var disabled = p with { Mods = p.Mods.Select(m => m with { Disabled = m.FabricId == "fabric-api" }).ToList() };
            Check(Store.Issues(disabled).Any(x => x.Contains("отключённый")), "disabled dependency warning");
            Store.Prepare(Store.Home, disabled); Check(Directory.GetFiles(Path.Combine(Store.Home, "mods")).Length == 2, "toggle staging");
            var apple = p.Mods.Single(m => m.Id == "EsAfCjCV");
            var previous = choices.Last(x => x.Name.Contains("release"));
            var trial = p with { Mods = [] }; var service = new Store(trial, _ => { });
            await service.Install("Modrinth", apple.Id, previous.Id);
            var changes = await service.Updates(); Check(changes.Any(x => x.Key.Id == apple.Id), "update detection");
            var updated = await service.Upgrade(changes); Store.CommitUpdate(Store.Home, trial, updated);
            Check(Store.Undo(Store.Home, updated).Mods.SequenceEqual(trial.Mods), "mod version rollback");
            await Store.MrPack(Path.GetFullPath("UMF-demo.mrpack"), p, _ => { });
            using (var zip = ZipFile.OpenRead("UMF-demo.mrpack"))
            {
                using var input = zip.GetEntry("modrinth.index.json")!.Open(); var index = JsonNode.Parse(input)!;
                Check(index["dependencies"]!["fabric-loader"]!.ToString() == p.Loader && index["files"]!.AsArray().Count == 3 && index["files"]![0]!["hashes"]!["sha512"]!.ToString().Length == 128, "mrpack export Modrinth");
            }
            bool more = false; var nextHits = await Catalog.Search("Modrinth", p.Game, "", 0, "Fabric", 20, b => more = b);
            Check(more && nextHits.Count > 0, "recommendations offset 20");
            Store.Export("test.atanor", p, false);
            var local = p with { Mods = [] }; var installer = new Store(local, _ => { });
            await installer.Local([Store.Jar(p.Mods.Single(m => m.FabricId == "fabric-api").Hash)]);
            await Store.MrPack(Path.GetFullPath("local.mrpack"), local, _ => { });
            using (var zip = ZipFile.OpenRead("local.mrpack")) Check(zip.Entries.Any(e => e.FullName.StartsWith("overrides/mods/")), "local mrpack");
            Store.Export("embedded.atanor", local, true);
            Store.Home = Path.Combine(Store.Home, "new");
            var restored = await Store.Import("test.atanor", _ => { });
            Check(p.Mods.SequenceEqual(restored.Mods), "cold import " + new FileInfo("test.atanor").Length);
            Store.Prepare(Store.Home, restored); Check(Directory.GetFiles(Path.Combine(Store.Home, "mods")).Length == 3, "jar staging");
            Store.Home = Path.Combine(Store.Home, "embedded");
            var custom = await Store.Import("embedded.atanor", _ => { });
            Check(custom.Mods.SequenceEqual(local.Mods), "embedded local");
            var id = await Fabric(p, Store.Home);
            var launcher = new CmlLib.Core.MinecraftLauncher(new CmlLib.Core.MinecraftPath(Store.Home));
            var versions = await launcher.GetAllVersionsAsync();
            Check(versions.Any(v => v.Name == id), "Fabric profile");
            await launcher.GetVersionAsync(id);
            var offline = Launcher(Store.Home, true);
            var onlyLocal = await offline.GetAllVersionsAsync();
            var gameVersion = await offline.GetVersionAsync(id);
            var jar = gameVersion.MainJarId!;
            Check(jar == id || jar == p.Game, "client jar location " + jar);
            var jarPath = Path.Combine(Store.Home, "versions", jar, jar + ".jar");
            using (var fixture = ZipFile.Open(jarPath, ZipArchiveMode.Create)) { fixture.CreateEntry("fixture"); }
            Check(onlyLocal.Any(x => x.Name == id) && onlyLocal.Any(x => x.Name == p.Game), "offline Fabric and game metadata");
            using var process = await LocalProcess(Store.Home, id, new CmlLib.Core.ProcessBuilder.MLaunchOption
            {
                Session = CmlLib.Core.Auth.MSession.CreateOfflineSession("Builder_12"),
                JavaPath = "javaw.exe",
                MaximumRamMb = 3072
            });
            Check(process.StartInfo.Arguments.Contains("Builder_12") || process.StartInfo.ArgumentList.Contains("Builder_12"), "offline launch arguments");
        }).GetAwaiter().GetResult();
        Store.Home = previews; w.pack = Store.Manifest("test.atanor"); w.ShowPage(0);
        var library = (FrameworkElement)w.Content; library.Measure(new Size(1160, 780)); library.Arrange(new Rect(0, 0, 1160, 780)); library.UpdateLayout();
        var capture = new RenderTargetBitmap(1160, 780, 96, 96, PixelFormats.Pbgra32); capture.Render(library);
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(capture)); using (var lib = File.Create("ui0.png")) encoder.Save(lib);
        w.pack = w.pack with { Mods = [] }; w.ShowPage(1);
        var page = (FrameworkElement)w.Content;
        page.Measure(new Size(1160, 780)); page.Arrange(new Rect(0, 0, 1160, 780)); page.UpdateLayout();
        var bitmap = new RenderTargetBitmap(1160, 780, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(page); var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = File.Create("ui1.png"); png.Save(output);
    }
}
