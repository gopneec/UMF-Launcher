partial class Shell
{
    enum Burst { Trade, Added, Broken }
    readonly ParticleLayer particles = new();
    Point Origin(FrameworkElement? source)
    {
        if (source is { IsVisible: true } && source.IsDescendantOf(this))
            return source.TranslatePoint(new Point(source.ActualWidth / 2, source.ActualHeight / 2), particles);
        return new Point(ActualWidth * .5, ActualHeight * .42);
    }
    void Emit(Burst kind, Point at)
    {
        if (prefs.HideParticles || !SystemParameters.ClientAreaAnimation || !IsVisible || WindowState == WindowState.Minimized) return;
        particles.Play(kind, at);
    }

    sealed class ParticleLayer : FrameworkElement
    {
        // A single transparent drawing layer for the window. No per-particle controls.
        readonly record struct Dot(Point Origin, double Born, double Life, double DX, double DY,
            double Size, double Phase, Drawing Sprite, bool Falling);
        readonly List<Dot> dots = new(64);
        readonly DrawingVisual visual = new();
        protected override int VisualChildrenCount => 1;
        protected override Visual GetVisualChild(int index) => index == 0 ? visual : throw new ArgumentOutOfRangeException(nameof(index));
        TimeSpan? lastFrame;
        readonly Stopwatch clock = new();
        static readonly Drawing[] trade = [
            PixelArt(["...1...","..121..",".12221.","1223221",".12221.","..121..","...1..."],"176536","67E84F","E3FFAD"),
            PixelArt(["..1..","..2..","12321","..2..","..1.."],"3CB751","ADFF66","F7FFDB"),
            PixelArt([".2.","232",".1."],"17814D","75E965","E0FFBD")
        ];
        static readonly Drawing[] added = [
            PixelArt(["..1..",".232.","13231",".232.","..1.."],"BC7325","FFCD48","FFF6BD"),
            PixelArt([".22.","2312","2122",".11."],"13816F","55F3C6","EDFFF1"),
            PixelArt([".2.","232",".1."],"DA922E","FFE195","FFFFFF")
        ];
        static readonly Drawing[] rubble = [
            PixelArt(["221","231","111"],"58453B","A47952","D7A771"),
            PixelArt([".21","321","11."],"484950","86828A","BBB8B2"),
            PixelArt(["322","211"],"754639","C37254","E89769")
        ];
        static Drawing PixelArt(string[] rows, params string[] colors)
        {
            var brushes = colors.Select(B).ToArray();
            var sprite = new DrawingGroup();
            using (var dc = sprite.Open())
            {
                for (int y = 0; y < rows.Length; y++)
                    for (int x = 0; x < rows[y].Length; x++)
                        if (rows[y][x] != '.') dc.DrawRectangle(brushes[rows[y][x] - '1'], null, new Rect(x, y, 1, 1));
            }
            sprite.Freeze();
            return sprite;
        }
        public ParticleLayer()
        {
            IsHitTestVisible = false;
            Focusable = false;
            ClipToBounds = true;
            RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
            AddVisualChild(visual);
            Unloaded += (_, _) => Stop();
            IsVisibleChanged += (_, _) => { if (!IsVisible) Stop(); };
        }
        void Frame(object? sender, EventArgs args)
        {
            var time = ((RenderingEventArgs)args).RenderingTime;
            if (time == lastFrame) return;
            lastFrame = time;
            double now = clock.Elapsed.TotalSeconds;
            for (int i = dots.Count - 1; i >= 0; i--)
                if (now >= dots[i].Born + dots[i].Life) dots.RemoveAt(i);
            if (dots.Count == 0) { Stop(); return; }
            using var dc = visual.RenderOpen();
            DrawFrame(dc, now);
        }
        public void Stop()
        {
            if (!clock.IsRunning) return;
            CompositionTarget.Rendering -= Frame;
            lastFrame = null; clock.Reset(); dots.Clear();
            using var clear = visual.RenderOpen();
        }
        public void Play(Burst kind, Point center)
        {
            if (ActualWidth < 2 || ActualHeight < 2) return;
            if (!clock.IsRunning) { clock.Start(); CompositionTarget.Rendering += Frame; }
            double now = clock.Elapsed.TotalSeconds;
            var random = Random.Shared;
            double Range(double lo, double hi) => lo + random.NextDouble() * (hi - lo);
            var sprites = kind switch { Burst.Trade => trade, Burst.Broken => rubble, _ => added };
            bool large = kind == Burst.Trade, falling = kind == Burst.Broken;
            int count = large ? 26 : falling ? 13 : 10;
            if (dots.Count + count > 64) dots.RemoveRange(0, dots.Count + count - 64);
            for (int i = 0; i < count; i++)
            {
                double side = i % 2 == 0 ? -1 : 1;
                double x = large ? side * Range(16, 130) : Range(-16, 16);
                double y = large ? Range(-31, -22) : Range(-8, 8);
                var pos = new Point(center.X + x, center.Y + y);
                double dx = side * (large ? Range(12, 95) : Range(8, 57));
                double dy = large ? Range(75, 186) : falling ? Range(18, 60) : Range(38, 91);
                double life = large ? Range(.68, 1.16) : Range(.44, .75);
                double delay = large ? (i / 9) * .115 + Range(0, .045) : Range(0, .075);
                dots.Add(new(pos, now + delay, life, dx, dy, Range(1.7, large ? 3.7 : 2.8),
                    Range(0, Math.Tau), sprites[i % sprites.Length], falling));
            }
        }
        void DrawFrame(DrawingContext dc, double now)
        {
            foreach (var p in dots)
            {
                double t = (now - p.Born) / p.Life;
                if (t <= 0 || t >= 1) continue;
                double ease = t * (2 - t);
                double drift = p.Falling ? 0 : 7 * t * Math.Sin(t * 7 + p.Phase);
                double x = p.Origin.X + p.DX * ease + drift;
                double y = p.Origin.Y - p.DY * (p.Falling ? t : ease) + (p.Falling ? 129 * t * t : 0);
                double alpha = Math.Min(1, Math.Min(t * 9, (1 - t) * 3.3));
                double size = p.Size * (.65 + .35 * alpha);
                if (!p.Falling) size *= 1 + .18 * Math.Sin(p.Phase + t * 13);
                var bounds = p.Sprite.Bounds;
                dc.PushOpacity(alpha);
                dc.PushTransform(new MatrixTransform(size, 0, 0, size, x - bounds.Width * size * .5, y - bounds.Height * size * .5));
                dc.DrawDrawing(p.Sprite);
                dc.Pop(); dc.Pop();
            }
        }
    }
}
