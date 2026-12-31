partial class Shell
{
    sealed class UmfOpenFile : UmfPicker { }
    sealed class UmfSaveFile : UmfPicker { }
    sealed class UmfFolder : UmfPicker { }
    abstract class UmfPicker
    {
        public string Title = "", Filter = "", DefaultExt = "", InitialDirectory = "", FileName = "", FolderName = "";
        public string[] FileNames = [];
        public bool Multiselect;
        static readonly Dictionary<string, string> recent = new();
        record Entry(string Full, bool Folder)
        {
            public string Name => Path.GetFileName(Full);
            public override string ToString() => Name;
        }
        public bool? ShowDialog(Window? owner = null)
        {
            bool folder = this is UmfFolder, save = this is UmfSaveFile;
            var masks = Filter.Split('|').Last().Split(';', StringSplitOptions.RemoveEmptyEntries).Select(x => x.TrimStart('*')).ToArray();
            string ext = DefaultExt.Length > 0 ? DefaultExt : masks.FirstOrDefault() ?? "";
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string start = InitialDirectory.Length > 0 ? InitialDirectory : recent.GetValueOrDefault(Filter, documents);
            var d = new UmfDialog(Title.Length > 0 ? Title : save ? "Сохранить как" : folder ? "Выбор папки" : Multiselect ? "Открыть файлы" : "Открыть файл", 800, owner ?? FrontWindow());
            var path = Field("", 500); path.Width = double.NaN;
            var input = Field(FileName, 485); input.Width = double.NaN;
            var msg = T("", 14, Muted); msg.TextTrimming = TextTrimming.CharacterEllipsis;
            var list = new ListBox
            {
                ItemContainerStyle = (Style)d.FindResource("FileRow"),
                Background = Texture(Dark),
                Foreground = B(Ink),
                BorderThickness = new(0),
                SelectionMode = Multiselect ? SelectionMode.Extended : SelectionMode.Single,
                Height = Math.Clamp(SystemParameters.WorkArea.Height - 290, 190, 374),
                Margin = new(3)
            };
            ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
            VirtualizingPanel.SetVirtualizationMode(list, VirtualizationMode.Recycling);
            var places = Stack(); places.Width = 162;
            var placeList = Scroll(places); placeList.Height = list.Height;
            var current = ""; int revision = 0; bool closed = false;
            d.Closed += (_, _) => { closed = true; revision++; };
            void Info(string text, bool error = false) { msg.Text = text; msg.ToolTip = text; msg.Foreground = B(error ? "FFAB98" : Muted); }
            string Resolve(string raw)
            {
                var value = Environment.ExpandEnvironmentVariables(raw.Trim().Trim('"'));
                return Path.GetFullPath(value, current.Length == 0 ? documents : current);
            }
            bool Supported(string name) => masks.Any(ext => name.EndsWith(ext, StringComparison.OrdinalIgnoreCase));
            async void Visit(string raw)
            {
                int request = ++revision;
                try
                {
                    string dir = Resolve(raw);
                    Info("Чтение папки…"); list.IsEnabled = false;
                    var entries = await Task.Run(() => Directory.EnumerateFileSystemEntries(dir, "*", new EnumerationOptions { AttributesToSkip = FileAttributes.System, IgnoreInaccessible = false })
                        .Select(f => new Entry(f, Directory.Exists(f)))
                        .Where(x => x.Folder || (!folder && Supported(x.Full)))
                        .OrderByDescending(x => x.Folder).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToArray());
                    if (request != revision || closed) return;
                    path.Text = current = dir; path.CaretIndex = path.Text.Length; list.ItemsSource = entries;
                    if (!save) input.Clear();
                    if (entries.Length > 0) list.ScrollIntoView(entries[0]);
                    Info(folder ? "Выберите папку или оставьте текущую" : Multiselect ? "Ctrl или Shift для выбора нескольких файлов    ·    " + string.Join("  ", masks) : "Форматы    " + string.Join("  ", masks));
                }
                catch (Exception ex) { if (request == revision && !closed) { Info(ex.Message, true); path.Text = current; } }
                finally { if (request == revision && !closed) list.IsEnabled = true; }
            }
            void Place(string name, string full)
            {
                if (string.IsNullOrEmpty(full)) return;
                var b = Btn(name, () => Visit(full)); b.Height = 36; b.FontSize = 14; b.ToolTip = full; places.Children.Add(b);
            }
            Place("Рабочий стол", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            Place("Загрузки", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
            Place("Документы", documents);
            Place("Изображения", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
            Place("Папка игры", Store.Root);
            if (InitialDirectory.Length > 0) Place("Проекты", InitialDirectory);
            foreach (string drive in Environment.GetLogicalDrives()) Place(drive, drive);
            void Accept()
            {
                try
                {
                    if (!list.IsEnabled) return;
                    if (path.Text != current)
                    {
                        string dest = Resolve(path.Text);
                        if (!folder && (File.Exists(dest) || save && !Directory.Exists(dest))) { list.UnselectAll(); input.Text = dest; path.Text = current; }
                        else { Visit(dest); return; }
                    }
                    if (current.Length == 0) return;
                    if (folder)
                    {
                        FolderName = list.SelectedItem is Entry entry ? entry.Full : current;
                        if (!Directory.Exists(FolderName)) throw new IOException("Папка недоступна.");
                    }
                    else
                    {
                        if (list.SelectedItem is Entry { Folder: true } dir && !input.IsKeyboardFocusWithin) { Visit(dir.Full); return; }
                        var selected = list.SelectedItems.Cast<Entry>().Where(e => !e.Folder).Select(e => e.Full).ToArray();
                        if (!save && Multiselect && selected.Length > 1) FileNames = selected;
                        else
                        {
                            if (string.IsNullOrWhiteSpace(input.Text)) throw new IOException("Укажите имя файла.");
                            string target = Resolve(input.Text);
                            if (Directory.Exists(target)) { Visit(target); return; }
                            if (save && !Supported(target)) target += ext;
                            if (!Supported(target)) throw new IOException("Выберите файл подходящего формата.");
                            if (!Directory.Exists(Path.GetDirectoryName(target))) throw new IOException("Папка не существует.");
                            if (save && File.Exists(target) && !Confirm($"Заменить файл «{Path.GetFileName(target)}»?", "Заменить", "Отмена", true, "Файл уже существует")) return;
                            FileNames = [target];
                        }
                        if (!save && FileNames.Any(f => !File.Exists(f))) throw new IOException("Указанный файл не найден.");
                        FileName = FileNames[0];
                    }
                    recent[Filter] = current; d.DialogResult = true;
                }
                catch (Exception ex) { Info(ex.Message, true); }
            }
            void Up() { if (current.Length > 0 && Directory.GetParent(current) is { } parent) Visit(parent.FullName); }
            void NewDirectory()
            {
                if (current.Length == 0 || !list.IsEnabled) return;
                var create = new UmfDialog("Новая папка", 406, d);
                var field = Field("", 338); var error = T("", 13, "FFAB98");
                var ok = Btn("Создать", () =>
                {
                    string name = field.Text.Trim();
                    try
                    {
                        if (name.Length == 0 || name.EndsWith('.') || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new IOException("Недопустимое название папки.");
                        string target = Path.Combine(current, name);
                        if (Directory.Exists(target)) throw new IOException("Папка уже существует.");
                        Directory.CreateDirectory(target); create.DialogResult = true; Visit(target);
                    }
                    catch (Exception ex) { error.Text = ex.Message; }
                }, true);
                ok.IsDefault = true; create.Body = Card(Stack(T("Название"), field, error, Row(Btn("Отмена", create.Close), ok)));
                create.Loaded += (_, _) => field.Focus(); create.ShowDialog();
            }
            list.SelectionChanged += (_, _) =>
            {
                if (list.SelectedItem is not Entry e) return;
                if (!e.Folder) input.Text = e.Name; else if (!save) input.Clear();
                if (Multiselect) Info("Выбрано файлов    " + list.SelectedItems.Cast<Entry>().Count(x => !x.Folder));
                if (folder) Info("Выбрано    " + e.Full);
            };
            input.TextChanged += (_, _) => { if (input.IsKeyboardFocusWithin && list.SelectedItems.Count > 0) list.UnselectAll(); };
            list.MouseDoubleClick += (_, e) =>
            {
                if (e.OriginalSource is not DependencyObject source || ItemsControl.ContainerFromElement(list, source) is not ListBoxItem) return;
                if (list.SelectedItem is Entry { Folder: true } item) Visit(item.Full); else Accept();
                e.Handled = true;
            };
            list.PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Back) { Up(); e.Handled = true; }
                if (e.Key == Key.Enter)
                {
                    if (list.SelectedItem is Entry { Folder: true } item) Visit(item.Full); else Accept();
                    e.Handled = true;
                }
            };
            d.PreviewKeyDown += (_, e) => { if (e.Key == Key.L && Keyboard.Modifiers == ModifierKeys.Control) { path.Focus(); path.SelectAll(); e.Handled = true; } };
            var go = Btn(folder ? "Выбрать папку" : save ? "Сохранить" : "Открыть", Accept, true); go.IsDefault = true;
            var top = Split(path, Row(Btn("Вверх", Up), Btn("+ Папка", NewDirectory)));
            var middle = new DockPanel(); DockPanel.SetDock(placeList, Dock.Left); middle.Children.Add(placeList); middle.Children.Add(list);
            var panel = Stack(top, middle, msg);
            if (!folder) panel.Children.Add(input);
            var actions = Row(Btn("Отмена", d.Close), go); actions.HorizontalAlignment = HorizontalAlignment.Right;
            panel.Children.Add(actions); d.Body = Card(panel, PanelBg, 15);
            d.Loaded += (_, _) => { Visit(Directory.Exists(start) ? start : documents); if (save) { input.Focus(); input.SelectAll(); } else list.Focus(); };
            return d.ShowDialog();
        }
    }
}
