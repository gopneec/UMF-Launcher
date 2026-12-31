using Tag = System.Collections.Generic.Dictionary<string, object>;
using System.Buffers.Binary;
using System.Numerics;
sealed class MapExport
{
    internal static readonly Dictionary<string, int> Versions = new()
    {
        ["26.4.1"] = 5141,
        ["26.4"] = 5136,
        ["26.3"] = 5023,
        ["26.2"] = 4903,
        ["26.1.2"] = 4790,
        ["26.1.1"] = 4788,
        ["26.1"] = 4786,
        ["1.21.11"] = 4671,
        ["1.21.10"] = 4556,
        ["1.21.9"] = 4554,
        ["1.21.8"] = 4440,
        ["1.21.7"] = 4438,
        ["1.21.6"] = 4435,
        ["1.21.5"] = 4325,
        ["1.21.4"] = 4189,
        ["1.21.3"] = 4082,
        ["1.21.2"] = 4080,
        ["1.21.1"] = 3955,
        ["1.21"] = 3953,
        ["1.20.6"] = 3839,
        ["1.20.5"] = 3837,
        ["1.20.4"] = 3700,
        ["1.20.3"] = 3698,
        ["1.20.2"] = 3578,
        ["1.20.1"] = 3465,
        ["1.20"] = 3463,
        ["1.19.4"] = 3337,
        ["1.19.3"] = 3218,
        ["1.19.2"] = 3120,
        ["1.19.1"] = 3117,
        ["1.19"] = 3105,
        ["1.18.2"] = 2975
    };
    readonly Landscape m;
    readonly OceanShore shore;
    readonly int[] tops = new int[256];
    readonly string version;
    readonly int data;
    readonly Dictionary<int, List<Tunnel>> caves = new();
    readonly Dictionary<(int piece, int rot), int[]> palettes = new();
    readonly List<Tag> blocks = new();
    readonly Dictionary<string, int> blockIds = new();
    Tag ColumnBiomes(int cx, int cz)
    {
        var palette = new List<byte>(); Span<int> ids = stackalloc int[16];
        for (int i = 0; i < 16; i++)
        {
            int x = i % 4 * 4, z = i / 4 * 4;
            int height = tops[(z + 2) * 16 + x + 2];
            byte id = m.Inside(cx * 16, cz * 16) ? m.BiomeAt(cx * 16 + x, cz * 16 + z)
                : height < m.Sea - 12 ? (byte)WorldBiome.All.Length
                : height < m.Sea ? (byte)13 : height <= m.Sea + 2 ? (byte)15
                : m.BiomeAt(Math.Clamp(cx * 16 + x, 0, m.W - 1), Math.Clamp(cz * 16 + z, 0, m.L - 1));
            if (!palette.Contains(id)) palette.Add(id);
            ids[i] = palette.IndexOf(id);
        }
        Tag result = new() { ["palette"] = palette.Select(id => id == WorldBiome.All.Length ? "minecraft:deep_ocean" : "minecraft:" + WorldBiome.All[id].Id).ToArray() };
        if (palette.Count > 1)
        {
            int bits = BitOperations.Log2((uint)(palette.Count - 1)) + 1, per = 64 / bits;
            int count = data >= 5116 ? 4096 : 64;
            long[] words = new long[(count + per - 1) / per];
            for (int i = 0; i < count; i++)
            {
                int cell = count == 64 ? i % 16 : (i % 16) / 4 + ((i / 16) % 16) / 4 * 4;
                words[i / per] |= (long)ids[cell] << (i % per * bits);
            }
            result["data"] = words;
        }
        return result;
    }
    int Register(Tag tag)
    {
        if (data >= 5006)
        {
            var state = new Tag { ["id"] = tag["Name"] };
            if (tag.TryGetValue("Properties", out var props)) state["properties"] = props;
            tag = state;
        }
        var id = JsonSerializer.Serialize(tag);
        if (blockIds.TryGetValue(id, out int idx)) return idx;
        int n = blocks.Count; blocks.Add(tag); blockIds[id] = n; return n;
    }
    public MapExport(Landscape map, string target)
    {
        m = map; shore = new OceanShore(map); version = target; data = Versions[target];
        foreach (var name in new[] { "air", "bedrock", "deepslate", "stone", "dirt", "grass_block", "sand", "water", "snow_block" }) Register(MapPiece.Block(name));
        foreach (var item in map.Items)
        {
            var key = (item.Piece, item.Rot);
            if (palettes.ContainsKey(key)) continue;
            palettes[key] = map.Pieces[item.Piece].Palette[item.Rot].Select(t =>
            {
                var name = (string)t["Name"];
                if (data < 3463 && name.StartsWith("minecraft:cherry_"))
                {
                    t = new Tag(t); t["Name"] = name.Replace("cherry_", "oak_");
                }
                if (data >= 4554 && name == "minecraft:chain") { t = new Tag(t); t["Name"] = "minecraft:iron_chain"; }
                return Register(t);
            }).ToArray();
        }
        foreach (var c in map.Caves)
        {
            for (int z = Math.Max(0, c.Z - c.Radius) / 16; z <= Math.Min(m.L - 1, c.Z + c.Radius) / 16; z++)
                for (int x = Math.Max(0, c.X - c.Radius) / 16; x <= Math.Min(m.W - 1, c.X + c.Radius) / 16; x++)
                {
                    int k = z * 256 + x; if (!caves.TryGetValue(k, out var list)) caves.Add(k, list = new()); list.Add(c);
                }
        }
    }
    Tag Noise(string key, string preset, string source)
    {
        var biomeSource = new Tag { ["type"] = "minecraft:" + source };
        if (source == "multi_noise") biomeSource["preset"] = "minecraft:" + preset;
        var generator = new Tag { ["type"] = "minecraft:noise", ["settings"] = "minecraft:" + preset, ["biome_source"] = biomeSource };
        if (data == 2975) { generator["seed"] = (long)m.Seed; biomeSource["seed"] = (long)m.Seed; }
        return new() { ["type"] = "minecraft:" + key, ["generator"] = generator };
    }
    void Level(string folder)
    {
        // Saved chunks contain the edited landscape. Only unexplored chunks use this generator.
        // Bedrock occupies Y -64, so water spans -63 through Sea, inclusive.
        Tag Layer(string name, int n) => new() { ["block"] = "minecraft:" + name, ["height"] = n };
        Tag ocean = new()
        {
            ["biome"] = "minecraft:deep_ocean",
            ["features"] = (byte)0,
            ["lakes"] = (byte)0,
            ["layers"] = new[] { Layer("bedrock", 1), Layer("water", m.Sea + 64) },
            ["structure_overrides"] = new List<string>()
        };
        if (data == 2975) ocean["structures"] = new Tag { ["structures"] = new Tag() };
        Tag overworld = new()
        {
            ["type"] = "minecraft:overworld",
            ["generator"] = new Tag { ["type"] = "minecraft:flat", ["settings"] = ocean }
        };
        Tag gen = new()
        {
            ["seed"] = (long)m.Seed,
            ["bonus_chest"] = (byte)0,
            [data >= 4786 ? "generate_structures" : "generate_features"] = (byte)0,
            ["dimensions"] = new Tag { ["minecraft:overworld"] = overworld, ["minecraft:the_nether"] = Noise("the_nether", "nether", "multi_noise"), ["minecraft:the_end"] = Noise("the_end", "end", "the_end") }
        };
        int sx = m.W / 2, sz = m.L / 2, best = int.MaxValue;
        for (int z = 2; z < m.L - 2; z += 2) for (int x = 2; x < m.W - 2; x += 2)
            {
                int d = (x - m.W / 2) * (x - m.W / 2) + (z - m.L / 2) * (z - m.L / 2);
                if (d >= best || m.At(x, z) <= m.Sea || m.At(x, z) > 314) continue;
                if (m.ChunkItems(x / 16, z / 16).Any(t => Math.Abs(x - t.X) <= m.Pieces[t.Piece].Span / 2 + 1 && Math.Abs(z - t.Z) <= m.Pieces[t.Piece].Span / 2 + 1)) continue;
                if (caves.TryGetValue(z / 16 * 256 + x / 16, out var tunnels) && tunnels.Any(c => c.Y + c.Radius >= m.At(x, z))) continue;
                best = d; sx = x; sz = z;
            }
        int sy = Math.Max(m.Sea, m.At(sx, sz)) + 1;
        Tag level = new()
        {
            ["LevelName"] = m.Name,
            ["DataVersion"] = data,
            ["version"] = 19133,
            ["Version"] = new Tag { ["Name"] = version, ["Id"] = data, ["Snapshot"] = (byte)0, ["Series"] = "main" },
            ["GameType"] = 1,
            ["allowCommands"] = (byte)1,
            ["hardcore"] = (byte)0,
            ["initialized"] = (byte)1,
            ["LastPlayed"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            ["Time"] = 0L,
            ["DayTime"] = 1000L,
            ["DataPacks"] = new Tag { ["Enabled"] = new[] { "vanilla" }, ["Disabled"] = new List<string>() },
            ["SpawnX"] = sx,
            ["SpawnY"] = sy,
            ["SpawnZ"] = sz,
            ["SpawnAngle"] = 0f,
            ["Difficulty"] = (byte)2,
            ["GameRules"] = new Tag { ["spawnRadius"] = "0" }
        };
        if (data >= 4554) level["spawn"] = new Tag { ["dimension"] = "minecraft:overworld", ["pos"] = new[] { sx, sy, sz }, ["yaw"] = 0f, ["pitch"] = 0f };
        if (data >= 4786)
        {
            level["difficulty_settings"] = new Tag { ["difficulty"] = "normal", ["locked"] = (byte)0 };
            string worldgen = Path.Combine(folder, "data", "minecraft"); Directory.CreateDirectory(worldgen);
            File.WriteAllBytes(Path.Combine(worldgen, "world_gen_settings.dat"), MapNBT.Zip(new() { ["DataVersion"] = data, ["data"] = gen }));
        }
        else level["WorldGenSettings"] = gen;
        File.WriteAllBytes(Path.Combine(folder, "level.dat"), MapNBT.Zip(new() { ["Data"] = level }));
    }
    // Local palette indices do not cross 64-bit words in Anvil.
    Tag Section(int[] array, int offset, int y, Tag biome)
    {
        var ids = new Dictionary<int, int>(); var palette = new List<Tag>();
        Span<int> values = stackalloc int[4096];
        for (int i = 0; i < 4096; i++)
        {
            int b = array[offset + i];
            if (!ids.TryGetValue(b, out int id)) { id = ids.Count; ids.Add(b, id); palette.Add(blocks[b]); }
            values[i] = id;
        }
        Tag states = new() { ["palette"] = palette };
        if (ids.Count > 1)
        {
            int bits = Math.Max(4, BitOperations.Log2((uint)(ids.Count - 1)) + 1), per = 64 / bits;
            var packed = new long[(4096 + per - 1) / per];
            for (int i = 0; i < 4096; i++) packed[i / per] |= (long)values[i] << (i % per * bits);
            states["data"] = packed;
        }
        return new Tag { ["Y"] = unchecked((byte)y), ["block_states"] = states, ["biomes"] = biome };
    }
    readonly int[] volume = new int[384 * 256];
    Tag Chunk(int cx, int cz)
    {
        var v = volume; Array.Clear(v);
        bool inner = m.Inside(cx * 16, cz * 16);
        int highest = -64;
        Array.Fill(v, 1, 0, 256);
        for (int i = 0; i < 256; i++)
        {
            int x = cx * 16 + i % 16, z = cz * 16 + i / 16, h = inner ? m.At(x, z) : shore.Height(x, z);
            tops[i] = h;
            for (int y = -63; y <= h; y++)
            {
                int id = y == h ? (y <= m.Sea + 2 && !m.Superflat ? 6 : y > m.Sea + 63 ? 8 : 5) : y >= h - 3 ? 4 : y < 0 ? 2 : 3;
                if (inner && y == h) id = m.CoverAt(x, z) switch { 1 => 6, 2 => 8, 3 => 3, _ => id };
                v[(y + 64) * 256 + i] = id;
            }
            for (int y = h + 1; y <= m.Sea; y++) v[(y + 64) * 256 + i] = 7;
            highest = Math.Max(highest, Math.Max(h, m.Sea));
        }
        if (inner && caves.TryGetValue(cz * 256 + cx, out var tunnels)) foreach (var c in tunnels)
                for (int z = 0; z < 16; z++) for (int x = 0; x < 16; x++)
                    {
                        int dy = c.Depth(cx * 16 + x, cz * 16 + z); if (dy < 0) continue;
                        for (int y = Math.Max(-63, c.Y - dy); y <= Math.Min(highest, c.Y + dy); y++)
                        {
                            int k = (y + 64) * 256 + z * 16 + x; if (v[k] != 7) v[k] = 0;
                        }
                    }
        if (inner) foreach (var p in m.ChunkItems(cx, cz))
            {
                int ground = m.At(p.X, p.Z);
                var ids = palettes[(p.Piece, p.Rot)];
                foreach (var b in m.Pieces[p.Piece].Blocks)
                {
                    var (dx, dz) = MapPiece.Turn(b.X, b.Z, p.Rot); int x = p.X + dx - cx * 16, z = p.Z + dz - cz * 16;
                    if ((uint)x >= 16 || (uint)z >= 16) continue;
                    int y = ground + 1 + b.Y;
                    if (y > 319) throw new Exception("Постройка выше Y 319. Понизьте рельеф под ней.");
                    v[(y + 64) * 256 + z * 16 + x] = ids[b.Id]; highest = Math.Max(highest, y);
                }
            }
        var sections = new List<Tag>(); var biome = ColumnBiomes(cx, cz); Tag air = new() { ["palette"] = new[] { blocks[0] } };
        for (int i = 0; i < 24; i++)
        {
            sections.Add(i * 16 > highest + 64 ? new Tag { ["Y"] = unchecked((byte)(i - 4)), ["block_states"] = air, ["biomes"] = biome } : Section(v, i * 4096, i - 4, biome));
        }
        Tag chunk = new()
        {
            ["DataVersion"] = data,
            ["xPos"] = cx,
            ["zPos"] = cz,
            ["yPos"] = -4,
            [data >= 5116 ? "status" : "Status"] = data < 3105 ? "full" : "minecraft:full",
            ["sections"] = sections,
            ["isLightOn"] = (byte)0,
            ["LastUpdate"] = 0L,
            ["InhabitedTime"] = 0L,
            ["block_entities"] = new List<Tag>(),
            ["fluid_ticks"] = new List<Tag>(),
            ["block_ticks"] = new List<Tag>(),
            ["structures"] = new Tag { ["starts"] = new Tag(), ["References"] = new Tag() }
        };
        return chunk;
    }
    public string Write(string parent, Action<int> progress, CancellationToken cancel)
    {
        string id = Guid.NewGuid().ToString("N"); var temp = Path.Combine(parent, ".umf-" + id);
        var dest = Path.Combine(parent, "UMF-" + version + "-" + id[..10]);
        var region = data >= 4786 ? Path.Combine(temp, "dimensions", "minecraft", "overworld", "region") : Path.Combine(temp, "region");
        Directory.CreateDirectory(region);
        try
        {
            int min = -shore.Chunks, endX = m.W / 16 + shore.Chunks, endZ = m.L / 16 + shore.Chunks;
            int done = 0, total = (endX - min) * (endZ - min);
            for (int rz = min >> 5; rz * 32 < endZ; rz++) for (int rx = min >> 5; rx * 32 < endX; rx++)
                {
                    using var f = File.Create(Path.Combine(region, $"r.{rx}.{rz}.mca"));
                    byte[] header = new byte[8192], length = new byte[5]; length[4] = 2;
                    f.Write(header);
                    using var buffer = new MemoryStream();
                    for (int z = Math.Max(min, rz * 32); z < Math.Min(endZ, rz * 32 + 32); z++)
                        for (int x = Math.Max(min, rx * 32); x < Math.Min(endX, rx * 32 + 32); x++)
                        {
                            cancel.ThrowIfCancellationRequested();
                            buffer.SetLength(0);
                            using (var zip = new ZLibStream(buffer, CompressionLevel.Fastest, true)) MapNBT.Write(zip, Chunk(x, z));
                            int bytes = (int)buffer.Length, sectors = (bytes + 4100) / 4096;
                            if (sectors > 255) throw new InvalidDataException("Слишком большой чанк");
                            int slot = 4 * ((z & 31) * 32 + (x & 31));
                            BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(slot), ((int)(f.Position / 4096) << 8) | sectors);
                            BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4096 + slot), (int)DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                            BinaryPrimitives.WriteInt32BigEndian(length, bytes + 1);
                            f.Write(length); f.Write(buffer.GetBuffer(), 0, bytes); f.Position += sectors * 4096 - bytes - 5;
                            if (++done % 64 == 0 || done == total) progress(done * 100 / total);
                        }
                    f.SetLength(f.Position); f.Position = 0; f.Write(header);
                }
            cancel.ThrowIfCancellationRequested(); Level(temp); Directory.Move(temp, dest); return dest;
        }
        finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
    }
}
