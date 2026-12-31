using Tag = System.Collections.Generic.Dictionary<string, object>;
using System.Numerics;
record struct Brick(int X, int Y, int Z, int Id);
sealed class MapPiece
{
    public readonly string Name, Category;
    public readonly byte[] File;
    public readonly int Width, Height, Length;
    public readonly Brick[] Blocks;
    public readonly Tag[][] Palette;
    public int Span => Math.Max(Width, Length);
    public override string ToString() => Name;
    public static Tag Block(string name, params string[] props)
    {
        Tag tag = new() { ["Name"] = "minecraft:" + name };
        if (props.Length > 0) { Tag p = new(); for (int i = 0; i < props.Length; i += 2) p[props[i]] = props[i + 1]; tag["Properties"] = p; }
        return tag;
    }
    static string Turn(string s, int rot)
    {
        string[] directions = ["north", "east", "south", "west"];
        int idx = Array.IndexOf(directions, s); return idx < 0 ? s : directions[(idx + rot) % 4];
    }
    static Tag Rotate(Tag block, int rot)
    {
        string name = (string)block["Name"];
        if (!Regex.IsMatch(name, @"^[a-z0-9._-]+:[a-z0-9_./-]+$")) throw new InvalidDataException("Некорректный блок");
        Tag result = new() { ["Name"] = name }, props = new();
        if (block.GetValueOrDefault("Properties") is Tag p)
            foreach (var (k, v) in p)
            {
                string value = (string)v;
                if (k == "axis" && rot % 2 != 0) value = value == "x" ? "z" : value == "z" ? "x" : value;
                if (k == "rotation" && int.TryParse(value, out int n)) value = ((n + rot * 4) % 16).ToString();
                if (k == "facing") value = Turn(value, rot);
                props[Turn(k, rot)] = value;
            }
        if (name.EndsWith("_leaves")) props["persistent"] = "true";
        if (props.Count > 0) result["Properties"] = props;
        return result;
    }
    public static (int x, int z) Turn(int x, int z, int rot) => rot switch { 1 => (-z, x), 2 => (-x, -z), 3 => (z, -x), _ => (x, z) };
    public MapPiece(string name, string category, byte[] file)
    {
        Name = name; Category = category; File = file;
        var root = MapNBT.ReadZip(file);
        Dictionary<(int x, int y, int z), int> voxels = new(); List<Tag> palette = new();
        int budget = 8000000;
        foreach (Tag region in ((Tag)root["Regions"]).Values)
        {
            var origin = (Tag)region["Position"]; var size = (Tag)region["Size"];
            int Side(string k) { int n = Math.Abs((int)size[k]); if (n is < 1 or > 1024) throw new InvalidDataException("Сторона схемы вне диапазона 1–1024"); return n; }
            int Corner(string k) => checked((int)origin[k] + Math.Min(0, (int)size[k] + 1));
            int w = Side("x"), h = Side("y"), l = Side("z"), ox = Corner("x"), oy = Corner("y"), oz = Corner("z");
            int count = w * h * l;
            if ((budget -= count) < 0 || Math.Max(Math.Abs(ox), Math.Max(Math.Abs(oy), Math.Abs(oz))) > 100000) throw new InvalidDataException("Слишком большая схема");
            var states = (List<object>)region["BlockStatePalette"]; var bits = Math.Max(2, BitOperations.Log2((uint)Math.Max(1, states.Count - 1)) + 1);
            var data = (long[])region["BlockStates"]; int offset = palette.Count;
            if (states.Count == 0 || offset + states.Count > 16384 || data.Length < (count * bits + 63) / 64) throw new InvalidDataException("Повреждённая палитра");
            palette.AddRange(states.Cast<Tag>());
            for (int i = 0; i < count; i++)
            {
                int word = i * bits / 64, shift = i * bits % 64;
                ulong value = (ulong)data[word] >> shift;
                if (shift + bits > 64) value |= (ulong)data[word + 1] << (64 - shift);
                int id = (int)(value & ((1UL << bits) - 1));
                if (id >= states.Count) throw new InvalidDataException("Блок вне палитры");
                if ((string)palette[offset + id]["Name"] is "minecraft:air" or "minecraft:cave_air" or "minecraft:void_air" or "minecraft:structure_void") continue;
                voxels[(ox + i % w, oy + i / (w * l), oz + i / w % l)] = offset + id;
                if (voxels.Count > 250000) throw new InvalidDataException("В одной постройке максимум 250 000 непустых блоков");
            }
        }
        if (voxels.Count == 0) throw new InvalidDataException("Схема пуста");
        var minX = voxels.Keys.Min(b => b.x); var minY = voxels.Keys.Min(b => b.y); var minZ = voxels.Keys.Min(b => b.z);
        Width = voxels.Keys.Max(b => b.x) - minX + 1; Height = voxels.Keys.Max(b => b.y) - minY + 1; Length = voxels.Keys.Max(b => b.z) - minZ + 1;
        if (Height > 380 || Span > 1024) throw new InvalidDataException("Постройка слишком велика");
        Blocks = voxels.Select(e => new Brick(e.Key.x - minX - Width / 2, e.Key.y - minY, e.Key.z - minZ - Length / 2, e.Value)).ToArray();
        Palette = Enumerable.Range(0, 4).Select(r => palette.Select(b => Rotate(b, r)).ToArray()).ToArray();
    }
    // Generate independent, reusable Litematica v6 files with densely packed block indices.
    public static byte[] Build(string name, Dictionary<(int x, int y, int z), string> cells)
    {
        int x0 = cells.Keys.Min(p => p.x), y0 = cells.Keys.Min(p => p.y), z0 = cells.Keys.Min(p => p.z);
        int w = cells.Keys.Max(p => p.x) - x0 + 1, h = cells.Keys.Max(p => p.y) - y0 + 1, l = cells.Keys.Max(p => p.z) - z0 + 1;
        var names = cells.Values.Prepend("air").Distinct().ToList();
        var palette = names.Select(n => { var a = n.Split('|'); return Block(a[0], a.Skip(1).ToArray()); }).ToList();
        int bits = Math.Max(2, BitOperations.Log2((uint)(names.Count - 1)) + 1);
        long[] data = new long[(w * h * l * bits + 63) / 64];
        foreach (var ((x, y, z), s) in cells)
        {
            int pos = ((y - y0) * l * w + (z - z0) * w + x - x0) * bits; long id = names.IndexOf(s);
            data[pos / 64] |= id << (pos % 64);
            if (pos % 64 + bits > 64) data[pos / 64 + 1] |= id >> (64 - pos % 64);
        }
        Tag Pos(int x, int y, int z) => new() { ["x"] = x, ["y"] = y, ["z"] = z };
        Tag region = new() { ["Position"] = Pos(0, 0, 0), ["Size"] = Pos(w, h, l), ["BlockStatePalette"] = palette, ["BlockStates"] = data };
        foreach (string key in new[] { "Entities", "TileEntities", "PendingBlockTicks", "PendingFluidTicks" }) region[key] = new List<Tag>();
        Tag meta = new() { ["Name"] = name, ["Author"] = "UMF", ["Description"] = "UMF Landscape", ["RegionCount"] = 1, ["TimeCreated"] = 0L, ["TimeModified"] = 0L, ["TotalVolume"] = w * h * l, ["TotalBlocks"] = cells.Count, ["EnclosingSize"] = Pos(w, h, l) };
        return MapNBT.Zip(new() { ["Version"] = 6, ["SubVersion"] = 1, ["MinecraftDataVersion"] = 3955, ["Metadata"] = meta, ["Regions"] = new Tag { ["Main"] = region } });
    }
    public static List<MapPiece> Stock()
    {
        var list = new List<MapPiece>();
        Dictionary<(int, int, int), string> d = new();
        void Add(string group, string name) { list.Add(new(name, group, Build(name, d))); d.Clear(); }
        void Box(int x1, int y1, int z1, int x2, int y2, int z2, string s)
        {
            for (int x = x1; x <= x2; x++) for (int y = y1; y <= y2; y++) for (int z = z1; z <= z2; z++) d[(x, y, z)] = s;
        }
        foreach (var (name, wood, height) in new[] { ("Дуб", "oak", 8), ("Ель", "spruce", 13), ("Берёза", "birch", 10), ("Сакура", "cherry", 8), ("Сосна", "spruce", 16) })
        {
            var rng = new Random(height);
            for (int y = wood == "spruce" ? height / 3 : height - 4; y <= height; y++)
            {
                double r = wood == "spruce" ? 1 + (height - y) * .26 - (y % 2) * .74 : Math.Sqrt(1 - Math.Pow((y - height + 2) / 2.6, 2)) * (wood == "birch" ? 2.2 : 3.7);
                for (int x = -4; x <= 4; x++) for (int z = -4; z <= 4; z++) if (Math.Sqrt(x * x + z * z) < r + rng.NextDouble() * .85 - .4) d[(x, y, z)] = wood + "_leaves|persistent|true";
            }
            Box(0, 0, 0, 0, height - 2, 0, wood + "_log");
            if (wood is "cherry" or "oak")
            {
                Box(-2, height - 4, 0, 2, height - 4, 0, wood + "_log|axis|x");
                Box(0, height - 3, -2, 0, height - 3, 2, wood + "_log|axis|z");
            }
            Add("Деревья", name);
        }
        foreach (bool canopy in new[] { true, false })
        {
            Box(-1, 1, -2, 1, 1, 2, "spruce_planks"); Box(-1, 1, 3, -1, 1, 5, "dark_oak_fence"); Box(1, 1, 3, 1, 1, 5, "dark_oak_fence");
            foreach (int x in new[] { -1, 1 })
            {
                Box(x, 2, -2, x, 2, 2, "oak_planks");
                foreach (int z in new[] { -2, 2 })
                {
                    d[(x * 2, 0, z)] = "dark_oak_wood|axis|x"; d[(x * 2, 1, z)] = "dark_oak_log|axis|x";
                    if (canopy) Box(x, 3, z, x, 4, z, "spruce_fence");
                }
            }
            Box(-1, 2, -2, 1, 2, -2, "oak_planks");
            if (canopy) for (int z = -2; z <= 2; z++) { string wool = z % 2 == 0 ? "white_wool" : "red_wool"; Box(-1, 5, z, 1, 5, z, wool); d[(-2, 4, z)] = d[(2, 4, z)] = wool; }
            else Box(0, 2, -1, 0, 3, 1, "hay_block");
            Add("Повозки", canopy ? "Крытая повозка" : "Телега с сеном");
        }
        foreach (bool moss in new[] { false, true })
        {
            string stone = moss ? "mossy_stone_bricks" : "cobblestone";
            Box(-2, 0, -2, 2, 1, 2, stone); Box(-1, 1, -1, 1, 1, 1, "water");
            foreach (int x in new[] { -2, 2 }) Box(x, 2, 0, x, 5, 0, "spruce_log");
            Box(-2, 5, 0, 2, 5, 0, "spruce_log|axis|x");
            for (int x = -3; x <= 3; x++) Box(x, 7 - Math.Abs(x) / 2, -2, x, 7 - Math.Abs(x) / 2, 2, moss ? "dark_oak_planks" : "spruce_planks");
            d[(0, 4, 0)] = "chain"; d[(0, 3, 0)] = "lantern|hanging|true"; Add("Колодцы", moss ? "Лесной колодец" : "Каменный колодец");
        }
        Box(-1, 0, -1, 1, 0, 1, "andesite"); Box(0, 1, 0, 1, 1, 1, "stone"); Add("Детали", "Валун");
        Box(0, 0, 0, 0, 3, 0, "spruce_fence"); Box(0, 4, 0, 1, 4, 0, "spruce_log|axis|x"); d[(1, 3, 0)] = "lantern|hanging|true"; Add("Детали", "Фонарь");
        Box(0, 0, 0, 0, 0, 0, "poppy"); Add("Детали", "Маки");
        return list;
    }
}
