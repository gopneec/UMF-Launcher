partial class Shell
{
    sealed partial class Creator
    {
        readonly Grid stage = new();
        Border? notice;
        readonly System.Windows.Threading.DispatcherTimer noticeTimer = new() { Interval = TimeSpan.FromSeconds(8) };
        void HideNotice()
        {
            noticeTimer.Stop();
            if (notice != null) stage.Children.Remove(notice);
            notice = null;
        }
        void ExportNotice(string version, string path)
        {
            HideNotice();
            var title = T(map.Name, 15, Ink, true); title.TextTrimming = TextTrimming.CharacterEllipsis;
            notice = Card(Stack(Split(T("✓   Мир создан", 17, "9FEEC3", true), ButtonFor("×", "Закрыть уведомление", HideNotice)), title, Split(T("Minecraft " + version, 14, Muted), ButtonFor("Открыть папку", "Показать сохранение в проводнике", () => { OpenFolder(path); HideNotice(); }, true))), "1D332B", 13);
            notice.Width = 338; notice.HorizontalAlignment = HorizontalAlignment.Right; notice.VerticalAlignment = VerticalAlignment.Bottom; notice.Margin = new(0, 0, 16, 16);
            notice.BorderBrush = B("488B68"); notice.BorderThickness = new(1, 1, 1, 3);
            notice.MouseEnter += (_, _) => noticeTimer.Stop(); notice.MouseLeave += (_, _) => { if (notice != null) noticeTimer.Start(); };
            stage.Children.Add(notice); Appear(notice); noticeTimer.Start();
        }
        UmfDialog PopupWindow(string title, int width = 486)
        {
            return new UmfDialog(title, width, this);
        }
        bool Discard()
        {
            if (!dirty) return true;
            var answer = Prompt("UMF World Creator", "Сохранить изменения карты?", "Сохранить", "Не сохранять", allowCancel: true, owner: this);
            if (answer == MessageBoxResult.No) return true;
            if (answer != MessageBoxResult.Yes) return false;
            try { return Save(false); } catch (Exception ex) { Error(ex); return false; }
        }
        bool Save(bool copy)
        {
            string? dest = path;
            if (copy || dest == null)
            {
                var file = new UmfSaveFile { InitialDirectory = Projects, DefaultExt = ".umfworld", Filter = "UMF World |*.umfworld", FileName = Regex.Replace(map.Name, @"[^\p{L}\d _-]", "_") + ".umfworld" };
                if (file.ShowDialog(this) != true) return false; dest = file.FileName;
            }
            map.End(); Store.Atomic(dest, map.Save()); path = dest; dirty = false; info.Text = "Проект сохранён • " + path; return true;
        }
        void Replace(Landscape value, string? file)
        {
            map = value; path = file; name.Text = map.Name; dirty = file == null;
            view.Reset(map); view.Cut = false; view.Three = false; radius = Math.Min(18, map.W / 4); target = map.Sea + 3;
            FillPieces(); Mode(false); Switch(false); info.Text = $"Сид {map.Seed}   ·   Уровень воды {map.Sea}   ·   Сохранение проекта — Ctrl+S";
        }
        void LoadProject()
        {
            var file = new UmfOpenFile { InitialDirectory = Projects, Filter = "UMF World |*.umfworld" };
            if (file.ShowDialog(this) != true || !Discard()) return;
            if (new FileInfo(file.FileName).Length > 67108864) throw new InvalidDataException("Проект превышает 64 МБ");
            Replace(Landscape.Load(File.ReadAllBytes(file.FileName), map.Pieces), file.FileName);
        }
        static MapPiece ReadPiece(string path, string category = "Свои")
        {
            if (new FileInfo(path).Length > 8388608) throw new InvalidDataException("Схема больше 8 МБ");
            return new MapPiece(Path.GetFileNameWithoutExtension(path), category, File.ReadAllBytes(path));
        }
        void ImportPieces()
        {
            var file = new UmfOpenFile { Title = "Добавить схемы в библиотеку UMF", Filter = "Litematica |*.litematic", Multiselect = true };
            if (file.ShowDialog(this) != true) return;
            var errors = new List<string>(); MapPiece? last = null;
            foreach (var source in file.FileNames)
            {
                try
                {
                    var dir = folders[Category]; var item = ReadPiece(source, Category);
                    if (map.Pieces.FirstOrDefault(x => x.Category == Category && x.File.AsSpan().SequenceEqual(item.File)) is { } known) { last = known; continue; }
                    if (map.Pieces.Count >= 362 || map.Pieces.Sum(p => p.Blocks.Length) + item.Blocks.Length > 2000000) throw new Exception("Библиотека заполнена");
                    string filename = item.Name;
                    for (int i = 2; System.IO.File.Exists(Path.Combine(dir, filename + ".litematic")); i++) filename = item.Name + " " + i;
                    if (filename != item.Name) item = new MapPiece(filename, Category, item.File);
                    Store.Atomic(Path.Combine(dir, filename + ".litematic"), item.File);
                    map.Pieces.Add(item); last = item;
                }
                catch (Exception e) { errors.Add(Path.GetFileName(source) + " • " + e.Message); }
            }
            if (last != null)
            {
                group.SelectedItem = last.Category; FillPieces(); pieces.SelectedItem = last; Choose(MapTool.Single);
                info.Text = "Вставляются блоки и их состояния. Сущности и содержимое контейнеров не переносятся.";
            }
            if (errors.Count > 0) Prompt("Не удалось добавить схемы", string.Join("\n", errors.Take(6)), "Закрыть", danger: true, owner: this);
        }
        async void NewMap()
        {
            try
            {
                var d = PopupWindow("Создание мира");
                var title = Field("Новый мир", 390); title.MaxLength = 64;
                var w = Field("512", 95); var l = Field("512", 95); var seed = Field(Random.Shared.Next(1, 99999999).ToString(), 140);
                var sea = Field("63", 72);
                var mode = new ComboBox { ItemsSource = new[] { "Остров с рекой", "Материк", "Ровный", "Суперплоский" }, SelectedIndex = 0, Margin = new(3) };
                var hint = T("", 14, Muted); hint.TextWrapping = TextWrapping.Wrap;
                void Describe()
                {
                    sea.IsEnabled = mode.SelectedIndex != 3; seed.IsEnabled = mode.SelectedIndex < 2;
                    hint.Text = mode.SelectedIndex switch { 0 => "Горы и побережье, русло реки и подземные тоннели.", 1 => "Холмистая суша с низинами и пещерами.", 2 => "Ровная поверхность с глубоким каменным слоем для тоннелей.", _ => "Дёрн, два слоя земли и бедрок. Поверхность на Y −61." };
                }
                mode.SelectionChanged += (_, _) => Describe(); Describe();
                var error = T("", 13, "FFB793"); error.TextWrapping = TextWrapping.Wrap;
                Landscape? next = null;
                void Accept()
                {
                    try
                    {
                        int number = mode.SelectedIndex < 2 ? int.Parse(seed.Text) : 0;
                        next = new Landscape(int.Parse(w.Text), int.Parse(l.Text), number, mode.SelectedIndex == 3 ? -62 : int.Parse(sea.Text), map.Pieces) { Name = string.IsNullOrWhiteSpace(title.Text) ? "Новый мир" : title.Text.Trim() };
                        d.DialogResult = true;
                    }
                    catch (Exception ex) { error.Text = ex is InvalidDataException ? ex.Message : "Введите целые числа"; }
                }
                d.Body = Card(Stack(T("Новый мир", 23, Ink, true), title, mode, hint, T("Размер в блоках  ·  кратно 16", 14, Muted),
                    Row(T("Ширина"), w, T("Длина"), l),
                    GridRow(new[] { 256, 512, 1024, 2048, 4096 }.Select(n => ButtonFor(n.ToString(), "Квадратная карта " + n + " × " + n, () => w.Text = l.Text = n.ToString())).ToArray()),
                    Row(T("Сид"), seed, T("Уровень воды"), sea), error, Row(Btn("Создать", Accept, true), Btn("Отмена", d.Close))), PanelBg, 22);
                if (d.ShowDialog() != true || !Discard()) return;
                working = true; IsEnabled = false; info.Text = "Генерация рельефа…"; int style = mode.SelectedIndex;
                await Task.Run(() => next!.Generate(style)); Replace(next!, null);
            }
            catch (Exception ex) { Error(ex); }
            finally { working = false; IsEnabled = true; }
        }
        async void ExportWorld()
        {
            try
            {
                var d = PopupWindow("Экспорт мира", 522);
                var version = new ComboBox { ItemsSource = MapExport.Versions.Keys.ToList(), SelectedItem = MapExport.Versions.ContainsKey(shell.pack.Game) ? shell.pack.Game : "1.21.1", Margin = new(3) };
                var destination = T("", 14, Muted); destination.TextWrapping = TextWrapping.Wrap;
                var into = Btn("В сборку", () => d.DialogResult = true, true);
                bool external = false;
                void Target()
                {
                    into.IsEnabled = version.SelectedItem as string == shell.pack.Game && !SessionStats.Running(shell.dir);
                    into.Opacity = into.IsEnabled ? 1 : .45;
                    destination.Text = into.IsEnabled ? "В папку saves сборки «" + shell.pack.Name + "» или в отдельный каталог." : "Для этой версии выберите папку или откройте сборку той же версии с закрытой игрой.";
                }
                Target(); version.SelectionChanged += (_, _) => Target();
                var note = T($"Создаётся отдельный мир в творческом режиме. За краем карты появится неровный берег с плавным спуском в бесконечный океан до Y {map.Sea}. Схемы переносят блоки без сущностей и данных контейнеров. Проверьте совместимость своих блоков с версией игры.", 14, Muted); note.TextWrapping = TextWrapping.Wrap;
                d.Body = Card(Stack(T("Экспорт для Minecraft Java", 22, Ink, true), T(map.Name + "    /    " + map.W + " × " + map.L), T("Версия игры", 14, Muted), version, destination, note, Row(into, Btn("Выбрать папку", () => { external = true; d.DialogResult = true; }), Btn("Отмена", d.Close))), PanelBg, 22);
                if (d.ShowDialog() != true) return;
                string folder = Path.Combine(shell.dir, "saves");
                if (external)
                {
                    var picker = new UmfFolder { Title = "Родительская папка нового мира" };
                    if (picker.ShowDialog(this) != true) return; folder = picker.FolderName;
                }
                var v = (string)version.SelectedItem; working = true;
                using var token = new CancellationTokenSource();
                var progress = PopupWindow("Запись мира", 420);
                progress.DismissOnBackdrop = false;
                var line = T("Подготовка чанков…", 17, Ink, true); var bar = new ProgressBar { Minimum = 0, Maximum = 100, Height = 12, Margin = new(4), Foreground = B(Green) };
                progress.Body = Card(Stack(line, bar, Btn("Отменить", token.Cancel)), PanelBg, 20);
                progress.Closing += (_, e) => { if (working) { e.Cancel = true; token.Cancel(); } };
                IsEnabled = false; progress.Show();
                string created;
                try
                {
                    int last = -1;
                    created = await Task.Run(() => new MapExport(map, v).Write(folder, x =>
                    {
                        if (last == x) return; last = x; Dispatcher.InvokeAsync(() => { line.Text = "Minecraft " + v + "   ·   " + x + " %"; bar.Value = x; });
                    }, token.Token));
                }
                finally { working = false; IsEnabled = true; progress.Close(); Activate(); }
                ExportNotice(v, created);
            }
            catch (OperationCanceledException) { info.Text = "Экспорт отменён"; }
            catch (Exception ex) { Error(ex); }
            finally { working = false; IsEnabled = true; }
        }
    }
}
