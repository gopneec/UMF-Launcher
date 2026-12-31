using Tag = System.Collections.Generic.Dictionary<string, object>;
using System.Runtime.InteropServices;
record struct Placement(int X, int Z, int Piece, int Rot);
record struct Tunnel(int X, int Y, int Z, int Radius, BrushProfile? Profile = null)
{
    public int Depth(int x, int z)
    {
        if (Profile is { } b)
        {
            var weight = b.At(x - X, z - Z, Radius);
            return weight <= 0 ? -1 : (int)Math.Round(weight * Radius);
        }
        int r = Radius * Radius - (x - X) * (x - X) - (z - Z) * (z - Z);
        return r < 0 ? -1 : (int)Math.Sqrt(r);
    }
}
enum MapTool { Raise, Lower, Level, River, Lake, Sea, Crater, Cave, Single, Pattern, Remove, Biome, Smooth, Sand, Snow, Stone, Natural }
sealed class Landscape
{
    public readonly int W, L, Seed, Sea;
    public short[] Heights;
    public byte[] Biomes;
    byte[]? cover;
    public int CoverAt(int x, int z)
    {
        if (cover == null) return 0;
        int k = z * W + x;
        return (cover[k / 4] >> (k % 4 * 2)) & 3;
    }
    void SetCover(int x, int z, int value)
    {
        if (CoverAt(x, z) == value) return;
        cover ??= new byte[Limit / 4];
        int k = z * W + x, shift = (k % 4) * 2;
        if (stroke != null)
        {
            int left = x / Tile * Tile, top = z / Tile * Tile, key = (top * W + left) / 4;
            if (!stroke.Covers.ContainsKey(key))
            {
                var patch = new byte[Tile * Tile / 4];
                for (int j = 0; j < Tile && top + j < L; j++) Array.Copy(cover, key + j * W / 4, patch, j * Tile / 4, Math.Min(Tile, W - left) / 4);
                stroke.Covers[key] = patch;
            }
        }
        cover[k / 4] = (byte)((cover[k / 4] & ~(3 << shift)) | (value << shift));
    }
    public byte BiomeAt(int x, int z) => Biomes[(z / 4) * (W / 4) + x / 4];
    public List<MapPiece> Pieces;
    public List<Placement> Items = new();
    public List<Tunnel> Caves = new();
    public string Name = "Зелёный берег";
    public int At(int x, int z) => Heights[Math.Clamp(z, 0, L - 1) * W + Math.Clamp(x, 0, W - 1)];
    public bool Inside(int x, int z) => x >= 0 && z >= 0 && x < W && z < L;
    public bool Superflat => Sea == -62;
    public int Limit => W * L;
    public Landscape(int w, int l, int seed, int sea, List<MapPiece> pieces)
    {
        if (w is < 64 or > 4096 || l is < 64 or > 4096 || w % 16 != 0 || l % 16 != 0 || (sea != -62 && sea is < 0 or > 180)) throw new InvalidDataException("Стороны от 64 до 4096 с шагом 16. Уровень воды 0–180.");
        W = w; L = l; Seed = seed; Sea = sea; Heights = new short[w * l]; Pieces = pieces; Biomes = new byte[w * l / 16];
    }
    public static uint Hash(int x, int z, int seed)
    {
        unchecked
        {
            uint a = (uint)x * 0x7feb352d + (uint)z * 0x846ca68b + (uint)seed * 0x9e3779b9;
            a = (a ^ (a >> 16)) * 0x7feb352d; a = (a ^ (a >> 15)) * 0x846ca68b; return a ^ (a >> 16);
        }
    }
    internal double Noise(double x, double z)
    {
        int i = (int)Math.Floor(x), k = (int)Math.Floor(z);
        double h = x - i, v = z - k; h = h * h * (3 - 2 * h); v = v * v * (3 - 2 * v);
        double F(int a, int b) => Hash(a, b, Seed) / 2147483648.0 - 1;
        return (F(i, k) * (1 - h) + F(i + 1, k) * h) * (1 - v) + (F(i, k + 1) * (1 - h) + F(i + 1, k + 1) * h) * v;
    }
    public void Generate(int style = 0)
    {
        double scale = Math.Max(96, Math.Min(1024, Math.Min(W, L)));
        Parallel.For(0, L, new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 6) }, z =>
        {
            double b = z * 1.0 / L - .5;
            for (int x = 0; x < W; x++)
            {
                if (style == 2 || Superflat) { Heights[z * W + x] = (short)(Superflat ? -61 : Sea + 6); continue; }
                double a = x * 1.0 / W - .5, u = x / scale, v = z / scale;
                double n = Noise(u * 4 + 8, v * 4 + 5) * .57 + Noise(u * 9, v * 9) * .26 + Noise(u * 19, v * 19) * .12 + Noise(u * 44, v * 44) * .05;
                double dist = Math.Sqrt(a * a + b * b), baseH = style == 1 ? .27 + n * .66 : .66 - dist * 1.65 + n * .47;
                double channel = Math.Abs(a + .12 * Math.Sin(v * 8) + .055 * Noise(u * 7, v * 7) - .05);
                double h = Sea + baseH * Math.Min(115, scale * .21) + Math.Max(0, n) * 18;
                if (channel < .085 && style == 0) h = Math.Min(h, Sea - 4 + Math.Max(0, channel - .012) * scale * 1.2);
                Heights[z * W + x] = (short)Math.Clamp((int)Math.Round(h), -50, 275);
            }
        });
        if (style != 2 && !Superflat)
        {
            var rng = new Random(Seed);
            for (int i = 0; i < Math.Min(26, 1 + Limit / 170000); i++)
            {
                double x = rng.Next(W), z = rng.Next(L), angle = rng.NextDouble() * 6;
                for (int j = 0; j < 52; j++)
                {
                    int y = Sea - 22 + (int)(9 * Math.Sin(j * .13 + i));
                    if (Inside((int)x, (int)z)) Caves.Add(new((int)x, y, (int)z, 4 + rng.Next(3)));
                    angle += rng.NextDouble() * .6 - .3; x += Math.Cos(angle) * 4; z += Math.Sin(angle) * 4;
                }
            }
        }
        Reindex();
    }
    // Snapshot only the tiles touched by the current stroke.
    sealed class Stroke
    {
        public Dictionary<int, short[]> Tiles = new();
        public Placement[]? Placed;
        public Tunnel[]? Dug;
        public byte[]? Zones;
        public Dictionary<int, byte[]> Covers = new();
        public int Cost => Covers.Count * 256 + Tiles.Count * 2048 + (Zones?.Length ?? 0) + 16 * (Placed?.Length ?? 0) + 28 * (Dug?.Length ?? 0);
    }
    readonly List<Stroke> history = new();
    Stroke? stroke;
    const int Tile = 32;
    void Touch(int x, int z)
    {
        if (stroke == null) return;
        int left = x / Tile * Tile, top = z / Tile * Tile, key = top * W + left;
        if (stroke.Tiles.ContainsKey(key)) return;
        var tile = new short[Tile * Tile];
        for (int i = 0; i < Tile && top + i < L; i++) Array.Copy(Heights, key + i * W, tile, i * Tile, Math.Min(Tile, W - left));
        stroke.Tiles[key] = tile;
    }
    public void Begin() { End(); stroke = new(); }
    public void End()
    {
        if (stroke != null && stroke.Cost != 0)
        {
            history.Add(stroke);
            while (history.Count > 1 && (history.Count > 30 || history.Sum(s => s.Cost) > 48 * 1024 * 1024)) history.RemoveAt(0);
        }
        stroke = null;
    }
    public bool Undo()
    {
        End(); if (history.Count == 0) return false; var s = history[^1]; history.RemoveAt(history.Count - 1);
        foreach (var (key, tile) in s.Tiles) for (int i = 0; i < Tile && key / W + i < L; i++) Array.Copy(tile, i * Tile, Heights, key + i * W, Math.Min(Tile, W - key % W));
        foreach (var (key, patch) in s.Covers)
            for (int j = 0; j < Tile && key * 4 / W + j < L; j++) Array.Copy(patch, j * Tile / 4, cover!, key + j * W / 4, Math.Min(Tile, W - key * 4 % W) / 4);
        if (s.Zones != null) Biomes = s.Zones;
        if (s.Placed != null) Items = s.Placed.ToList(); if (s.Dug != null) Caves = s.Dug.ToList();
        Reindex(); return true;
    }
    readonly Dictionary<int, List<Placement>> cells = new();
    int totalBlocks;
    public void Reindex() { cells.Clear(); totalBlocks = 0; foreach (var m in Items) Index(m); }
    void Index(Placement m)
    {
        var p = Pieces[m.Piece]; totalBlocks += p.Blocks.Length;
        int reach = (p.Span + 1) / 2;
        for (int z = Math.Max(0, m.Z - reach) / 16; z <= Math.Min(L - 1, m.Z + reach) / 16; z++)
            for (int x = Math.Max(0, m.X - reach) / 16; x <= Math.Min(W - 1, m.X + reach) / 16; x++)
            {
                int k = z * 256 + x;
                if (!cells.TryGetValue(k, out var list)) cells.Add(k, list = new()); list.Add(m);
            }
    }
    public IEnumerable<Placement> ChunkItems(int x, int z) => cells.TryGetValue(z * 256 + x, out var list) ? list : Array.Empty<Placement>();
    public string? Place(int x, int z, int piece, int rot, bool pattern, bool flatten)
    {
        var p = Pieces[piece]; int r = p.Span / 2, y = At(x, z);
        if (!Inside(x - r, z - r) || !Inside(x + r, z + r)) return "У края карты недостаточно места";
        if (y <= Sea || y + p.Height > 319) return "Выберите сушу ниже предела высоты";
        if (Items.Count >= 120000 || totalBlocks + p.Blocks.Length > 20000000) return "Лимит построек достигнут";
        int reach = pattern ? Math.Max(2, r) : 0;
        for (int cz = Math.Max(0, z - reach) / 16; cz <= (z + reach) / 16; cz++)
            for (int cx = Math.Max(0, x - reach) / 16; cx <= (x + reach) / 16; cx++)
                foreach (var item in ChunkItems(cx, cz))
                {
                    int dx = x - item.X, dz = z - item.Z, space = pattern ? Math.Max(2, (p.Span + Pieces[item.Piece].Span) / 3) : 1;
                    if (dx * dx + dz * dz < space * space) return "Место уже занято";
                }
        if (stroke != null) stroke.Placed ??= Items.ToArray();
        if (flatten && !pattern)
        {
            int rx = (rot % 2 == 0 ? p.Width : p.Length) / 2, rz = (rot % 2 == 0 ? p.Length : p.Width) / 2;
            for (int j = z - rz; j <= z + rz; j++) for (int i = x - rx; i <= x + rx; i++)
                {
                    Touch(i, j); Heights[j * W + i] = (short)y;
                }
        }
        var m = new Placement(x, z, piece, rot); Items.Add(m); Index(m); return null;
    }
    public string? Paint(MapTool tool, int x, int z, int radius, int power, int target, int piece, int rot, int density, bool flatten, BrushProfile? profile = null, byte biome = 0, ForestPattern? forest = null)
    {
        if (!Inside(x, z)) return null;
        var brush = profile ?? new BrushProfile(0, 100);
        if (tool is MapTool.Sand or MapTool.Snow or MapTool.Stone or MapTool.Natural)
        {
            int value = tool == MapTool.Sand ? 1 : tool == MapTool.Snow ? 2 : tool == MapTool.Stone ? 3 : 0;
            for (int j = Math.Max(0, z - radius); j <= Math.Min(L - 1, z + radius); j++)
                for (int i = Math.Max(0, x - radius); i <= Math.Min(W - 1, x + radius); i++)
                {
                    if (Hash(i, j, Seed) / 4294967296.0 < brush.At(i - x, j - z, radius)) SetCover(i, j, value);
                }
            return null;
        }
        if (tool == MapTool.Biome)
        {
            if (biome >= WorldBiome.All.Length) throw new ArgumentOutOfRangeException(nameof(biome));
            for (int j = Math.Max(0, z - radius) / 4; j <= Math.Min(L - 1, z + radius) / 4; j++)
                for (int i = Math.Max(0, x - radius) / 4; i <= Math.Min(W - 1, x + radius) / 4; i++)
                {
                    double w = brush.At(i * 4 + 1.5 - x, j * 4 + 1.5 - z, radius);
                    if ((i != x / 4 || j != z / 4) && Hash(i, j, Seed) / 4294967296.0 >= w) continue;
                    int index = j * (W / 4) + i;
                    if (Biomes[index] == biome) continue;
                    if (stroke != null) stroke.Zones ??= (byte[])Biomes.Clone();
                    Biomes[index] = biome;
                }
            return null;
        }
        if (tool == MapTool.Single) return Place(x, z, piece, rot, false, flatten);
        if (tool == MapTool.Pattern)
        {
            int gap = forest?.Gap ?? Math.Max(3, Pieces[piece].Span + 1);
            for (int j = Math.Max(0, z - radius - gap) / gap; j <= (z + radius) / gap; j++)
                for (int i = Math.Max(0, x - radius - gap) / gap; i <= (x + radius) / gap; i++)
                {
                    uint hash = Hash(i, j, Seed);
                    int px = i * gap + (int)((hash >> 8) % (uint)gap), pz = j * gap + (int)((hash >> 19) % (uint)gap);
                    if (hash % 100 >= density * brush.At(px - x, pz - z, radius)) continue;
                    int chosen = forest?.Pick(i, j, Seed) ?? piece;
                    var error = Place(px, pz, chosen, (int)(Hash(i, j, Seed ^ 0x69741) & 3), true, false);
                    if (error == "Лимит построек достигнут") return error;
                }
            return null;
        }
        if (tool == MapTool.Cave)
        {
            if (Caves.Count >= 30000) return "Лимит пещер достигнут";
            if (stroke != null) stroke.Dug ??= Caves.ToArray();
            Caves.Add(new(x, target, z, Math.Min(radius, 64), profile)); return null;
        }
        if (tool == MapTool.Remove)
        {
            if (stroke != null) { stroke.Placed ??= Items.ToArray(); stroke.Dug ??= Caves.ToArray(); }
            if (Items.RemoveAll(m => Hash(m.X, m.Z, Seed) / 4294967296.0 < brush.At(x - m.X, z - m.Z, radius)) > 0) Reindex();
            Caves.RemoveAll(m => Hash(m.X, m.Z, Seed) / 4294967296.0 < brush.At(x - m.X, z - m.Z, radius));
            return null;
        }
        for (int j = Math.Max(0, z - radius); j <= Math.Min(L - 1, z + radius); j++)
            for (int i = Math.Max(0, x - radius); i <= Math.Min(W - 1, x + radius); i++)
            {
                double d = brush.Distance(i - x, j - z) / radius;
                double f = brush.Weight(d); if (f <= 0) continue;
                int k = j * W + i;
                double h = Original(i, j);
                double delta = tool switch
                {
                    MapTool.Raise => power,
                    MapTool.Lower => -power,
                    MapTool.Level => target - h,
                    MapTool.Smooth => (Average(i, j) - h) * Math.Clamp(power, 1, 100) / 100.0,
                    MapTool.Crater => power * (d < .76 ? -3 * (1 - d * d / .58) : .85 * Math.Sin((d - .76) * 13)),
                    MapTool.River => Math.Min(0, Sea - 1 - power - h),
                    MapTool.Lake => Math.Min(0, Sea - 1 - 2 * power - h),
                    MapTool.Sea => Math.Min(0, Sea - 3 - 4 * power - h),
                    _ => 0
                };
                var next = (short)Math.Clamp((int)Math.Round(h + delta * (tool == MapTool.Crater ? brush.Weight(d * .65) : f)), -63, 315);
                if (Math.Abs(next - h) <= Math.Abs(Heights[k] - h)) continue;
                Touch(i, j); Heights[k] = next;
            }
        return null;
    }
    int Original(int x, int z)
    {
        x = Math.Clamp(x, 0, W - 1); z = Math.Clamp(z, 0, L - 1);
        if (stroke != null && stroke.Tiles.TryGetValue((z - z % Tile) * W + x - x % Tile, out var tile)) return tile[(z % Tile) * Tile + x % Tile];
        return Heights[z * W + x];
    }
    double Average(int x, int z)
    {
        // Separable binomial kernel, sampled before the stroke to avoid directional smearing.
        ReadOnlySpan<int> weights = [1, 4, 6, 4, 1];
        int sum = 0;
        for (int j = -2; j <= 2; j++)
        {
            int row = 0;
            for (int i = -2; i <= 2; i++) row += Original(x + i, z + j) * weights[i + 2];
            sum += row * weights[j + 2];
        }
        return sum / 256.0;
    }
    public byte[] Save()
    {
        var ids = Items.Select(m => m.Piece).Distinct().ToList();
        var palette = ids.Select(i => new Tag { ["name"] = Pieces[i].Name, ["category"] = Pieces[i].Category, ["file"] = Pieces[i].File }).ToList();
        if (palette.Sum(p => ((byte[])p["file"]).LongLength) > 24 * 1024 * 1024) throw new InvalidDataException("Суммарный размер схем в проекте превышает 24 МБ");
        return MapNBT.Zip(new()
        {
            ["format"] = 1,
            ["name"] = Name,
            ["w"] = W,
            ["l"] = L,
            ["seed"] = Seed,
            ["sea"] = Sea,
            ["biomes"] = Biomes,
            ["cover"] = cover ?? Array.Empty<byte>(),
            ["profiles"] = Caves.SelectMany(c => new byte[] { (byte)(c.Profile?.Shape ?? 255), (byte)(c.Profile?.Hardness ?? 0) }).ToArray(),
            ["heights"] = MemoryMarshal.AsBytes(Heights.AsSpan()).ToArray(),
            ["schemes"] = palette,
            ["items"] = Items.SelectMany(m => new[] { m.X, m.Z, ids.IndexOf(m.Piece), m.Rot }).ToArray(),
            ["caves"] = Caves.SelectMany(m => new[] { m.X, m.Y, m.Z, m.Radius }).ToArray()
        });
    }
    public static Landscape Load(byte[] file, List<MapPiece> library)
    {
        var t = MapNBT.ReadZip(file);
        if ((int)t["format"] != 1) throw new InvalidDataException();
        var map = new Landscape((int)t["w"], (int)t["l"], (int)t["seed"], (int)t["sea"], new(library)) { Name = (string)t["name"] };
        if (t.TryGetValue("cover", out var cData) && cData is byte[] { Length: > 0 } packed)
        {
            if (packed.Length != map.Limit / 4) throw new InvalidDataException("Покрытие карты повреждено");
            map.cover = packed;
        }
        if (t.TryGetValue("biomes", out var fieldData))
        {
            var b = (byte[])fieldData;
            if (b.Length != map.Biomes.Length || b.Any(id => id >= WorldBiome.All.Length)) throw new InvalidDataException();
            map.Biomes = b;
        }
        byte[] field = (byte[])t["heights"];
        if (field.Length != map.Limit * 2) throw new InvalidDataException();
        Buffer.BlockCopy(field, 0, map.Heights, 0, field.Length);
        if (map.Heights.Any(h => h is < -63 or > 315)) throw new InvalidDataException();
        List<int> ids = new();
        foreach (Tag entry in (List<object>)t["schemes"])
        {
            var bytes = (byte[])entry["file"]; int found = map.Pieces.FindIndex(p => bytes.AsSpan().SequenceEqual(p.File));
            if (found < 0) { found = map.Pieces.Count; map.Pieces.Add(new((string)entry["name"], "Свои", bytes)); }
            ids.Add(found);
        }
        var items = (int[])t["items"]; var caves = (int[])t["caves"];
        if (items.Length > 480000 || caves.Length > 120000) throw new InvalidDataException();
        for (int i = 0; i < items.Length; i += 4)
        {
            var p = new Placement(items[i], items[i + 1], ids[items[i + 2]], items[i + 3]);
            if (!map.Inside(p.X, p.Z) || p.Rot is < 0 or > 3 || map.totalBlocks + map.Pieces[p.Piece].Blocks.Length > 20000000) throw new InvalidDataException();
            map.Items.Add(p); map.Index(p);
        }
        for (int i = 0; i < caves.Length; i += 4)
        {
            var p = new Tunnel(caves[i], caves[i + 1], caves[i + 2], caves[i + 3]);
            if (!map.Inside(p.X, p.Z) || p.Radius is < 1 or > 64 || p.Y is < -63 or > 319) throw new InvalidDataException();
            if (t.TryGetValue("profiles", out var value))
            {
                var a = (byte[])value;
                if (a.Length != caves.Length / 2) throw new InvalidDataException();
                if (a[i / 2] != 255)
                {
                    if (a[i / 2] >= BrushProfile.Names.Length || a[i / 2 + 1] > 100) throw new InvalidDataException();
                    p.Profile = new(a[i / 2], a[i / 2 + 1]);
                }
            }
            map.Caves.Add(p);
        }
        return map;
    }
}
