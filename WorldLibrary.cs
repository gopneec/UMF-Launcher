partial class Shell
{
    sealed partial class Creator
    {
        readonly Dictionary<string, string> folders = new(StringComparer.OrdinalIgnoreCase);
        string Category => group.SelectedItem as string ?? "Свои";
        bool TreeGroup => Category == "Деревья" || Category.StartsWith("Деревья / ");
        static string ValidFolder(string name)
        {
            name = name.Trim();
            if (name.Length is 0 or > 48 || name.EndsWith('.') || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)", RegexOptions.IgnoreCase)) throw new InvalidDataException("Проверьте название папки (до 48 символов).");
            return name;
        }
        static string Folder(string parent, string name)
        {
            var path = Path.Combine(parent, ValidFolder(name));
            if (Directory.CreateDirectory(path).Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Ссылки на каталоги не поддерживаются.");
            return path;
        }
        void RefreshFolders(string selected)
        {
            folders.Clear();
            foreach (var key in new[] { "Деревья", "Повозки", "Колодцы", "Детали", "Свои" }) folders[key] = Folder(Library, key);
            void Scan(string dir, string prefix, int depth)
            {
                if (depth >= 6) return;
                foreach (var path in Directory.EnumerateDirectories(dir).OrderBy(Path.GetFileName))
                {
                    if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) continue;
                    var name = prefix + Path.GetFileName(path);
                    folders[name] = path;
                    Scan(path, name + " / ", depth + 1);
                }
            }
            Scan(Library, "", 0);
            group.ItemsSource = folders.Keys.ToList();
            group.SelectedItem = selected;
        }
        void NewFolder()
        {
            var d = PopupWindow("Папки и разделы");
            var parent = new ComboBox { ItemsSource = new[] { "Библиотека" }.Concat(folders.Keys.Where(k => k.Split(" / ").Length < 5)).ToArray(), SelectedIndex = 0, Margin = new(3) };
            var title = Field("", 380); var sections = Field("", 380);
            var error = T("", 14, "FFAB88"); error.TextWrapping = TextWrapping.Wrap;
            void Accept()
            {
                try
                {
                    string key = parent.SelectedIndex == 0 ? "" : (string)parent.SelectedItem;
                    string name = ValidFolder(title.Text);
                    string[] sub = sections.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(ValidFolder).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                    string dir = Folder(key == "" ? Library : folders[key], name);
                    foreach (var s in sub) Folder(dir, s);
                    var selected = (key == "" ? "" : key + " / ") + name + (sub.Length > 0 ? " / " + sub[0] : "");
                    RefreshFolders(selected);
                    group.SelectedItem = folders.Keys.First(k => k.Equals(selected, StringComparison.OrdinalIgnoreCase));
                    d.DialogResult = true;
                }
                catch (Exception ex) { error.Text = ex.Message; }
            }
            d.Body = Card(Stack(T("Новая папка или раздел", 21, Ink, true), T("Расположение"), parent, T("Название"), title, T("Разделы через запятую  ·  по желанию"), sections, T("Например, Хвойные, Лиственные", 13, Muted), error, GridRow(ButtonFor("Отмена", "Закрыть", () => d.Close()), ButtonFor("Создать", "Создать папку с разделами", Accept, true))));
            d.ShowDialog();
        }
    }
}
