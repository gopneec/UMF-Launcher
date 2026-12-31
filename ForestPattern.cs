record ForestEntry(string Key, string Label, int[] Ids)
{
    public override string ToString() => Label;
}
sealed class ForestPattern
{
    public readonly (ForestEntry Entry, int Weight)[] Parts;
    public readonly int Gap, Total;
    public ForestPattern(List<MapPiece> pieces, IEnumerable<(ForestEntry Entry, int Weight)> parts)
    {
        Parts = parts.ToArray();
        Total = Parts.Sum(p => p.Weight);
        Gap = Math.Max(3, (int)Math.Round(Parts.Sum(p => p.Weight * p.Entry.Ids.Average(i => pieces[i].Span)) / Total) + 1);
    }
    public int Pick(int i, int j, int seed)
    {
        double pick = Landscape.Hash(i, j, seed ^ 0x7351742) / 4294967296.0 * Total;
        foreach (var (entry, weight) in Parts)
        {
            pick -= weight;
            if (pick < 0) return entry.Ids[Landscape.Hash(i, j, seed ^ 0x1234056) % entry.Ids.Length];
        }
        return Parts[^1].Entry.Ids[0];
    }
}
partial class Shell
{
    sealed partial class Creator
    {
        static string RecipePath => Path.Combine(Store.Home, "forest-pattern.json");
        ForestPattern? forest;
        bool mixed;
        List<ForestEntry> ForestChoices()
        {
            var entries = new List<ForestEntry>();
            for (int k = 0; k < CustomTrees.Species.Length; k++)
            {
                var species = CustomTrees.Species[k];
                foreach (bool young in new[] { true, false })
                {
                    int[] ids = Enumerable.Range(1, 5).Select(n => map.Pieces.FindIndex(p => p.Category == "Деревья / " + species && p.Name == CustomTrees.Variant(k, young, n))).Where(i => i >= 0).ToArray();
                    if (ids.Length != 0) entries.Add(new("group:" + species + (young ? "-y" : "-o"), species + (young ? " · молодые" : " · старые") + $"  ×{ids.Length}", ids));
                }
            }
            for (int id = 0; id < map.Pieces.Count; id++)
            {
                var p = map.Pieces[id];
                if (p.Category is "Повозки" or "Колодцы" or "Детали") continue;
                string key = "file:" + Convert.ToHexString(SHA256.HashData(p.File));
                if (!entries.Any(e => e.Key == key)) entries.Add(new(key, p.Name + "  /  " + p.Category, [id]));
            }
            return entries;
        }
        void LoadForest()
        {
            var entries = ForestChoices();
            Dictionary<string, int> weights = new();
            try { if (File.Exists(RecipePath)) weights = JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllBytes(RecipePath)) ?? new(); }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
            var parts = entries.Where(e => weights.GetValueOrDefault(e.Key) is > 0 and <= 100).Select(e => (e, weights[e.Key])).ToList();
            if (parts.Count == 0) parts = entries.Where(e => e.Key.StartsWith("group:Дуб-") || e.Key == "group:Берёза-y" || e.Key == "group:Ель-o").Select(e => (e, e.Key == "group:Дуб-o" ? 40 : 20)).ToList();
            if (parts.Count > 0) forest = new(map.Pieces, parts);
        }
        void EditForest()
        {
            var d = PopupWindow("Состав леса", 610);
            var entries = ForestChoices();
            var weights = forest?.Parts.ToDictionary(p => p.Entry.Key, p => p.Weight) ?? new Dictionary<string, int>();
            var rows = Stack();
            var scroll = Scroll(rows); scroll.Height = Math.Clamp(SystemParameters.WorkArea.Height - 345, 160, 385);
            var picker = new ComboBox { Margin = new(3), MaxDropDownHeight = 280 };
            var groups = new ComboBox { ItemsSource = new[] { "По возрасту", "По одной схеме" }, SelectedIndex = 0, Margin = new(3) };
            void Filter()
            {
                picker.ItemsSource = entries.Where(e => e.Key.StartsWith("group:") == (groups.SelectedIndex == 0)).ToList(); picker.SelectedIndex = 0;
            }
            groups.SelectionChanged += (_, _) => Filter(); Filter();
            var count = T("", 14, Muted);
            var apply = ButtonFor("Применить", "Сохранить пропорции и включить смешанный паттерн", () =>
            {
                var parts = entries.Where(e => weights.ContainsKey(e.Key)).Select(e => (e, weights[e.Key])).ToArray();
                if (parts.Length == 0) return;
                Store.Atomic(RecipePath, JsonSerializer.SerializeToUtf8Bytes(weights));
                forest = new(map.Pieces, parts); mixed = true; Controls(); d.DialogResult = true;
            }, true);
            void Render()
            {
                rows.Children.Clear();
                var labels = new Dictionary<string, TextBlock>();
                void Update()
                {
                    int total = weights.Values.Sum();
                    foreach (var (key, label) in labels) label.Text = $"{100.0 * weights[key] / total:0.#}%";
                    count.Text = weights.Count == 0 ? "Добавьте деревья в паттерн" : $"Позиций в паттерне   {weights.Count}";
                    apply.IsEnabled = total > 0;
                }
                foreach (var item in entries.Where(e => weights.ContainsKey(e.Key)))
                {
                    var value = T("", 14, Green, true); value.Width = 62; labels[item.Key] = value;
                    var slider = Tip(new Slider { Minimum = 1, Maximum = 100, Value = weights[item.Key], IsSnapToTickEnabled = true, TickFrequency = 1, Margin = new(4, 4, 8, 2) }, "Относительный вес. Справа показана доля среди всех деревьев.");
                    var number = T(weights[item.Key].ToString(), 14, Muted); number.Width = 32;
                    slider.ValueChanged += (_, _) => { weights[item.Key] = (int)slider.Value; number.Text = weights[item.Key].ToString(); Update(); };
                    var label = T(item.Label, 14, Ink, true); label.TextTrimming = TextTrimming.CharacterEllipsis;
                    var preview = new Image { Source = MapView.Miniature(map.Pieces[item.Ids[0]], 0), Width = 54, Height = 54, Margin = new(2, 0, 9, 0) };
                    var row = new DockPanel(); DockPanel.SetDock(preview, Dock.Left); row.Children.Add(preview);
                    row.Children.Add(Split(Stack(Split(label, value), Split(slider, number)), ButtonFor("×", "Убрать из паттерна", () => { weights.Remove(item.Key); Render(); })));
                    rows.Children.Add(Card(row, "26332F", 6));
                }
                Update();
            }
            var add = ButtonFor("+ Добавить", "Добавить выбранную группу или файл", () =>
            {
                if (picker.SelectedItem is ForestEntry item && weights.TryAdd(item.Key, 20)) { Render(); scroll.ScrollToEnd(); }
            });
            var note = T("Вес определяет долю в смеси. Внутри группы варианты выбираются равновероятно. Плотность настраивается на карте.", 14, Muted); note.TextWrapping = TextWrapping.Wrap;
            d.Body = Card(Stack(Split(T("Состав леса", 21, Ink, true), groups), note, Split(picker, add), scroll, Split(count, ButtonFor("Очистить", "Убрать все позиции", () => { weights.Clear(); Render(); })), GridRow(ButtonFor("Отмена", "Не менять состав", () => d.Close()), apply)), PanelBg, 16);
            Render(); d.ShowDialog();
        }
    }
}
