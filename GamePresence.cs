record GamePresence(int Pid, long Started)
{
    static string Marker => Path.Combine(Store.Home, "active-game.json");
    public static void Record(Process game, DateTime start) => Store.Atomic(Marker, JsonSerializer.SerializeToUtf8Bytes(new GamePresence(game.Id, start.Ticks)));
    public static bool Current()
    {
        if (!File.Exists(Marker)) return false;
        try
        {
            var marker = JsonSerializer.Deserialize<GamePresence>(File.ReadAllBytes(Marker))!;
            using var game = Process.GetProcessById(marker.Pid);
            return !game.HasExited && game.StartTime.ToUniversalTime().Ticks == marker.Started;
        }
        catch { return false; }
    }
    public static bool ClientWindow(string title) => Regex.IsMatch(title, @"^Minecraft(?:$|[ *-]+(?:\d|[ ]*\d|Forge|Fabric|NeoForge|Quilt))", RegexOptions.IgnoreCase);
#if DEBUG
    internal static bool IsolatedTest;
#endif
    public static bool External()
    {
#if DEBUG
        if (IsolatedTest) return false;
#endif
        bool java = false;
        foreach (var name in new[] { "javaw", "java" })
        {
            var processes = Process.GetProcessesByName(name);
            try
            {
                foreach (var proc in processes)
                {
                    java = true;
                    try { if (ClientWindow(proc.MainWindowTitle)) return true; } catch (InvalidOperationException) { }
                }
            }
            finally { foreach (var proc in processes) proc.Dispose(); }
        }
        if (!java) return false;
        // Only request PIDs. Do not fetch Java command lines or access tokens.
        try
        {
            dynamic locator = Activator.CreateInstance(Type.GetTypeFromProgID("WbemScripting.SWbemLocator")!)!;
            dynamic service = locator.ConnectServer(".", @"root\cimv2");
            dynamic matches = service.ExecQuery("SELECT ProcessId FROM Win32_Process WHERE (Name='javaw.exe' OR Name='java.exe') AND (CommandLine LIKE '%net.minecraft.client.main.Main%' OR (CommandLine LIKE '%--gameDir%' AND CommandLine LIKE '%--assetsDir%') OR CommandLine LIKE '%org.prismlauncher.EntryPoint%')");
            return matches.Count > 0;
        }
        catch { return false; }
    }
    public static bool Active() => Current() || Directory.EnumerateDirectories(Store.Packs).Any(SessionStats.Running) || External();
    public static void RequireIdle()
    {
        if (Active()) throw new InvalidOperationException("Minecraft уже запущен. Закройте игру перед запуском другой сборки.");
    }
}
partial class Shell
{
    readonly System.Windows.Threading.DispatcherTimer gameTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    bool checkingGame, inGame;
    Button? startButton;
    void DisplayPresence(bool active)
    {
        inGame = active;
        if (startButton == null) return;
        startButton.Content = active ? "В ИГРЕ" : restoring != null ? "ВХОД…" : prefs.Offline ? "ИГРАТЬ ОФЛАЙН" : "ИГРАТЬ";
        startButton.IsEnabled = !active && restoring == null;
        startButton.BorderBrush = B(active ? "373A3B" : "095027");
        startButton.Background = active ? Buttons.Value[0] : Accent();
        startButton.ToolTip = active ? "Minecraft уже запущен" : null;
    }
    async void RefreshGame()
    {
        if (checkingGame || busy || current is not (4 or 0)) return;
        checkingGame = true;
        try
        {
            bool active = await Task.Run(GamePresence.Active);
            if (busy) return;
            bool changed = active != inGame;
            if (changed) DisplayPresence(active);
            if (changed && current == 0) ShowPage(0);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        finally { checkingGame = false; }
    }
    void ObserveGame()
    {
        gameTimer.Tick += (_, _) => RefreshGame();
        Activated += (_, _) => { RefreshGame(); gameTimer.Start(); };
        Deactivated += (_, _) => gameTimer.Stop();
        Closed += (_, _) => gameTimer.Stop();
    }
}
