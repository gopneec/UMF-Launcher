partial class Shell
{
    static readonly SemaphoreSlim loads = new(4);
    static BitmapSource Decode(byte[] data, bool cape = false)
    {
        if (data.Length > 12000000) throw new Exception("Изображение больше 12 МБ");
        using var stream = new MemoryStream(data);
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.None);
        var frame = decoder.Frames[0];
        int w = frame.PixelWidth, h = frame.PixelHeight;
        if (w < 1 || h < 1 || (long)w * h > 20000000) throw new Exception("Слишком большое изображение");
        BitmapSource src = frame;
        if (cape && w == 2 * h && w % 64 == 0)
        {
            int k = w / 64; src = new CroppedBitmap(frame, new Int32Rect(k, k, 10 * k, 16 * k));
        }
        else if (!cape)
        {
            int s = Math.Min(w, h); src = new CroppedBitmap(frame, new Int32Rect((w - s) / 2, (h - s) / 2, s, s));
            if (s > 128) src = new TransformedBitmap(src, new ScaleTransform(128d / s, 128d / s));
        }
        var copy = new WriteableBitmap(src); copy.Freeze(); return copy;
    }
    static byte[] Encode(BitmapSource img)
    {
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(img));
        using var bytes = new MemoryStream(); encoder.Save(bytes); return bytes.ToArray();
    }
    static string ThumbPath(string key) => Path.Combine(Store.Home, "thumbs", Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key))) + ".png");
    static async Task<BitmapSource?> FetchIcon(string key, string? url, string? hash = null, bool cape = false)
    {
        string path = ThumbPath(key);
        if (File.Exists(path)) return Decode(await File.ReadAllBytesAsync(path), cape);
        await loads.WaitAsync();
        try
        {
            byte[]? data = null;
            if (hash != null) try { data = Store.ModIcon(hash); } catch { }
            if (data == null && url == null && Regex.IsMatch(key, @"^Modrinth:[a-zA-Z0-9_-]+$"))
            {
                var project = await Catalog.Get("https://api.modrinth.com/v3/project/" + key.Split(':')[1]);
                url = project["raw_icon_url"]?.ToString() ?? project["icon_url"]?.ToString();
            }
            if (data == null && Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                if (cape && uri.Host == "textures.minecraft.net") uri = new UriBuilder(uri) { Scheme = "https", Port = 443 }.Uri;
                if (uri.Scheme != "https" || !(uri.Host == "cdn.modrinth.com" || uri.Host == "textures.minecraft.net")) return null;
                using var res = await Catalog.Http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead);
                res.EnsureSuccessStatusCode(); await res.Content.LoadIntoBufferAsync(4000000);
                data = await res.Content.ReadAsByteArrayAsync();
            }
            if (data == null) return null;
            var img = Decode(data, cape); Store.Atomic(path, Encode(img)); return img;
        }
        finally { loads.Release(); }
    }
    static FrameworkElement Picture(string title, string key, string? url = null, string? hash = null, bool cape = false, byte[]? local = null)
    {
        var box = new Grid { Width = cape ? 90 : 46, Height = cape ? 144 : 46, Margin = cape ? new(4) : new(1, 2, 12, 2), Background = B("192225"), ClipToBounds = true };
        var initial = T(title.Length == 0 ? "•" : title[..1].ToUpperInvariant(), 22, Green, true); initial.HorizontalAlignment = HorizontalAlignment.Center; box.Children.Add(initial);
        var img = new Image { Stretch = Stretch.Uniform }; if (cape) RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
        box.Children.Add(img); Hover(box);
        void Set(BitmapSource? source) { if (source == null) return; initial.Visibility = Visibility.Hidden; img.Source = source; }
        if (local != null || File.Exists(ThumbPath(key)))
        {
            try { Set(Decode(local ?? File.ReadAllBytes(ThumbPath(key)), cape)); } catch { }
        }
        if (img.Source == null && (hash != null || url != null)) box.Loaded += async (_, _) =>
        {
            if (img.Source != null) return;
            try { Set(await Task.Run(() => FetchIcon(key, url, hash, cape))); Appear(img); } catch { box.ToolTip = "Изображение недоступно"; }
        };
        return box;
    }
    static DockPanel WithIcon(UIElement icon, UIElement text)
    {
        var dock = new DockPanel(); DockPanel.SetDock(icon, Dock.Left); dock.Children.Add(icon); dock.Children.Add(text); return dock;
    }
    FrameworkElement PackImage()
    {
        var image = Picture(pack.Name, "pack:" + dir, local: pack.Avatar);
        image.Cursor = Cursors.Hand; image.ToolTip = "Изменить логотип сборки";
        image.MouseLeftButtonUp += (_, _) => { try { ChangeAvatar(); } catch (Exception ex) { Error(ex); } }; return image;
    }
    void ChangeAvatar()
    {
        var dialog = new UmfOpenFile { Filter = "Изображения|*.png;*.jpg;*.jpeg;*.bmp" };
        if (dialog.ShowDialog() != true) return;
        if (new FileInfo(dialog.FileName).Length > 12000000) throw new Exception("Выберите изображение до 12 МБ");
        var updated = pack with { Avatar = Encode(Decode(File.ReadAllBytes(dialog.FileName))) };
        Store.Save(dir, updated); pack = updated; ShowPage(current);
    }
    UIElement CapeSection()
    {
        var row = new WrapPanel();
        foreach (var c in capes)
        {
            if (c == null) continue;
            var label = c["alias"]?.ToString() ?? "Плащ"; string? url = c["url"]?.ToString();
            var active = c["state"]?.ToString() == "ACTIVE";
            var btn = Btn(active ? "Снять" : "Надеть", () => Run(async () =>
            {
                if (active) await Account(HttpMethod.Delete, "/capes/active");
                else await Account(HttpMethod.Put, "/capes/active", new StringContent(JsonSerializer.Serialize(new { capeId = c["id"]!.ToString() }), System.Text.Encoding.UTF8, "application/json"));
                await Refresh();
            }), !active);
            var contents = Stack(Picture(label, "cape:" + url, url, cape: true), T(label, 14, active ? Green : Ink, true), btn);
            contents.Width = 144; var tile = Card(contents, active ? "214631" : PanelBg, 10); tile.Margin = new(0, 0, 10, 6); row.Children.Add(tile);
        }
        return Stack(Split(T("Плащи аккаунта", 20, Ink, true), Btn("Обновить", () => Run(Refresh))), row.Children.Count == 0 ? T("Нет доступных плащей. Обновите список после получения плаща.", 14, Muted) : row);
    }
}
