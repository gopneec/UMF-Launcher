partial class Shell
{
    static Window? FrontWindow() => Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsVisible)
        ?? Application.Current?.Windows.OfType<Window>().LastOrDefault(w => w.IsVisible && w.IsEnabled);

    sealed class UmfDialog : Window
    {
        readonly ContentControl host = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch };
        public bool DismissOnBackdrop { get; set; } = true;
        public FrameworkElement Body { set => host.Content = value; }
        public UmfDialog(string title, int width, Window? owner)
        {
            Title = title; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.Height; FontFamily = Rounded.Value; FontSize = 15;
            Background = Texture(PanelBg); UseLayoutRounding = true;
            var work = SystemParameters.WorkArea;
            Width = Math.Min(width, work.Width - 12);
            MaxHeight = work.Height - 12;
            if (owner is { IsVisible: true }) { Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner; ShowInTaskbar = false; }
            else WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var close = Btn("×", Close); close.Width = 34; close.Height = 29; close.Padding = new(0, 0, 0, 3);
            close.FontSize = 20; close.ToolTip = "Закрыть  ·  Esc";
            System.Windows.Automation.AutomationProperties.SetName(close, "Закрыть");
            var mark = (Viewbox)Logo(); mark.Width = 24; mark.Height = 24; mark.Margin = new(9, 0, 6, 0); mark.ToolTip = "UMF Launcher";
            var caption = Split(T(title, 14, Ink, true), close);
            DockPanel.SetDock(mark, Dock.Left); caption.Children.Insert(0, mark);
            caption.Background = Texture(Dark); caption.Height = 42;
            var accent = new Border { Background = Accent(), Height = 3 };
            var layout = new DockPanel();
            DockPanel.SetDock(caption, Dock.Top); layout.Children.Add(caption);
            DockPanel.SetDock(accent, Dock.Top); layout.Children.Add(accent);
            var view = Scroll(host); view.MaxHeight = Math.Max(120, MaxHeight - 49);
            layout.Children.Add(view);
            var panel = new Border { Background = Background, BorderBrush = B("58635F"), BorderThickness = new(1, 1, 1, 3), Child = layout };
            if (Owner is { IsVisible: true } parent && parent.Content is FrameworkElement { ActualWidth: > 0, ActualHeight: > 0 } client)
            {
                // ShowDialog disables the owner. The dialog owns its own clickable backdrop.
                var screen = client.PointToScreen(new Point(0, 0));
                var origin = PresentationSource.FromVisual(client)!.CompositionTarget!.TransformFromDevice.Transform(screen);
                panel.Width = Math.Min(Width, client.ActualWidth - 8);
                panel.VerticalAlignment = VerticalAlignment.Center;
                panel.HorizontalAlignment = HorizontalAlignment.Center;
                SizeToContent = SizeToContent.Manual;
                WindowStartupLocation = WindowStartupLocation.Manual;
                AllowsTransparency = true;
                Background = Brushes.Transparent;
                Left = origin.X; Top = origin.Y;
                Width = client.ActualWidth; Height = client.ActualHeight; MaxHeight = double.PositiveInfinity;
                view.MaxHeight = Math.Max(100, Math.Min(view.MaxHeight, Height - 63));
                var backdrop = new Grid { Background = new SolidColorBrush(Color.FromArgb(106, 0, 0, 0)) };
                backdrop.Children.Add(panel);
                Content = backdrop;
                bool pressed = false;
                backdrop.PreviewMouseLeftButtonDown += (_, e) =>
                {
                    pressed = DismissOnBackdrop && e.OriginalSource == backdrop && Mouse.Captured == null;
                    if (pressed) e.Handled = true;
                };
                backdrop.PreviewMouseLeftButtonUp += (_, e) =>
                {
                    bool dismiss = pressed && DismissOnBackdrop && e.OriginalSource == backdrop;
                    pressed = false;
                    if (dismiss) { e.Handled = true; Close(); }
                };
                var shift = new TranslateTransform();
                panel.RenderTransform = shift;
                Point start = default;
                caption.MouseLeftButtonDown += (_, e) =>
                {
                    if (close.IsMouseOver) return;
                    var pos = e.GetPosition(backdrop);
                    start = new Point(pos.X - shift.X, pos.Y - shift.Y);
                    e.Handled = true; caption.CaptureMouse();
                };
                caption.MouseMove += (_, e) =>
                {
                    if (!caption.IsMouseCaptured) return;
                    var pos = e.GetPosition(backdrop);
                    double dx = Math.Max(0, (backdrop.ActualWidth - panel.ActualWidth) / 2);
                    double dy = Math.Max(0, (backdrop.ActualHeight - panel.ActualHeight) / 2);
                    shift.X = Math.Clamp(pos.X - start.X, -dx, dx);
                    shift.Y = Math.Clamp(pos.Y - start.Y, -dy, dy);
                };
                caption.MouseLeftButtonUp += (_, _) => caption.ReleaseMouseCapture();
            }
            else
            {
                Content = panel;
                caption.MouseLeftButtonDown += (_, e) => { if (!close.IsMouseOver && e.LeftButton == MouseButtonState.Pressed) { e.Handled = true; DragMove(); } };
            }
            KeyDown += (_, e) => { if (e.Key == Key.Escape && !e.Handled && Keyboard.FocusedElement is not ComboBox { IsDropDownOpen: true }) { e.Handled = true; Close(); } };
            Loaded += (_, _) => Enter(host);
        }
    }
    static MessageBoxResult Prompt(string title, string text, string yes, string? no = null, bool danger = false, bool allowCancel = false, Window? owner = null)
    {
        var d = new UmfDialog(title, 492, owner ?? FrontWindow());
        var result = MessageBoxResult.Cancel;
        Button Choice(string label, MessageBoxResult answer, bool primary = false)
        {
            void Finish() { result = answer; d.Close(); }
            var b = primary && danger ? Danger(label, Finish) : Btn(label, Finish, primary);
            b.MinWidth = 106; b.Height = 41;
            return b;
        }
        var accept = Choice(yes, MessageBoxResult.Yes, true);
        var actions = Row(); actions.HorizontalAlignment = HorizontalAlignment.Right; actions.Margin = new(0, 16, 0, 0);
        Button focus = accept;
        if (allowCancel) { focus = Choice("Отмена", MessageBoxResult.Cancel); actions.Children.Add(focus); }
        if (no != null)
        {
            var decline = Choice(no, MessageBoxResult.No); actions.Children.Add(decline);
            if (!allowCancel) focus = decline;
        }
        actions.Children.Add(accept);
        if (no == null) accept.IsDefault = true;
        var body = T(text, 16, Ink, true); body.TextWrapping = TextWrapping.Wrap; body.TextTrimming = TextTrimming.None;
        var message = Scroll(body); message.MaxHeight = Math.Min(310, SystemParameters.WorkArea.Height * .48);
        var badge = T(danger ? "!" : no != null ? "?" : "i", 23, "FFFFFF", true);
        badge.HorizontalAlignment = HorizontalAlignment.Center; badge.Margin = new(0);
        var sign = new Border
        {
            Width = 38,
            Height = 38,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new(0, 4, 12, 0),
            Background = danger ? Texture("A63C36") : Accent(),
            BorderBrush = B(danger ? "672624" : "163B2C"),
            BorderThickness = new(0, 0, 0, 4),
            Child = badge
        };
        var row = new DockPanel(); DockPanel.SetDock(sign, Dock.Left); row.Children.Add(sign); row.Children.Add(message);
        var panel = Stack(row, actions); panel.Margin = new(22, 18, 19, 16); d.Body = panel;
        d.Loaded += (_, _) => focus.Focus();
        d.ShowDialog(); return result;
    }
    static void Notice(string text, string title = "UMF Launcher") => Prompt(title, text, "Понятно");
    static bool Confirm(string msg, string yes = "Да", string no = "Нет", bool danger = false, string title = "Подтверждение") =>
        Prompt(title, msg, yes, no, danger) == MessageBoxResult.Yes;
    static void Error(Exception e) => Prompt("Не удалось выполнить", e.GetBaseException().Message, "Закрыть", danger: true);
}
