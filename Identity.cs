using CmlLib.Core.Auth;
using CmlLib.Core.Auth.Microsoft;
using CmlLib.Core.Auth.Microsoft.Sessions;
using XboxAuthNet.Game.Accounts;
using XboxAuthNet.Game.Accounts.JsonStorage;

sealed class Vault : IJsonStorage
{
    public static string FileName => Path.Combine(Store.Home, "account.dat");
    public JsonNode? Data;
    public JsonNode? ReadAsJsonNode() => Data;
    public void Write(JsonNode node, JsonSerializerOptions? options) => Data = node.DeepClone();
    public void Load()
    {
        byte[] clear = ProtectedData.Unprotect(File.ReadAllBytes(FileName), null, DataProtectionScope.CurrentUser);
        try { Data = JsonNode.Parse(clear); } finally { CryptographicOperations.ZeroMemory(clear); }
    }
    public void Commit()
    {
        if (Data is not JsonObject obj || obj.Count == 0) throw new Exception("Сеанс Microsoft не сохранён. Повторите вход.");
        byte[] clear = JsonSerializer.SerializeToUtf8Bytes(Data);
        try { Store.Atomic(FileName, ProtectedData.Protect(clear, null, DataProtectionScope.CurrentUser)); }
        finally { CryptographicOperations.ZeroMemory(clear); }
    }
}
partial class Shell
{
    record Preferences(bool Offline = false, string Nick = "", string PackId = "", string Root = "", int Ram = 3072, bool CloseAfterLaunch = false, int Theme = 0, bool Wallpaper = false, string AccentColor = "", bool HideParticles = false, bool SkipIntro = false);
    Preferences prefs = new();
    string SettingsFile => Path.Combine(Store.Home, "player.json");
    bool Online => !prefs.Offline && session != null;
    string Player => restoring != null ? "Microsoft   /   Вход…" : prefs.Offline ? "Офлайн   /   " + prefs.Nick : Online ? "Microsoft   /   " + session!.Username : File.Exists(Vault.FileName) ? "Microsoft   /   Повторить вход" : "Выбрать способ входа";
    static bool ValidNick(string? nick) => nick != null && Regex.IsMatch(nick, @"\A[A-Za-z0-9_]{3,16}\z");
    void LoadPrefs()
    {
        try
        {
            if (File.Exists(SettingsFile)) prefs = JsonSerializer.Deserialize<Preferences>(File.ReadAllBytes(SettingsFile)) ?? new();
            if (!ValidNick(prefs.Nick)) prefs = prefs with { Offline = false, Nick = "" };
        }
        catch { prefs = new(); }
        memory = prefs.Ram is >= 1024 and <= 65536 ? prefs.Ram : 3072;
        Store.RootOverride = null;
        if (!string.IsNullOrEmpty(prefs.Root))
        {
            if (Directory.Exists(Path.Combine(prefs.Root, "packs"))) Store.RootOverride = prefs.Root;
            else { prefs = prefs with { Root = "" }; Notice("Папка игры недоступна. Открыта стандартная папка. Проверьте подключение диска."); }
        }
    }
    void SavePrefs(Preferences next)
    {
        next = next with { PackId = Path.GetFileName(dir) };
        Store.Atomic(SettingsFile, JsonSerializer.SerializeToUtf8Bytes(next)); prefs = next;
    }
    void Offline(string name)
    {
        name = name.Trim();
        if (!ValidNick(name)) throw new Exception("Никнейм — от 3 до 16 символов. Используйте латинские буквы, цифры и подчёркивание.");
        CancelRestore();
        SavePrefs(prefs with { Offline = true, Nick = name });
        session = null; capes = []; accountSkin = null; ShowPage(4);
    }
    void Forget()
    {
        CancelRestore();
        File.Delete(Vault.FileName); session = null; capes = []; accountSkin = null; ShowPage(3);
    }
    static JsonXboxGameAccountManager Manager(Vault vault) => new(vault, JEGameAccount.FromSessionStorage,
        new JsonSerializerOptions(JsonXboxGameAccountManager.DefaultSerializerOption)
        {
            TypeInfoResolver = System.Text.Json.Serialization.Metadata.JsonTypeInfoResolver.Combine(
                CmlLib.Core.Auth.Microsoft.Serialization.MicrosoftAuthJsonContext.Default,
                XboxAuthNet.Game.Serialization.XboxGameJsonContext.Default)
        });
    CancellationTokenSource? restoring;
    Action? refreshAccountPanel;
    void CancelRestore()
    {
        var pending = restoring;
        restoring = null;
        pending?.Cancel();
    }
    static async Task<(Vault vault, MSession result, JsonArray capes)> Authenticate(bool restore, CancellationToken token)
    {
        var vault = new Vault();
        if (restore) vault.Load();
        var manager = Manager(vault);
        var handler = new JELoginHandlerBuilder().WithAccountManager(manager).Build();
        _ = manager.GetAccounts();
        var before = vault.Data;
        MSession result;
        if (restore)
        {
            var saved = manager.GetAccounts().FirstOrDefault() ?? throw new Exception("Нет сохранённого аккаунта.");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            result = await handler.AuthenticateSilently(saved, timeout.Token);
        }
        else result = await handler.AuthenticateInteractively();
        if (string.IsNullOrEmpty(result.Username) || string.IsNullOrEmpty(result.AccessToken)) throw new Exception("Вход в Minecraft не завершён.");
        if (ReferenceEquals(before, vault.Data)) manager.SaveAccounts();
        JsonArray available = [];
        if (manager.GetDefaultAccount() is JEGameAccount account && account.Profile != null)
            available = JsonSerializer.SerializeToNode(account.Profile.Capes)?.AsArray() ?? [];
        return (vault, result, available);
    }
    async Task Connect(bool restore, CancellationToken token = default)
    {
        if (!token.CanBeCanceled) CancelRestore();
        var login = restore ? await Task.Run(() => Authenticate(true, token), token)
                            : await Authenticate(false, token);
        // No stale background result may replace a different account or offline choice.
        token.ThrowIfCancellationRequested();
        login.vault.Commit();
        if (prefs.Offline) SavePrefs(prefs with { Offline = false });
        session = login.result; capes = login.capes; accountSkin = null;
    }
    async Task Restore()
    {
        using var request = new CancellationTokenSource();
        restoring = request;
        if (playerButton != null) playerButton.Content = Player;
        DisplayPresence(inGame);
        try
        {
            if (await Task.Run(System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable))
                await Connect(true, request.Token);
        }
        catch (Exception) when (request.IsCancellationRequested) { }
        catch (Exception) { /* Player offers another login without interrupting navigation. */ }
        if (request != restoring) return;
        restoring = null;
        if (playerButton != null) playerButton.Content = Player;
        DisplayPresence(inGame);
        if (current == 3) refreshAccountPanel?.Invoke();
        if (current == 2 && Online) ShowPage(2);
    }
    UIElement Accounts()
    {
        var nick = Field(prefs.Nick, 164); nick.MaxLength = 16;
        nick.KeyDown += (_, e) => { if (e.Key == Key.Enter) try { Offline(nick.Text); } catch (Exception ex) { Error(ex); } };
        var actions = Row();
        var heading = T(Player, 19, Green, true);
        refreshAccountPanel = () =>
        {
            heading.Text = Player;
            actions.Children.Clear();
            if (File.Exists(Vault.FileName) && !Online && restoring == null)
                actions.Children.Add(Btn("Вернуться в Microsoft", () => Run(async () => { await Connect(true); ShowPage(3); await Refresh(); }), true));
            actions.Children.Add(Btn(Online ? "Сменить аккаунт" : "Войти через Microsoft", () => Run(Login), !File.Exists(Vault.FileName)));
            if (File.Exists(Vault.FileName)) actions.Children.Add(Btn("Забыть аккаунт", () => { if (Confirm("Удалить сохранённый вход Microsoft на этом компьютере?", "Удалить", "Отмена", true, "Вход Microsoft")) Forget(); }));
        };
        refreshAccountPanel();
        return Stack(Card(Stack(heading, actions, T("Вход Microsoft сохраняется для вашего пользователя Windows.", 13, Muted))),
            Card(Stack(T("Офлайн по никнейму", 17, Ink, true), Row(T("Никнейм"), nick, Btn("Выбрать офлайн", () => Offline(nick.Text), prefs.Offline), Btn("Загрузить игру заранее", PrepareOffline)),
            T("Для игры без сети заранее загрузите выбранную сборку. Скины и плащи отключены.", 13, Muted))));
    }
}
