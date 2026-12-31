partial class Shell
{
    string Skins => Path.Combine(Store.Home, "skins");
    string? editing;
    string Draft => editing ?? Path.Combine(Store.Home, "draft.atanorskin");
    static Project ReadPng(Stream f)
    {
        var frame = new PngBitmapDecoder(f, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.None).Frames[0];
        if (frame.PixelWidth != 64 || frame.PixelHeight != 64) throw new Exception("Нужен PNG 64 × 64");
        var b = new byte[16384]; new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0).CopyPixels(b, 256, 0); return new(b, false);
    }
    void EditSkin(Project item, string name, string? path = null)
    {
        if (!Online) return;
        AutoSave(); Directory.CreateDirectory(Skins);
        if (path == null)
        {
            string stem = Regex.Replace(name, @"[^\p{L}\d _-]", "").Trim();
            if (stem.Length == 0) stem = "Скин";
            stem = stem[..Math.Min(stem.Length, 48)];
            if (!ValidSkinName(stem)) stem = "Скин";
            path = Path.Combine(Skins, stem + ".atanorskin");
            for (int i = 2; File.Exists(path); i++) path = Path.Combine(Skins, stem + " " + i + ".atanorskin");
            Store.Atomic(path, JsonSerializer.SerializeToUtf8Bytes(item));
        }
        editing = path; skin = item with { Pixels = [.. item.Pixels] }; history.Clear(); flat = false; modelView = null;
        var exterior = view.MaskForOuter(item.Slim);
        view.Outer = Enumerable.Range(0, 4096).Any(i => exterior[i] && skin.Pixels[4 * i + 3] > 0);
        ShowPage(5);
    }
    void ImportSkin()
    {
        if (!Online) return;
        var f = new UmfOpenFile { Filter = "Проект или PNG|*.atanorskin;*.png" };
        if (f.ShowDialog() == true) EditSkin(LoadSkin(f.FileName), Path.GetFileNameWithoutExtension(f.FileName));
    }
    Project TemplateSkin(int style)
    {
        var old = skin; NewSkin(); var p = skin; skin = old;
        if (style == 0) return p;
        for (int i = 0; i < 16384; i += 4)
        {
            if (p.Pixels[i + 3] == 0) continue;
            int rgb = p.Pixels[i] | p.Pixels[i + 1] << 8 | p.Pixels[i + 2] << 16;
            int color = rgb switch
            {
                0x347053 => style == 1 ? 0x355684 : 0xA0442A,
                0x48AE75 => style == 1 ? 0x8ED6EB : 0xFFC768,
                0x674433 => style == 1 ? 0x28202E : 0xA65A30,
                0x243451 => style == 1 ? 0x363744 : 0x4C403A,
                _ => rgb
            };
            p.Pixels[i] = (byte)color; p.Pixels[i + 1] = (byte)(color >> 8); p.Pixels[i + 2] = (byte)(color >> 16);
        }
        return p;
    }
    UIElement Gallery()
    {
        if (!Online) return Card(Stack(T(prefs.Offline ? "Скины недоступны в офлайн-режиме" : "Войдите через Microsoft", 20, Ink, true), T("Для просмотра и редактирования скинов выберите аккаунт Microsoft.", 14, Muted), Btn("Открыть профиль", () => ShowPage(3), true)));
        Directory.CreateDirectory(Skins);
        var wrap = new WrapPanel();
        var renderer = new ModelView(168) { Grid = false, Outer = true };
        var motion = new SkinMotion();
        void Tile(Project p, string title, string? path = null, string label = "Открыть")
        {
            var rendered = renderer.Render(p.Pixels, p.Slim);
            var image = new Image { Source = new WriteableBitmap(rendered), Width = 168, Height = 168 };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
            var caption = T(title, 15, Ink, true); caption.ToolTip = title;
            FrameworkElement header = caption;
            if (path != null)
            {
                void Rename() => RenameSkin(path, title, newPath =>
                {
                    path = newPath; title = Path.GetFileNameWithoutExtension(path);
                    caption.Text = title; caption.ToolTip = title;
                });
                var actions=SkinActions(()=>path,()=>title,()=>EditSkin(p,title,path),Rename);
                actions.Width=32;actions.Height=26;actions.Padding=new(0);actions.Margin=new(1,1,1,2);
                caption.Cursor = Cursors.Hand; caption.MouseLeftButtonUp += (_, _) => Rename();
                header = Split(caption, actions);
            }
            header.Height = 30;
            var content = Stack(header, Card(image, "1B2729", 3), Btn(label, () => EditSkin(p, title, path)));
            content.Width = 176;
            var tile = Card(content, PanelBg, 12); tile.Height = 280; tile.Margin = new(0, 0, 12, 12);
            motion.Attach(tile, image, p); wrap.Children.Add(tile);
        }
        if (accountSkin != null) Tile(accountSkin, "Скин аккаунта", null, "Создать копию");
        var legacy = Path.Combine(Store.Home, "draft.atanorskin");
        var paths = Directory.GetFiles(Skins, "*.atanorskin").OrderByDescending(File.GetLastWriteTimeUtc).AsEnumerable();
        if (File.Exists(legacy)) paths = paths.Append(legacy);
        int broken = 0;
        foreach (var f in paths)
        {
            try { Tile(LoadSkin(f), f == legacy ? "Старый черновик" : Path.GetFileNameWithoutExtension(f), f); } catch { broken++; }
        }
        wrap.Children.Add(CreateSkinTile(renderer, motion));
        var list = Stack(Split(T("Мои скины", 20, Ink, true), IconButton("\uE8B5", "Скин аккаунта", () => Run(Refresh))), wrap);
        if (broken > 0) list.Children.Add(T("Не удалось прочитать проектов • " + broken, 14, "FFBF8A"));
        list.Children.Add(CapeSection());
        list.Children.Add(T("Шаблоны", 20, Ink, true)); wrap = new WrapPanel();
        foreach (var template in InstalledTemplates()) Tile(template.skin, template.name, null, "Использовать");
        if (wrap.Children.Count == 0) wrap.Children.Add(T("Загрузите клиент Minecraft через настройки, чтобы увидеть стандартные скины.", 14, Muted));
        list.Children.Add(wrap); return list;
    }
}
