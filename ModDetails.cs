partial class Shell
{
    static DateTime nextTranslation;
    internal static async Task<string> TranslateDescription(string text, CancellationToken cancel)
    {
        if (string.IsNullOrWhiteSpace(text) || Regex.IsMatch(text, @"[А-Яа-яЁё]{3,}")) return text;
        var path = Path.Combine(Store.Home, "translations", Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text))) + ".txt");
        if (File.Exists(path)) return await File.ReadAllTextAsync(path, cancel);
        if (DateTime.UtcNow < nextTranslation) throw new Exception("Подождите несколько секунд перед следующим переводом.");
        nextTranslation = DateTime.UtcNow.AddSeconds(5);
        if (System.Text.Encoding.UTF8.GetByteCount(text) > 500) throw new Exception("Описание слишком длинное для перевода.");
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(7));
        using var response = await Catalog.Http.GetAsync("https://api.mymemory.translated.net/get?langpair=en%7Cru&q=" + Uri.EscapeDataString(text), limit.Token);
        response.EnsureSuccessStatusCode();
        var result = JsonNode.Parse(await response.Content.ReadAsStringAsync(limit.Token));
        string? value = result?["responseData"]?["translatedText"]?.ToString();
        if (result?["responseStatus"]?.ToString() != "200" || string.IsNullOrEmpty(value) || result?["quotaFinished"]?.ToString() == "true") throw new HttpRequestException();
        var output = System.Net.WebUtility.HtmlDecode(value);
        Store.Atomic(path, System.Text.Encoding.UTF8.GetBytes(output)); return output;
    }
    void ModDetails(Hit hit)
    {
        var win = Dialog("Modrinth", 565);
        var title = T(hit.Title, 21, Ink, true); title.TextWrapping = TextWrapping.Wrap;
        var desc = T(hit.Description, 16); desc.TextWrapping = TextWrapping.Wrap;
        var note = T("", 13, Muted); note.TextWrapping = TextWrapping.Wrap;
        var translate = Btn("На русский", () => { });
        bool translated = false;
        using var cancellation = new CancellationTokenSource();
        win.Closed += (_, _) => cancellation.Cancel();
        translate.ToolTip = "MyMemory получит только публичное описание на английском. Перевод сохраняется на компьютере.";
        if (Regex.IsMatch(hit.Description, @"[А-Яа-яЁё]{3,}")) translate.Visibility = Visibility.Collapsed;
        translate.Click += async (_, _) =>
        {
            if (translated) { desc.Text = hit.Description; translated = false; translate.Content = "На русский"; note.Text = ""; return; }
            translate.IsEnabled = false; note.Text = "Перевод…";
            try
            {
                desc.Text = await TranslateDescription(hit.Description, cancellation.Token);
                note.Text = "Машинный перевод • MyMemory"; translated = true; translate.Content = "Оригинал";
            }
            catch (Exception e) { note.Text = e is OperationCanceledException or HttpRequestException or JsonException ? "Перевод недоступен. Показан оригинал." : e.Message; }
            finally { translate.IsEnabled = true; }
        };
        var scroll = Scroll(desc); scroll.MaxHeight = 300;
        win.Body = Card(Stack(WithIcon(Picture(hit.Title, hit.Source + ":" + hit.Id, hit.Icon), title), scroll, note, Row(translate, Btn("Закрыть", win.Close, true))), PanelBg, 22);
        win.ShowDialog();
    }
}
