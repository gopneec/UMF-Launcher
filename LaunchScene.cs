using System.Globalization;
using ShapePath = System.Windows.Shapes.Path;
partial class Shell
{
    void StartIntro(Grid surface)
    {
        var scene = new LaunchScene(headerBrand) { Focusable = true };
        surface.Children.Add(scene);
        var clock = new Stopwatch();
        bool done = false;
        void Finish()
        {
            if (done) return;
            done = true;
            CompositionTarget.Rendering -= Frame;
            scene.Loaded -= Start;
            scene.Unloaded -= Stop;
            scene.MouseLeftButtonDown -= Skip;
            PreviewKeyDown -= Keys;
            headerBrand.Opacity = 1;
            surface.Children.Remove(scene);
        }
        void Frame(object? sender, EventArgs e)
        {
            double elapsed = clock.Elapsed.TotalSeconds;
            if (elapsed >= LaunchScene.Duration) Finish();
            else scene.Seek(elapsed);
        }
        void Start(object sender, RoutedEventArgs args)
        {
            if (done || clock.IsRunning) return;
            if (IsActive) scene.Focus();
            clock.Start();
            CompositionTarget.Rendering += Frame;
        }
        void Stop(object sender, RoutedEventArgs args) => Finish();
        void Skip(object sender, MouseButtonEventArgs args) { args.Handled = true; Finish(); }
        void Keys(object sender, KeyEventArgs e)
        {
            if (e.Key is Key.Escape or Key.Enter or Key.Space) { e.Handled = true; Finish(); }
            else if (e.Key == Key.Tab) e.Handled = true;
        }
        if (IsLoaded) scene.Loaded += Start;
        else ShowAfterFirstFrame(() => Start(scene, new RoutedEventArgs()));
        scene.Unloaded += Stop;
        scene.MouseLeftButtonDown += Skip;
        PreviewKeyDown += Keys;
    }

    sealed class LaunchScene : Grid
    {
        internal const double Duration = 2.0;
        internal static readonly Color ClearColor = Color.FromRgb(9, 14, 15);
        const double BreakTime = .56;
        readonly MatrixTransform wavePose = new();
        readonly UIElement wave;
        readonly Canvas stage = new() { Width = 1000, Height = 560 };
        readonly Canvas stars = new();
        readonly Border backdrop = new();
        readonly UIElement subtitle, headerMark, headerWord;
        static readonly Lazy<Geometry> Word = new(() => TextShape("UMF", FontWeights.Black, 116));
        public static StackPanel CreateHeaderBrand()
        {
            var name = new Canvas { Width = 60, Height = 40, VerticalAlignment = VerticalAlignment.Center };
            Add(name, new ShapePath { Data = Word.Value, Fill = Shade("F6FFF9"),
                RenderTransform = new MatrixTransform(Pose(5, 20, 24.0 / 116)) });
            return Row(Logo(), name);
        }
        readonly Canvas cube = new(), mark = BrandMark(), title = new();
        readonly MatrixTransform cubePose = new(), markPose = new(), letterPose = new(), textPose = new();
        readonly RectangleGeometry titleClip = new(), crackClip = new();
        readonly UIElement left, right, whole, crack, glow, letter;
        readonly MatrixTransform leftPose = new(), rightPose = new();
        readonly LinearGradientBrush subtitleInk = new(Color.FromRgb(180, 222, 205), Color.FromArgb(0, 180, 222, 205), 0);
        readonly (UIElement node, MatrixTransform pose, double x, double y, double size)[] chips = new (UIElement, MatrixTransform, double, double, double)[22];
        readonly double wordWidth;
        const string Seam = "M0,-96 L-10,-76 4,-68 -15,-48 2,-40 -8,-22 8,-16 0,0 13,12 -6,30 4,38 -12,55 2,64 -5,78 0,96";
        static double Ramp(double t, double a, double b) => Math.Clamp((t - a) / (b - a), 0, 1);
        static double Ease(double t, double a, double b)
        {
            double u = Ramp(t, a, b);
            return u * u * (3 - 2 * u);
        }
        static double Out(double t, double a, double b) => 1 - Math.Pow(1 - Ramp(t, a, b), 3);
        static Matrix Pose(double x, double y, double scale = 1, double angle = 0)
        {
            var m = Matrix.Identity;
            m.Scale(scale, scale);
            if (angle != 0) m.Rotate(angle);
            m.Translate(x, y);
            return m;
        }
        static Brush Shade(string hex)
        {
            var color = B(hex); color.Freeze(); return color;
        }
#if DEBUG
        // Bake the three views once for distribution instead of rasterizing on every launch.
        public static void BakeCube()
        {
            var block = Block();
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                for (int i = 0; i < 3; i++)
                {
                    var image = Fragment(block, i == 2 ? 1 : -i);
                    dc.PushTransform(new TranslateTransform(100 + i * 200, 100));
                    dc.DrawDrawing(image.Drawing);
                    dc.Pop();
                }
            }
            var bitmap = new RenderTargetBitmap(1200, 400, 192, 192, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bitmap));
            using var output = File.Create("IntroCube.png");
            png.Save(output);
        }
        static DrawingGroup Block()
        {
            var block = new DrawingGroup();
            var rand = new Random(79);
            using (var dc = block.Open())
            {
                void Face(Matrix projection, string from, string to)
                {
                    dc.PushTransform(new MatrixTransform(projection));
                    var fill = new LinearGradientBrush(((SolidColorBrush)B(from)).Color, ((SolidColorBrush)B(to)).Color, 65);
                    dc.DrawRectangle(fill, null, new Rect(0, 0, 8, 8));
                    for (int i = 0; i < 8; i++) for (int j = 0; j < 8; j++)
                        {
                            if (rand.Next(3) == 0) continue;
                            dc.PushOpacity(.035 + rand.NextDouble() * .105);
                            dc.DrawRectangle(Shade(rand.Next(2) == 0 ? "F3FFEA" : "044634"), null, new Rect(i, j, 1, 1));
                            dc.Pop();
                        }
                    dc.DrawGeometry(null, new Pen(Shade("58FFFFFF"), .14), Geometry.Parse("M0,8 V0 H8"));
                    dc.DrawGeometry(null, new Pen(Shade("38022E24"), .19), Geometry.Parse("M0,8 H8 V0"));
                    dc.Pop();
                }
                Face(new(10.5, 6, 0, 12, -84, -48), "45EFAB", "16BC7C");
                Face(new(10.5, -6, 0, 12, 0, 0), "199E78", "06574C");
                Face(new(10.5, -6, 10.5, 6, -84, -48), "B8FFD6", "55E8AC");
                dc.DrawGeometry(null, new Pen(Shade("ADDAFFEB"), 1.8), Geometry.Parse("M-84,-48 L0,0 84,-48 M0,0 V96"));
            }
            block.Freeze();
            return block;
        }
        static DrawingImage Fragment(DrawingGroup block, int side)
        {
            var group = new DrawingGroup();
            using (var dc = group.Open())
            {
                if (side != 0)
                {
                    var crop = Geometry.Parse(Seam + (side < 0 ? " H-100 V-96 Z" : " H100 V-96 Z"));
                    dc.PushClip(crop);
                }
                dc.DrawDrawing(block);
                if (side != 0)
                {
                    dc.DrawGeometry(null, new Pen(Shade("115B46"), 10) { LineJoin = PenLineJoin.Bevel }, Geometry.Parse(Seam));
                    dc.DrawGeometry(null, new Pen(Shade("C5FFE8"), 5) { LineJoin = PenLineJoin.Bevel }, Geometry.Parse(Seam));
                    dc.Pop();
                }
            }
            group.Freeze();
            return new DrawingImage(group);
        }
#endif
        static Geometry TextShape(string value, FontWeight weight, double size)
        {
            var text = new FormattedText(value, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface(Rounded.Value, FontStyles.Normal, weight, FontStretches.Normal), size, Brushes.White, 1);
            var shape = text.BuildGeometry(new Point());
            var bounds = shape.Bounds;
            shape.Transform = new TranslateTransform(-bounds.Left, -bounds.Top - bounds.Height / 2);
            shape.Freeze();
            return shape;
        }
        static UIElement Add(Canvas parent, UIElement child, double x = 0, double y = 0)
        {
            parent.Children.Add(child);
            Canvas.SetLeft(child, x); Canvas.SetTop(child, y);
            return child;
        }
        public LaunchScene(StackPanel header)
        {
            headerMark = ((Viewbox)header.Children[0]).Child;
            headerWord = ((Canvas)header.Children[1]).Children[0];
            header.Opacity = 0;
            ClipToBounds = true;
            Background = Brushes.Transparent;
            Children.Add(backdrop);
            backdrop.Background = new RadialGradientBrush(Color.FromRgb(17, 44, 37), ClearColor)
            { RadiusX = .59, RadiusY = .78 };
            Children.Add(new Viewbox { Child = stage, Stretch = Stretch.Uniform, MaxWidth = 1300 });
            Add(stage, stars);
            var rand = new Random(21);
            for (int i = 0; i < 66; i++)
            {
                double x = rand.Next(-510, 511), y = rand.Next(-320, 321);
                if (Math.Abs(x) < 240 && Math.Abs(y) < 130) continue;
                int s = rand.Next(2, 7);
                Add(stars, new Border { Width = s, Height = s, Background = Shade("74FFD0"), Opacity = rand.Next(3, 14) / 100.0 }, 500 + x, 280 + y);
            }
            glow = Add(stage, new Border
            {
                Width = 552,
                Height = 510,
                Background = new RadialGradientBrush(
                Color.FromArgb(115, 66, 255, 164), Color.FromArgb(0, 35, 206, 142))
            }, 224, 25);
            wave = Add(stage, new ShapePath
            {
                Data = Geometry.Parse("M0,-96 L84,-48 84,48 0,96 -84,48 -84,-48 Z"),
                Stroke = Shade("85FFBC"),
                StrokeThickness = 2.5,
                RenderTransform = wavePose
            }, 500, 280);
            var word = Word.Value;
            wordWidth = word.Bounds.Width;
            title.Clip = titleClip;
            Add(stage, title, 500, 280);
            Add(title, new ShapePath { Data = word, Fill = Shade("082E25"), RenderTransform = textPose }, 0, 4);
            Add(title, new ShapePath { Data = word, Fill = Shade("F6FFF9"), RenderTransform = textPose });
            var sub = TextShape("Многофункциональный лаунчер", FontWeights.Bold, 24);
            subtitle = Add(stage, new ShapePath { Data = sub, Fill = subtitleInk }, 500 - sub.Bounds.Width / 2, 359);
            Add(stage, mark, 500, 280);
            mark.RenderTransform = markPose;
            letter = mark.Children[3]; letter.RenderTransform = letterPose;
            Add(stage, cube, 500, 280);
            cube.RenderTransform = cubePose;
            var atlas = new BitmapImage(new Uri("pack://application:,,,/IntroCube.png"));
            atlas.Freeze();
            BitmapSource Sprite(int frame)
            {
                var image = new CroppedBitmap(atlas, new Int32Rect(frame * 400, 0, 400, 400));
                image.Freeze();
                return image;
            }
            var sprite = Sprite(0);
            UIElement Piece(BitmapSource image, MatrixTransform pose)
            {
                var pivot = new Canvas { RenderTransform = pose };
                Add(pivot, new Image { Source = image, Width = 200, Height = 200 }, -100, -100);
                return Add(cube, pivot);
            }
            whole = Piece(sprite, new MatrixTransform());
            left = Piece(Sprite(1), leftPose); right = Piece(Sprite(2), rightPose);
            var fissure = new Canvas { Clip = crackClip };
            crack = Add(cube, fissure);
            var lines = Geometry.Parse(Seam + " M-15,-48 L-39,-38 -45,-42 -67,-37 M-6,30 L-26,32 -29,22 -55,18 M13,12 L35,-6 46,-3 67,-25");
            foreach (var (width, color) in new[] { (13, "4045F9B8"), (7, "920C825B"), (3.4, "F0FFF4") })
                Add(fissure, new ShapePath { Data = lines, Stroke = Shade(color), StrokeThickness = width, StrokeLineJoin = PenLineJoin.Bevel });
            for (int i = 0; i < chips.Length; i++)
            {
                var pose = new MatrixTransform();
                var chip = Add(stage, new Image { Source = sprite, Width = 200, Height = 200, RenderTransform = pose }, 500, 280);
                chips[i] = (chip, pose, (i % 2 == 0 ? 1 : -1) * rand.Next(104, 332), rand.Next(-279, 116), rand.Next(5, 17) / 168.0);
            }
            Seek(0);
        }
        // Convert the live header geometry to stage coordinates, including the Viewbox
        // scale, window margins and layout rounding at the current display DPI.
        Matrix Land(UIElement anchor, Matrix origin, double amount, double centerY = 0)
        {
            var p = anchor.TranslatePoint(new Point(), stage);
            var edge = anchor.TranslatePoint(new Point(64, 0), stage);
            double scale = (edge.X - p.X) / 64;
            // Approach from below the header so the word clears the first tab.
            double horizontal = 1 - Math.Pow(1 - amount, 1.85);
            double vertical = Math.Pow(amount, 1.35);
            double size = origin.M11 + (scale - origin.M11) * horizontal;
            double x = origin.OffsetX + (p.X - 500 - origin.OffsetX) * horizontal;
            double y = origin.OffsetY + origin.M11 * centerY;
            y += (p.Y + scale * centerY - 280 - y) * vertical;
            return Pose(x, y - size * centerY, size);
        }

        // One clock drives the split, particle trajectories, wordmark and landing.
        public void Seek(double t)
        {
            double flight = Ease(t, 1.51, 1.99);
            double cover = 1 - Ease(t, 1.53, 1.985);
            backdrop.Opacity = stars.Opacity = cover;
            subtitle.Opacity = 1 - Ease(t, 1.54, 1.76);
            // Compact the impact and opening sequence, retaining the final reading pause.
            const double slideEnd = 1.46, speed = 1.25, timelineEnd = 2.32;
            t = t < slideEnd / speed ? t * speed
                : slideEnd + Ramp(t, slideEnd / speed, Duration) * (timelineEnd - slideEnd);
            double arrive = Out(t, 0, .29);
            double split = Out(t, BreakTime, 1.14);
            double flash = Ease(t, .36, .58) * (1 - Ease(t, .6, 1.04));
            glow.Opacity = (.16 + .8 * flash) * cover;
            double pulse = Out(t, BreakTime, .98);
            wavePose.Matrix = Pose(0, 0, .76 + 1.85 * pulse, -9 * (1 - pulse));
            wave.Opacity = .58 * Ease(t, BreakTime, .62) * (1 - Ease(t, .62, .96));

            // Rise, settle, then compress a little just before the fracture.
            double bounce = Math.Sin(Math.PI * Ramp(t, .06, .37));
            double windup = Ease(t, .31, .54) * (1 - Ease(t, .55, .66));
            double jolt = Math.Sin(2 * Math.PI * Ramp(t, .38, .55)) * 2.6;
            cube.Opacity = 1 - Ease(t, .79, 1.12);
            cubePose.Matrix = Pose(jolt, (1 - arrive) * 58 - bounce * 15 + windup * 6,
                .46 + .54 * arrive + .115 * bounce - .095 * windup,
                -34 * (1 - arrive) + 7 * bounce - 7 * windup);
            whole.Opacity = t < BreakTime ? 1 : 0;
            left.Opacity = right.Opacity = t < BreakTime ? 0 : 1;
            double fall = Ramp(t, BreakTime, 1.15);
            double dy = -74 * split + 220 * fall * fall;
            leftPose.Matrix = Pose(-split * 256, dy, 1 - .5 * fall, -55 * split);
            rightPose.Matrix = Pose(split * 246, dy - split * 18, 1 - .5 * fall, 62 * split);
            crackClip.Rect = new Rect(-100, -100, 200, 200 * Ramp(t, .27, .505));
            crack.Opacity = t < BreakTime ? 1 : 0;

            // The mark and the word move in opposite directions, then settle together.
            mark.Opacity = Ease(t, .53, .62);
            // Quintic easing peaks halfway through the slide and stops without a rebound.
            double uSlide = Ramp(t, .94, 1.46);
            double slide = uSlide * uSlide * uSlide * (10 + uSlide * (6 * uSlide - 15));
            double cx = -(wordWidth + 24) * .5 * slide, cy = -23 * slide;
            double punch = Math.Sin(Math.PI * Ramp(t, .55, .94));
            double k = (178 + 18 * punch - 46 * slide) / 64;
            markPose.Matrix = Pose(cx - 32 * k, cy - 32 * k, k);
            double frame = Ease(t, .68, .94);
            for (int i = 0; i < 3; i++) mark.Children[i].Opacity = frame;
            var u = Matrix.Identity;
            double letterScale = 1.45 - .45 * frame;
            u.ScaleAt(letterScale, letterScale, 32, 33.5);
            letterPose.Matrix = u;
            double start = cx + 28 * k;
            titleClip.Rect = new Rect(start + 6, -180, wordWidth + 40, 360);
            textPose.Matrix = Pose(start + 6 + 18 * slide - wordWidth * (1 - slide), cy);
            title.Children[0].Opacity = 1 - flight;
            title.Clip = flight > 0 ? null : titleClip;
            if (flight > 0)
            {
                markPose.Matrix = Land(headerMark, markPose.Matrix, flight, 32);
                textPose.Matrix = Land(headerWord, textPose.Matrix, flight);
            }
            double reveal = Ramp(t, 1.26, 1.7) * 1.14;
            subtitleInk.StartPoint = new Point(reveal - .14, 0);
            subtitleInk.EndPoint = new Point(reveal, 0);
            for (int i = 0; i < chips.Length; i++)
            {
                var (node, transform, x, y, size) = chips[i];
                double age = Ramp(t, BreakTime + .007 * (i % 6), 1.02 + .065 * (i % 5));
                node.Opacity = age <= 0 ? 0 : 1 - Ease(age, .42, 1);
                if (age <= 0 || age >= 1) continue;
                double travel = 1 - Math.Pow(1 - age, 2);
                transform.Matrix = Pose(x * travel, (i % 7 - 3) * 18 + y * travel + 162 * age * age, size * (1 - .65 * age), x * age);
            }
        }
    }
}
