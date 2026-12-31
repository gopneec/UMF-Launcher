partial class Shell
{
    static bool PackPage(int id) => id is 0 or 1 or 6 or 7;
    static int PageOrder(int id) => id switch
    {
        4 => 0, 0 => 1, 1 => 2, 6 => 3, 7 => 4, 2 => 5, 5 => 6, _ => 7
    };

    void SwitchPage(int previous, int next, UIElement page)
    {
        var outgoing = body;
        // Keep only the most recent outgoing page during rapid consecutive clicks.
        if (pageHost.Children.Count > 1) pageHost.Children.RemoveAt(0);
        bool animate = IsLoaded && SystemParameters.ClientAreaAnimation &&
            previous != next && outgoing.IsLoaded && outgoing.ActualWidth > 0;
        bool withinPack = PackPage(previous) && PackPage(next);
        var incoming = new ContentControl();
        UIElement target = incoming;
        if (withinPack && animate && page is StackPanel stack &&
            outgoing.Content is ScrollViewer { Content: StackPanel old, VerticalOffset: 0 })
        {
            // The first row contains the picker and tabs. Only slide the content below it.
            old.Children[0].Visibility = Visibility.Hidden;
            var header = stack.Children[0];
            stack.Children.RemoveAt(0);
            page = Stack(header, stack);
            target = stack;
        }
        incoming.Content = Scroll(page);
        body = incoming;
        if (!animate) pageHost.Children.Clear();
        pageHost.Children.Add(incoming);
        if (!animate) return;

        outgoing.IsHitTestVisible = false;
        outgoing.IsEnabled = false;
        var fade = new DoubleAnimation(outgoing.Opacity, 0, TimeSpan.FromMilliseconds(145))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
        };
        fade.Completed += (_, _) => { if (outgoing.Parent == pageHost) pageHost.Children.Remove(outgoing); };
        outgoing.BeginAnimation(OpacityProperty, fade);

        var offset = new TranslateTransform();
        target.RenderTransform = offset;
        double distance = (withinPack ? 14 : 22) * Math.Sign(PageOrder(next) - PageOrder(previous));
        offset.BeginAnimation(TranslateTransform.XProperty,
            new DoubleAnimation(distance, 0, TimeSpan.FromMilliseconds(withinPack ? 205 : 260))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.Stop
            });
        target.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(190))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        });
    }
}
