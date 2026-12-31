sealed class MapView
{
    public const int Width = 840, Height = 624;
    public double X, Z, Yaw = -.48, Pitch = .63, Zoom = 1;
    public bool Three, Cut, ShowBiomes;
    public int Slice;
    public double Scale;
    public readonly WriteableBitmap Image = new(Width, Height, 96, 96, PixelFormats.Bgr32, null);
    readonly int[] pixels = new int[Width * Height], indices = new int[Width * Height];
    readonly float[] depth = new float[Width * Height];
    public int Pick(int x, int y) => x < 0 || y < 0 || x >= Width || y >= Height ? -1 : indices[y * Width + x];
    public void Reset(Landscape m) { X = m.W / 2; Z = m.L / 2; Zoom = 1; Yaw = -.48; Pitch = .63; }
    static int Light(int rgb, double amount)
    {
        int C(int v) => Math.Clamp((int)(v * amount), 0, 255);
        return C((rgb >> 16) & 255) << 16 | C((rgb >> 8) & 255) << 8 | C(rgb & 255);
    }
    static int Mix(int a, int b, double t)
    {
        int F(int shift) => (int)(((a >> shift) & 255) * (1 - t) + ((b >> shift) & 255) * t);
        return F(16) << 16 | F(8) << 8 | F(0);
    }
    static int BlockColor(string s)
    {
        if (s.Contains("leaves")) return s.Contains("cherry") ? 0xf9a8b7 : s.Contains("spruce") ? 0x21584a : s.Contains("birch") ? 0x91bc47 : 0x397d38;
        if (s.Contains("stone") || s.Contains("andesite")) return 0x999995;
        if (s.Contains("water")) return 0x318bd5;
        if (s.Contains("lantern")) return 0xffc954;
        if (s.Contains("poppy") || s.Contains("red_")) return 0xcb4835;
        if (s.Contains("hay")) return 0xe9b141;
        if (s.Contains("white") || s.Contains("birch")) return 0xfff6df;
        return s.Contains("planks") ? 0xab7247 : 0x69402c;
    }
    public static ImageSource Miniature(MapPiece piece, int rotation)
    {
        const int W = 256, H = 106;
        int[] rgb = new int[W * H]; Array.Fill(rgb, 0x162321);
        double size = Math.Min((W - 14) / (.87 * (piece.Width + piece.Length)), (H - 14) / (.43 * (piece.Width + piece.Length) + piece.Height));
        int[] palette = piece.Palette[rotation].Select(p => BlockColor((string)p["Name"])).ToArray();
        var ordered = piece.Blocks.Select(b =>
        {
            var (x, z) = MapPiece.Turn(b.X, b.Z, rotation);
            return (x, z, y: b.Y, c: palette[b.Id]);
        }).OrderBy(b => b.x + b.z + b.y);
        void Plot(int i, int j, int c) { if ((uint)i < W && (uint)j < H) rgb[j * W + i] = c; }
        foreach (var b in ordered)
        {
            int x = W / 2 + (int)((b.x - b.z) * size * .87);
            int y = H / 2 + (int)(((b.x + b.z) * .43 + piece.Height * .5 - b.y - 1) * size);
            int radius = (int)Math.Ceiling(size * .87);
            int side = Light(b.c, .67), front = Light(b.c, .88), top = Light(b.c, 1.14);
            for (int i = -radius; i <= radius; i++)
            {
                int edge = (radius - Math.Abs(i)) / 2;
                for (int j = -edge; j <= edge; j++) Plot(x + i, y + j, top);
                for (int j = 1; j <= size + .5; j++) Plot(x + i, y + edge + j, i > 0 ? side : front);
            }
        }
        var result = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgr32, null, rgb, W * 4); result.Freeze(); return result;
    }
    public void Draw(Landscape m)
    {
        Scale = Math.Min((Width - 42.0) / m.W, (Height - 42.0) / m.L) * Zoom * (Three ? .92 : 1);
        double cs = Three ? Math.Cos(Yaw) : 1, sn = Three ? Math.Sin(Yaw) : 0, sin = Three ? Math.Sin(Pitch) : 1, cos = Three ? Math.Cos(Pitch) : 0;
        double alt = Scale * cos;
        int eye = Math.Max(m.Sea, m.At((int)X, (int)Z));
        if (Cut) eye = Math.Min(eye, Slice);
        int Ground(int x, int z)
        {
            int h = m.At(x, z);
            return Cut ? Math.Min(Slice, Math.Max(m.Sea, h)) : Math.Max(m.Sea, h);
        }
        int ColorAt(int x, int z)
        {
            int h = m.At(x, z), d = h - m.Sea;
            int clr = d <= 0 ? Mix(0x43cacc, 0x174677, Math.Clamp(-d / 17.0, 0, 1)) : d <= 2 && !m.Superflat ? 0xe8d89c : d > 63 ? 0xeeeef1 : d > 43 ? 0x979e87 : d > 22 ? 0x56904e : d > 11 ? 0x73ac56 : 0x97be5f;
            int dx = m.At(x + 1, z) - m.At(x - 1, z), dz = m.At(x, z + 1) - m.At(x, z - 1);
            int cover = m.CoverAt(x, z);
            if (cover != 0) clr = Mix(clr, cover switch { 1 => 0xf9d688, 2 => 0xeff8ff, _ => 0x858890 }, d > 0 ? 1 : .35);
            var zone = m.BiomeAt(x, z);
            if (ShowBiomes || (zone != 0 && cover == 0)) clr = Mix(clr, WorldBiome.All[zone].Color, ShowBiomes ? .88 : .32);
            if (Cut && h > Slice) clr = 0x93867a;
            double f = 1 + (Landscape.Hash(x, z, 77) % 13 - 6.0) * .009;
            if (d > 0 && (!Cut || h <= Slice)) f += Math.Clamp((dx + dz) * .071, -.37, .26);
            if (!Three && d > 0 && h % 10 == 0 && (dx != 0 || dz != 0)) f *= .88;
            return Light(clr, f);
        }
        Array.Fill(depth, float.MaxValue); Array.Fill(indices, -1);
        for (int y = 0; y < Height; y++) Array.Fill(pixels, Three ? Mix(0x465f72, 0x172b32, (double)y / Height) : 0x142125, y * Width, Width);
        if (!Three)
        {
            for (int y = 0; y < Height; y++)
            {
                int z = (int)Math.Floor(Z + (y - Height / 2) / Scale); if (z < 0 || z >= m.L) continue;
                for (int i = 0; i < Width; i++)
                {
                    int x = (int)Math.Floor(X + (i - Width / 2) / Scale); if (x < 0 || x >= m.W) continue;
                    int idx = y * Width + i; indices[idx] = z * m.W + x; pixels[idx] = ColorAt(x, z);
                }
            }
        }
        else
        {
            // Orthographic height field. Traverse each ray from the near edge to the horizon.
            double dist = Math.Min(Math.Sqrt((double)m.W * m.W + (double)m.L * m.L), Height / Scale / sin + 500);
            double step = Math.Clamp(.86 / Scale, .45, 10);
            Parallel.For(0, Width, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
            {
                double u = (i - Width / 2) / Scale;
                int bottom = Height;
                for (double v = dist; v >= -dist && bottom > 0; v -= step)
                {
                    int x = (int)Math.Floor(X + u * cs + v * sn), z = (int)Math.Floor(Z - u * sn + v * cs);
                    if (!m.Inside(x, z)) continue;
                    int h = Ground(x, z);
                    int top = Math.Max(0, (int)(Height * .5 + v * Scale * sin - (h - eye) * alt));
                    if (top >= bottom) continue;
                    int clr = ColorAt(x, z);
                    if (bottom == Height && top < Height - 1) bottom = Math.Min(Height, top + Math.Max(7, (int)(20 * alt)));
                    for (int y = top; y < bottom; y++)
                    {
                        int idx = y * Width + i;
                        int color = y > top + Scale + 1 ? (h <= m.Sea ? 0x204763 : 0x685340) : clr;
                        pixels[idx] = color; indices[idx] = z * m.W + x; depth[idx] = (float)-v;
                    }
                    bottom = top;
                }
            });
        }
        void Voxel(double x, double y, double z, int c, int size, int id)
        {
            double v = (x - X) * sn + (z - Z) * cs;
            int sx = (int)(Width * .5 + ((x - X) * cs - (z - Z) * sn) * Scale), sy = (int)(Height * .5 + v * Scale * sin - (y - eye) * alt);
            int startX = sx - size / 2, startY = sy - size / 2;
            for (int j = Math.Max(0, startY); j < Math.Min(Height, startY + size); j++)
                for (int k = Math.Max(0, startX); k < Math.Min(Width, startX + size); k++)
                {
                    int idx = j * Width + k; if (-v > depth[idx] + .55) continue;
                    depth[idx] = (float)-v; indices[idx] = id;
                    pixels[idx] = size >= 4 && j >= startY + size * .7 ? Light(c, .72) : c;
                }
        }
        if (Cut)
        {
            foreach (var tunnel in m.Caves)
            {
                int dy = tunnel.Y - Slice; int r2 = tunnel.Radius * tunnel.Radius - dy * dy;
                if (r2 < 0) continue;
                for (int z = Math.Max(0, tunnel.Z - tunnel.Radius); z <= Math.Min(m.L - 1, tunnel.Z + tunnel.Radius); z++)
                    for (int x = Math.Max(0, tunnel.X - tunnel.Radius); x <= Math.Min(m.W - 1, tunnel.X + tunnel.Radius); x++)
                        if (tunnel.Depth(x, z) >= Math.Abs(dy) && m.At(x, z) >= Slice)
                            Voxel(x + .5, Slice + .1, z + .5, 0x251f29, Math.Max(1, (int)Math.Ceiling(Scale * 1.35)), z * m.W + x);
            }
        }
        var colors = new Dictionary<int, int[]>();
        foreach (var item in m.Items)
        {
            var p = m.Pieces[item.Piece]; int y = m.At(item.X, item.Z);
            if (Cut && y >= Slice) continue;
            double distance = Math.Max(Math.Abs(item.X - X), Math.Abs(item.Z - Z));
            if (distance > Width / Scale / sin + p.Span + p.Height) continue;
            if (!colors.TryGetValue(item.Piece, out var palette)) colors[item.Piece] = palette = p.Palette[0].Select(t => BlockColor((string)t["Name"])).ToArray();
            int id = item.Z * m.W + item.X;
            if (p.Span * Scale < 6 && p.Blocks.Length > 8)
            {
                Voxel(item.X + .5, y + p.Height, item.Z + .5, p.Category.StartsWith("Деревья") ? 0x255338 : 0xe9b263, Math.Max(2, (int)(p.Span * Scale)), id); continue;
            }
            foreach (var b in p.Blocks)
            {
                if (Cut && y + b.Y + 1 > Slice) continue;
                var (dx, dz) = MapPiece.Turn(b.X, b.Z, item.Rot);
                int x = item.X + dx, z = item.Z + dz;
                if (!m.Inside(x, z)) continue;
                int c = Light(palette[b.Id], .84 + .25 * b.Y / p.Height + (Landscape.Hash(x, z, b.Y) % 9) * .009);
                Voxel(x + .5, y + b.Y + 1, z + .5, c, Math.Max(1, (int)Math.Ceiling(Scale * (Three ? 1.35 : 1))), z * m.W + x);
            }
        }
        Image.WritePixels(new Int32Rect(0, 0, Width, Height), pixels, Width * 4, 0);
    }
}
