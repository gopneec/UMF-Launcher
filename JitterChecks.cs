#if DEBUG
partial class Shell
{
    // Run --test --jitter in an empty directory. Use a real presentation source and dispatcher
    // so transient jumps between otherwise identical layouts are visible to the test.
    int TestKind => Environment.GetCommandLineArgs().Contains("--shaders") ? 6 : 7;
    void CheckContentJitter(Application app)
    {
        isolatedCatalog = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        ShowActivated = false;
        ShowInTaskbar = false;
        Left = SystemParameters.VirtualScreenLeft - Width - 100;
        Top = SystemParameters.VirtualScreenTop;
        Exception? failure = null;
        File.WriteAllText("jitter.txt", $"Animation={SystemParameters.ClientAreaAnimation}\n");
        Loaded += async (_, _) =>
        {
            try { await MeasureContentChanges(); }
            catch (Exception ex) { failure = ex; }
            finally { Close(); }
        };
        // Avoid loading the home page's network-backed Minecraft version list.
        ShowPage(TestKind);
        app.Run(this);
        if (failure != null) throw new InvalidOperationException("Content layout check failed", failure);
    }

    async Task MeasureContentChanges()
    {
        static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is T t) yield return t;
                foreach (var nested in Descendants<T>(child)) yield return nested;
            }
        }
        static void Require(bool ok, string description)
        {
            if (!ok) throw new InvalidOperationException(description);
        }
        string MakePack(int index)
        {
            var file = Path.Combine(Store.Home, $"fixture-{index:D2}.zip");
            using var zip = ZipFile.Open(file, ZipArchiveMode.Create);
            using var writer = new StreamWriter(zip.CreateEntry(TestKind == 6 ? "shaders/test.fsh" : "pack.mcmeta").Open());
            writer.Write(JsonSerializer.Serialize(new { pack = new { pack_format = 34, description = $"Fixture {index}" } }));
            return file;
        }

        foreach (int index in new[] { 0, 6, 7, 1, 0, 2, 3, 0, TestKind })
        {
            ShowPage(index);
            await Task.Delay(54);
            Require(current == index && pageHost.Children.Count <= 2 && body.IsHitTestVisible, "navigation overlap");
        }
        await Task.Delay(400);
        Require(pageHost.Children.Count == 1 && pageHost.Children[0] == body && body.Opacity == 1, "stale page");
        File.AppendAllText("jitter.txt", "navigation PASS\n");
        var files = Enumerable.Range(0, 30).Select(MakePack).ToArray();
        var initial = new Store(pack, _ => { });
        await initial.Local(files[..12], TestKind);
        Store.SyncExtras(dir, pack);
        Store.Save(dir, pack);
        foreach (var file in files[12..])
            isolatedHits.Add(new Hit("Local", Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))), Path.GetFileNameWithoutExtension(file), "Local fixture"));
        ShowPage(TestKind);
        await Task.Delay(750);
        var viewer = (ScrollViewer)body.Content;
        var field = Descendants<TextBox>(viewer).First();
        field.Text = "query must survive";
        var zipButton = Descendants<Button>(viewer).Single(b => b.Content is "+ Свой ZIP");
        var catalogButtons = Descendants<Button>(viewer).Where(b => b.Content is "+ Добавить").ToArray();
        Require(catalogButtons.Length == isolatedHits.Count, "Wrong number of offline catalog hits");
        var catalogButton = catalogButtons[6];
        var viewport = viewer.ViewportHeight;
        double Y(FrameworkElement node) => node.TranslatePoint(new Point(), viewer).Y;
        Border[] Rows() => Descendants<Border>(viewer).Where(b => b.Tag is Mod).ToArray();
        async Task Center(FrameworkElement node)
        {
            viewer.ScrollToVerticalOffset(viewer.VerticalOffset + Y(node) - viewport * .4);
            await Task.Delay(150);
            Require(viewer.VerticalOffset > 0 && Y(node) > 0 && Y(node) < viewport, "Not scrolled to test anchor");
        }

        async Task Observe(string name, FrameworkElement anchor, Func<Task> change, bool adjustOffset = false, bool slideHeader = false)
        {
            var before = viewer.VerticalOffset;
            var startY = Y(anchor);
            var extent = viewer.ExtentHeight;
            double drift = 0, resize = 0;
            double header = Y(field), previous = header, step = 0;
            bool sliding = false;
            int frames = 0;
            bool detached = false;
            void Sample(object? sender, EventArgs e)
            {
                if (viewer != body.Content || !anchor.IsDescendantOf(viewer) || !field.IsLoaded || !catalogButton.IsLoaded)
                {
                    detached = true;
                    return;
                }
                frames++;
                drift = Math.Max(drift, Math.Abs(Y(anchor) - startY));
                resize = Math.Max(resize, Math.Abs(viewer.ViewportHeight - viewport));
                if (slideHeader)
                {
                    var top = Y(field);
                    step = Math.Max(step, Math.Abs(previous - top));
                    previous = top;
                    if (top < header - 1 && top > header - (viewer.ExtentHeight - extent) + 1) sliding = true;
                }
            }
            CompositionTarget.Rendering += Sample;
            try
            {
                var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                Run(async () =>
                {
                    try { await change(); finished.SetResult(); }
                    catch (Exception ex) { finished.SetException(ex); }
                }, quiet: true);
                await finished.Task.WaitAsync(TimeSpan.FromSeconds(10));
                await Task.Delay(550);
            }
            finally { CompositionTarget.Rendering -= Sample; }
            Require(frames > 0, "No rendered frames during " + name);
            Sample(null, EventArgs.Empty);
            var expected = before + (adjustOffset ? viewer.ExtentHeight - extent : 0);
            File.AppendAllText("jitter.txt", $"{name}: frames={frames - 1}, peak Y drift={drift:F2}, viewport change={resize:F2}, offset={before:F2}->{viewer.VerticalOffset:F2} expected={expected:F2}\n");
            Require(!detached && field.Text == "query must survive" && catalogButtons.All(b => b.IsLoaded), name + " recreated catalog or cleared search");
            Require(drift <= 1 && resize <= 1 && Math.Abs(viewer.VerticalOffset - expected) <= 1, name + " moved the viewport or anchor");
            if (slideHeader)
            {
                File.AppendAllText("jitter.txt", $"header max step={step:F2}, intermediate={sliding}\n");
                Require(!SystemParameters.ClientAreaAnimation || sliding, "Header moved without any animation frames");
                Require(Math.Abs(header - Y(field) - expected) <= 1, "Header animation did not settle");
            }
            Require(Store.Read(Path.Combine(dir, "pack.json")).Mods.SequenceEqual(pack.Mods), name + " failed to persist");
            Require(Directory.GetFiles(Path.Combine(dir, TestKind == 6 ? "shaderpacks" : "resourcepacks"), "*.zip").Length == pack.Mods.Count(m => m.Kind == TestKind), name + " file count");
        }

        await Observe("local add", zipButton, () => ApplyContentChange(s => s.Local([files[12]], TestKind), null));
        Require(Rows().Length == 13 && !catalogButtons[0].IsEnabled, "Local add did not refresh the matching hit");
        await Center(catalogButton);
        // Simulate enough latency to also measure the progress overlay.
        await Observe("catalog add", catalogButton, () => ApplyContentChange(async s =>
        {
            await Task.Delay(450);
            await s.Local([files[18]], TestKind);
        }, catalogButton), true);
        var rows = Rows();
        Require(rows.Length == 14 && !catalogButton.IsEnabled, "Catalog add did not refresh the matching hit");
        var row = rows.Single(b => ((Mod)b.Tag).Id == isolatedHits[6].Id);
        var remove = Descendants<Button>(row).Single(b => b.Content is "•••");
        await Center(remove);
        var above = rows[Array.IndexOf(rows, row) - 1];
        await Observe("remove", above, () => ApplyRemoval((Mod)row.Tag, remove));
        Require(Rows().Length == 13 && catalogButton.IsEnabled && !row.IsLoaded, "Removal did not refresh both lists");

        Create(new Pack("Empty", "1.21.1", "0.20.1", []));
        ShowPage(TestKind);
        await Task.Delay(750);
        viewer = (ScrollViewer)body.Content;
        viewport = viewer.ViewportHeight;
        field = Descendants<TextBox>(viewer).First();
        field.Text = "query must survive";
        catalogButtons = Descendants<Button>(viewer).Where(b => b.Content is "+ Добавить").ToArray();
        catalogButton = catalogButtons.First();
        Require(viewer.VerticalOffset == 0 && Rows().Length == 0 && Y(field) > 0 && Y(catalogButton) < viewport, "First result is not visible");
        await Observe("top add", catalogButton, () => ApplyContentChange(s => s.Local([files[12]], TestKind), catalogButton), true, true);
        Require(Rows().Length == 1 && !catalogButton.IsEnabled, "First installation did not refresh both lists");
        Create(new Pack("Short", "1.21.1", "0.20.1", []));
        isolatedHits = isolatedHits.Take(1).ToList();
        ShowPage(TestKind);
        await Task.Delay(650);
        viewer = (ScrollViewer)body.Content;
        field = Descendants<TextBox>(viewer).First();
        field.Text = "query must survive";
        catalogButtons = Descendants<Button>(viewer).Where(b => b.Content is "+ Добавить").ToArray();
        catalogButton = catalogButtons.Single();
        viewport = viewer.ViewportHeight;
        Require(viewer.ScrollableHeight == 0, "Short results should fit");
        double original = Y(catalogButton), last = original, maxStep = 0;
        bool mid = false;
        void SampleShort(object? sender, EventArgs args)
        {
            double pos = Y(catalogButton);
            maxStep = Math.Max(maxStep, Math.Abs(last - pos)); last = pos;
            if (pos > original + 1 && pos < original + 60) mid = true;
        }
        CompositionTarget.Rendering += SampleShort;
        try { await Observe("short add", field, () => ApplyContentChange(s => s.Local([files[12]], TestKind), catalogButton)); }
        finally { CompositionTarget.Rendering -= SampleShort; }
        File.AppendAllText("jitter.txt", $"short results step={maxStep:F2}, intermediate={mid}\n");
        Require(!SystemParameters.ClientAreaAnimation || mid, "Short results jumped without animation");
        Create(new Pack("Mods", "1.21.1", "0.20.1", []));
        var jar = Path.Combine(Store.Home, "demo.jar");
        using (var archive = ZipFile.Open(jar, ZipArchiveMode.Create))
        using (var metadata = new StreamWriter(archive.CreateEntry("fabric.mod.json").Open()))
            metadata.Write("""{"id":"umf_demo","version":"1.0","name":"UMF demo"}""");
        isolatedHits = Enumerable.Range(0, 20).Select(i => new Hit("Local", i.ToString(), "Demo " + i, "Sample")).ToList();
        isolatedHits[10] = new Hit("Local", Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(jar))), "Demo mod", "Sample");
        ShowPage(1);
        await Task.Delay(650);
        viewer = (ScrollViewer)body.Content;
        field = Descendants<TextBox>(viewer).First();
        field.Text = "query must survive";
        catalogButtons = Descendants<Button>(viewer).Where(b => b.Content is "+ Добавить").ToArray();
        catalogButton = catalogButtons[10];
        viewport = viewer.ViewportHeight;
        await Center(catalogButton);
        await Observe("mod add", catalogButton, () => ApplyContentChange(s => s.Local([jar]), catalogButton));
        Require(!catalogButton.IsEnabled && pack.Mods.Single().FabricId == "umf_demo", "Mod installation failed");
        File.AppendAllText("jitter.txt", "PASS\n");
    }
}
#endif
