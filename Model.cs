using System.Numerics;
sealed partial class ModelView(int N = 448)
{
    record Face(bool Slim, bool Outer, int Part, float[][] Corners);
    static readonly Face[] faces = JsonSerializer.Deserialize<Face[]>(Application.GetResourceStream(new Uri("mesh.json", UriKind.Relative)).Stream)!;
    public double Yaw = .48, Pitch = .19, Zoom = 1, PanX, PanY;
    public bool Outer, Grid = true;
    public bool EditOuter { get => Outer; set => Outer = value; }
    public int Hidden;
    public bool Visible(int index) => Part >= 0 ? Part == index : (Hidden & (1 << index)) == 0;
    public bool[] MaskForOuter(bool slim) { var old = Outer; Outer = true; var mask = Mask(slim); Outer = old; return mask; }
    public bool[] Mask(bool slim)
    {
        bool[] map = new bool[4096];
        foreach (var f in faces.Where(f => f.Slim == slim && f.Outer == Outer && Visible(f.Part)))
        {
            var a = f.Corners[0]; var c = f.Corners[2];
            for (int y = (int)a[4]; y < c[4]; y++) for (int x = (int)a[3]; x < c[3]; x++) map[y * 64 + x] = true;
        }
        return map;
    }
    public int Part = -1;
    readonly float[] depth = new float[N * N], shell = new float[N * N];
    readonly int[] pixels = new int[N * N], basePixels = new int[N * N], hits = new int[N * N], over = new int[N * N];
    readonly WriteableBitmap image = new(N, N, 96, 96, PixelFormats.Bgra32, null);
    public int Hit(Point p) => p.X < 0 || p.Y < 0 || p.X >= N || p.Y >= N ? -1 : (EditOuter && Outer ? over : hits)[(int)p.X + N * (int)p.Y];
    public readonly record struct Pose(float Look, float Nod, float Left, float Right, float Twist, float Orbit)
    {
        public Matrix4x4 Joint(int part, bool slim)
        {
            if (part is 4 or 5) return Matrix4x4.Identity;
            var turn = Matrix4x4.CreateRotationZ(Twist);
            if (part == 0)
            {
                var neck = new Vector3(0, 0, 24);
                return Matrix4x4.CreateRotationX(Nod, neck) * Matrix4x4.CreateRotationZ(Look) * turn;
            }
            if (part is not (2 or 3)) return turn;
            int side = part == 2 ? -1 : 1;
            float lift = side < 0 ? Left : Right;
            var shoulder = new Vector3(side * (slim ? 5.5f : 6f), 0, 22);
            return Matrix4x4.CreateRotationX(-lift, shoulder) *
                Matrix4x4.CreateRotationY(-side * lift * .12f, shoulder) *
                Matrix4x4.CreateRotationZ(-side * .2f * lift, shoulder) * turn;
        }
    }
    public BitmapSource Render(byte[] tex, bool slim, Pose pose = default)
    {
        Array.Fill(depth, float.NegativeInfinity); Array.Fill(shell, float.NegativeInfinity);
        Array.Fill(hits, -1); Array.Fill(over, -1); Array.Clear(pixels);
        double angle = Yaw + pose.Orbit;
        float cs = (float)Math.Cos(angle), sn = (float)Math.Sin(angle), ct = (float)Math.Cos(Pitch), st = (float)Math.Sin(Pitch);
        float scale = (float)Zoom * (Part < 0 ? 12 : Part == 0 ? 36 : 28) * N / 448f;
        bool moving = pose != default;
        Span<Matrix4x4> joints = stackalloc Matrix4x4[6];
        if (moving) for (int j = 0; j < 6; j++) joints[j] = pose.Joint(j, slim);
        var transform = Matrix4x4.Identity;
        Vector3 Project(float[] p)
        {
            Vector3 point = new(p[0], p[1], p[2]);
            if (moving) point = Vector3.Transform(point, transform);
            float x = point.X - (Part switch { 2 => slim ? -5.5f : -6, 3 => slim ? 5.5f : 6, 4 => -2, 5 => 2, _ => 0 });
            float z = point.Z - (Part switch { 0 => 28, 1 or 2 or 3 => 18, 4 or 5 => 6, _ => 16 });
            float t = sn * x - cs * point.Y;
            return new(N * .5f + (float)PanX + scale * (x * cs + sn * point.Y), N * .5f + (float)PanY + scale * (t * st - z * ct), t * ct + z * st);
        }
        for (int pass = 0; pass < (Outer ? 2 : 1); pass++)
        {
            bool outer = pass == 1;
            if (outer) Array.Copy(pixels, basePixels, pixels.Length);
            var zbuf = outer ? shell : depth; var ids = outer ? over : hits;
            foreach (var face in faces)
            {
                if (face.Slim != slim || face.Outer != outer || !Visible(face.Part)) continue;
                if (moving) transform = joints[face.Part];
                var c = face.Corners;
                var a = Project(c[0]); var b = Project(c[1]) - a; var d = Project(c[3]) - a;
                float det = b.X * d.Y - b.Y * d.X; if (det < .001) continue;
                var lo = a + Vector3.Min(b, Vector3.Zero) + Vector3.Min(d, Vector3.Zero);
                var hi = a + Vector3.Max(b, Vector3.Zero) + Vector3.Max(d, Vector3.Zero);
                int w = (int)(c[1][3] - c[0][3]), h = (int)(c[3][4] - c[0][4]);
                float shade = face.Corners[0][2] == face.Corners[2][2] ? (d.Y > 0 ? 1.12f : .67f) : b.Z == 0 ? 1f : .82f;
                if (c[0][0] == c[1][0]) shade = .8f; else if (c[0][2] != c[2][2]) shade = 1;
                float gx = .6f * w * MathF.Sqrt(d.X * d.X + d.Y * d.Y) / det, gy = .6f * h * MathF.Sqrt(b.X * b.X + b.Y * b.Y) / det;
                for (int y = Math.Max(0, (int)lo.Y); y < Math.Min(N, hi.Y + 1); y++)
                    for (int x = Math.Max(0, (int)lo.X); x < Math.Min(N, hi.X + 1); x++)
                    {
                        float dx = x + .5f - a.X, dy = y + .5f - a.Y;
                        float u = (dx * d.Y - dy * d.X) / det, v = (dy * b.X - dx * b.Y) / det;
                        if (u < 0 || u >= 1 || v < 0 || v >= 1) continue;
                        float z = a.Z + u * b.Z + v * d.Z; int k = x + y * N;
                        if (z <= zbuf[k] || outer && z < depth[k]) continue;
                        float tx = u * w, ty = v * h; int id = (int)c[0][3] + (int)tx + 64 * ((int)c[0][4] + (int)ty);
                        ids[k] = id; zbuf[k] = z;
                        int i = id * 4, alpha = tex[i + 3];
                        bool line = Grid && (outer == EditOuter) && (Math.Abs(tx - MathF.Round(tx)) < gx || Math.Abs(ty - MathF.Round(ty)) < gy);
                        if (outer) pixels[k] = basePixels[k]; if (outer && alpha == 0 && !line) continue;
                        float light = shade * (line ? .79f : 1);
                        int rgb = 0;
                        for (int j = 0; j < 3; j++)
                        {
                            int value = outer && alpha == 0 ? 175 : tex[i + j];
                            if (!outer && alpha < 255) value = (value * alpha + (((id % 64 + id / 64) % 2 == 0 ? 101 : 130) * (255 - alpha)) + 127) / 255;
                            rgb |= Math.Min(255, (int)(value * light)) << (8 * j);
                        }
                        if (!outer) pixels[k] = unchecked((int)0xff000000) | rgb;
                        else
                        {
                            int opacity = alpha == 0 ? 60 : alpha;
                            if (opacity == 255 || pixels[k] == 0) pixels[k] = (opacity << 24) | rgb;
                            else
                            {
                                int mix = 0;
                                for (int j = 0; j < 24; j += 8) mix |= ((((rgb >> j) & 255) * opacity + ((pixels[k] >> j) & 255) * (255 - opacity)) / 255) << j;
                                pixels[k] = unchecked((int)0xff000000) | mix;
                            }
                        }
                    }
            }
        }
        image.WritePixels(new Int32Rect(0, 0, N, N), pixels, N * 4, 0); return image;
    }
}
