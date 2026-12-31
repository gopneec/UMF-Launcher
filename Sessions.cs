record SessionStats(long Seconds = 0, int Starts = 0, int Code = 0, string Reason = "")
{
    static string FilePath(string root) => Path.Combine(root, "playtime.json");
    public static SessionStats Read(string root)
    {
        try { return JsonSerializer.Deserialize<SessionStats>(File.ReadAllBytes(FilePath(root))) ?? new(); } catch { return new(); }
    }
    public static string Describe(string text)
    {
        text = text.ToLowerInvariant();
        if (text.Contains("outofmemoryerror") || text.Contains("java heap space")) return "Java не хватило памяти. Проверьте лимит ОЗУ в настройках.";
        if (text.Contains("unsupportedclassversionerror")) return "Версия Java слишком старая для одного из компонентов.";
        if (text.Contains("glfw error") || text.Contains("opengl error")) return "Ошибка графики. Проверьте драйвер видеокарты и шейдеры.";
        if (text.Contains("incompatible mod") || text.Contains("mod resolution") || text.Contains("missing mandatory")) return "Несовместимые моды или отсутствующая зависимость. Проверьте сборку.";
        if (text.Contains("mixin") && text.Contains("error")) return "Ошибка Mixin. Попробуйте отключить недавно обновлённые моды.";
        if (text.Contains("nosuchmethoderror") || text.Contains("noclassdeffounderror")) return "Не найден класс или метод. Проверьте версии библиотек и модов.";
        return "Точную причину определить не удалось. Посмотрите журнал игры.";
    }
    static string Diagnose(string root, DateTime start)
    {
        string text = "";
        try
        {
            var folder = Path.Combine(root, "crash-reports");
            var report = Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.txt").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault() : null;
            foreach (var file in new[] { report, Path.Combine(root, "logs", "latest.log") })
            {
                if (file == null || File.GetLastWriteTimeUtc(file) < start.AddSeconds(-1)) continue;
                using var f = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                if (file != report) f.Position = Math.Max(0, f.Length - 262144);
                var bytes = new byte[262144]; text += System.Text.Encoding.UTF8.GetString(bytes, 0, f.ReadAtLeast(bytes, bytes.Length, false));
            }
        }
        catch { }
        return Describe(text);
    }
    public static bool Running(string root)
    {
        try { using var f = File.Open(Path.Combine(root, ".playing"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite); return false; }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
        catch (IOException) { return true; }
    }
    public static void Start(Process game, string root)
    {
        GamePresence.RequireIdle();
        if (!game.Start()) throw new Exception("Не удалось запустить Java");
        var start = game.StartTime.ToUniversalTime();
        if (game.HasExited) { Finish(root, start, game.ExitTime.ToUniversalTime(), game.ExitCode); return; }
        GamePresence.Record(game, start);
        var info = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = root };
        info.ArgumentList.Add("--session"); info.ArgumentList.Add(game.Id.ToString()); info.ArgumentList.Add(start.Ticks.ToString());
        using var watcher = Process.Start(info);
    }
    public static void Watch(int pid, long ticks)
    {
        var root = Environment.CurrentDirectory;
        if (!File.Exists(Path.Combine(root, "pack.json"))) return;
        using var guard = File.Open(Path.Combine(root, ".playing"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var start = new DateTime(ticks, DateTimeKind.Utc);
        try
        {
            using var game = Process.GetProcessById(pid);
            _ = game.Handle;
            if (game.StartTime.ToUniversalTime() != start) return;
            game.WaitForExit(); Finish(root, start, game.ExitTime.ToUniversalTime(), game.ExitCode);
        }
        catch (ArgumentException) { Finish(root, start, DateTime.UtcNow, -1); }
    }
    public static void Finish(string root, DateTime start, DateTime end, int code)
    {
        var old = Read(root);
        var stats = new SessionStats(old.Seconds + Math.Max(0, (long)(end - start).TotalSeconds), old.Starts + 1, code, code == 0 ? "" : Diagnose(root, start));
        Store.Atomic(FilePath(root), JsonSerializer.SerializeToUtf8Bytes(stats));
    }
}
partial class Shell
{
    UIElement ToolsBar()
    {
        var s = SessionStats.Read(dir);
        var time = T($"{s.Seconds / 3600} ч {s.Seconds / 60 % 60} мин   ·   Сеансов {s.Starts}" + (SessionStats.Running(dir) ? "   ·   В игре" : ""), 15, Green, true);
        var actions = Row(Btn("Миры", Worlds), Btn("Диагностика", Diagnostics), Btn("Обновить моды", UpdateMods, true));
        if (File.Exists(Store.UndoPath(dir))) actions.Children.Add(Btn("Откатить", Rollback));
        var panel = Stack(Split(time, actions));
        if (s.Code != 0) panel.Children.Add(T($"Вылет  /  {s.Code}    {s.Reason}", 14, "FFAB90"));
        return Card(panel);
    }
    void Diagnostics() => Run(async () =>
    {
        var result = await Task.Run(() => Store.Issues(pack)); var s = SessionStats.Read(dir);
        var w = Dialog("Диагностика сборки", 680);
        var lines = Stack(T("Проверка модов", 22, Ink, true), T(result.Count == 0 ? "Явных конфликтов в метаданных не найдено" : "Предупреждений  •  " + result.Count, 16, Green));
        foreach (var line in result) { var t = T(line); t.TextWrapping = TextWrapping.Wrap; lines.Children.Add(t); }
        var scroll = Scroll(lines); scroll.MaxHeight = 300;
        w.Body = Card(Stack(scroll, T("Последний запуск", 18, Ink, true), T(s.Starts == 0 ? "Сеансов пока нет" : s.Code == 0 ? "Игра закрыта штатно" : s.Code + "  /  " + s.Reason, 14), Row(Btn("Журналы", () => OpenFolder(Path.Combine(dir, "logs"))), Btn("Отчёты", () => OpenFolder(Path.Combine(dir, "crash-reports"))), Btn("Закрыть", w.Close, true))));
        w.ShowDialog();
    });
    public static void MoveWorld(string world, string to)
    {
        var target = Path.Combine(to, "saves"); Directory.CreateDirectory(target);
        foreach (var d in new[] { world, Path.GetDirectoryName(world)!, target, to }) if (File.GetAttributes(d).HasFlag(FileAttributes.ReparsePoint)) throw new Exception("Перенос через ссылки недоступен.");
        if (!File.Exists(Path.Combine(world, "level.dat"))) throw new Exception("Мир не найден");
        var dest = Path.Combine(target, Path.GetFileName(world));
        if (Directory.Exists(dest)) throw new Exception("В сборке уже есть мир с таким именем.");
        var file = Path.Combine(world, "session.lock");
        if (File.Exists(file)) { using var check = File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None); }
        Directory.Move(world, dest);
    }
    void Worlds()
    {
        var w = Dialog("Миры сборки", 690);
        var folder = Path.Combine(dir, "saves"); Directory.CreateDirectory(folder);
        var targets = Directory.GetDirectories(Store.Packs).Where(x => x != dir && File.Exists(Path.Combine(x, "pack.json"))).Select(x => (path: x, p: Store.Read(Path.Combine(x, "pack.json")))).ToArray();
        var c = new ComboBox { ItemsSource = targets.Select(x => x.p.Name + "  /  " + x.p.Game + " · " + x.p.Family + "  /  " + Path.GetFileName(x.path)[^Math.Min(5, Path.GetFileName(x.path).Length)..]).ToArray(), SelectedIndex = 0, Margin = new(3) };
        var list = Stack();
        void RefreshWorlds()
        {
            list.Children.Clear();
            foreach (var path in Directory.GetDirectories(folder).Where(x => File.Exists(Path.Combine(x, "level.dat"))).OrderByDescending(x => File.GetLastWriteTime(Path.Combine(x, "level.dat"))))
            {
                var label = Path.GetFileName(path);
                var move = Btn("Перенести", () =>
                {
                    var dest = targets[c.SelectedIndex];
                    if (SessionStats.Running(dir) || SessionStats.Running(dest.path)) throw new Exception("Сначала закройте игру.");
                    if (!Confirm($"Переместить «{label}» в «{dest.p.Name}»?\nMinecraft {pack.Game} → {dest.p.Game}. Другая версия игры или набор модов могут повредить мир. В исходной сборке мир исчезнет.")) return;
                    MoveWorld(path, dest.path); RefreshWorlds();
                }, true);
                move.IsEnabled = targets.Length > 0;
                list.Children.Add(Card(Split(Stack(T(label, 16, Ink, true), T(File.GetLastWriteTime(Path.Combine(path, "level.dat")).ToString("g"), 13, Muted)), Row(Btn("Папка", () => OpenFolder(path)), move)), Dark, 8));
            }
            if (list.Children.Count == 0) list.Children.Add(T("В этой сборке ещё нет сохранённых миров.", 15, Muted));
        }
        RefreshWorlds(); var scroll = Scroll(list); scroll.MaxHeight = 322;
        w.Body = Card(Stack(Split(T("Миры  /  " + pack.Name, 21, Ink, true), Btn("Открыть saves", () => OpenFolder(folder))), T(targets.Length == 0 ? "Для переноса создайте вторую сборку" : "Куда перенести мир", 14, Muted), c, scroll, Btn("Закрыть", w.Close))); w.ShowDialog();
    }
}
