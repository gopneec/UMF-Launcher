#if DEBUG
partial class Shell
{
    sealed partial class Creator
    {
        public void Verify(Action<bool, string> check)
        {
            void Capture(FrameworkElement node, int w, int h, string file)
            {
                node.Measure(new Size(w, h)); node.Arrange(new Rect(0, 0, w, h)); node.UpdateLayout();
                var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); bmp.Render(node); var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bmp));
                using var f = File.Create(file + ".png"); png.Save(f);
            }
            Capture((FrameworkElement)shell.Content, 1044, 700, "compact");
            var layout = /* editor */(FrameworkElement)Content;
            Capture(layout, 1200, 808, "world");
            Mode(true); Choose(MapTool.Pattern);
            map.Begin(); map.Paint(MapTool.Pattern, 160, 230, 110, 5, 0, 1, 0, 64, false); map.End(); Redraw();
            Capture(layout, 1200, 808, "forest");
            Switch(true); group.SelectedIndex = 1; Turn(); Redraw();
            Capture(layout, 1200, 808, "volume");
            Mode(false); Choose(MapTool.Cave); Mode(true); group.SelectedIndex = 0; Choose(MapTool.Pattern); Switch(true);
            check(map.Pieces.Count == 132, "library 132");
            File.WriteAllText("tree-path.txt", Path.Combine(Library, "Деревья"));
            Mode(true); group.SelectedItem = "Деревья / Хвойные"; check(Selected != null, "tree sections"); Capture(layout, 1200, 808, "trees");
            Mode(false); Switch(false); Choose(MapTool.Biome);
            map.Paint(MapTool.Biome, 156, 234, 121, 0, 0, 0, 0, 0, false, new(5, 55), 1);
            map.Paint(MapTool.Biome, 348, 216, 95, 0, 0, 0, 0, 0, false, new(0, 50), 6);
            Redraw(); Capture(layout, 1200, 808, "biomes");
            if (Directory.Exists("external-test")) foreach (var filename in Directory.GetFiles("external-test", "*.litematic"))
                {
                    var foreign = ReadPiece(filename);
                    check(foreign.Blocks.Length > 0, "import " + foreign.Name + " " + foreign.Blocks.Length);
                }
            Directory.CreateDirectory("schematics");
            foreach (var p in map.Pieces) File.WriteAllBytes(Path.Combine("schematics", p.Name + ".litematic"), p.File);
            var slope = new Landscape(64, 64, 100, 63, map.Pieces);
            for (int z = 0; z < 64; z++) for (int x = 0; x < 64; x++) slope.Heights[z * 64 + x] = (short)(70 + x);
            slope.Heights[32 * 64 + 32] += 20; slope.Heights[26 * 64 + 26] -= 20;
            slope.Begin(); slope.Paint(MapTool.Smooth, 32, 32, 15, 50, 5, 0, 0, 0, false); slope.End();
            check(slope.At(32, 32) is > 102 and < 122 && slope.At(26, 26) is > 76 and < 96 && slope.At(39, 31) == 109 && slope.At(38, 31) == 108 && slope.Undo() && slope.At(32, 32) == 122, "smooth slope, pit, peak and undo");
            var flat = new Landscape(128, 96, 423, 63, map.Pieces); flat.Generate(2);
            flat.Begin(); for (int i = 0; i < 5; i++) flat.Paint(MapTool.Raise, 32, 32, 10, 10, 0, 0, 0, 0, false, new(0, 0)); flat.End();
            check(flat.At(32, 32) == 79 && flat.At(37, 32) == 74 && flat.At(41, 32) == 69 && flat.Undo(), "soft stroke");
            flat.Begin(); flat.Paint(MapTool.Biome, 0, 0, 7, 0, 0, 0, 0, 0, false, new(1, 100), 6); flat.End();
            check(flat.BiomeAt(6, 6) == 6 && flat.Undo() && flat.BiomeAt(6, 6) == 0, "biome undo");
            flat.Paint(MapTool.Biome, 0, 0, 7, 0, 0, 0, 0, 0, false, new(1, 100), 6);
            flat.Paint(MapTool.Biome, 15, 15, 1, 0, 0, 0, 0, 0, false, new(2, 0), 4);
            flat.Begin(); flat.Paint(MapTool.Pattern, 56, 48, 35, 3, 68, 0, 0, 0, false); flat.End(); check(flat.Items.Count == 0, "density zero");
            flat.Begin(); flat.Paint(MapTool.Pattern, 56, 48, 35, 3, 68, 0, 0, 100, false); flat.End();
            int placed = flat.Items.Count; check(placed > 5, "pattern " + placed);
            flat.Begin(); flat.Paint(MapTool.Pattern, 56, 48, 35, 3, 68, 0, 0, 100, false); flat.End(); check(placed == flat.Items.Count, "no duplicates"); flat.Undo();
            flat.Begin(); flat.Paint(MapTool.Single, 90, 35, 2, 4, 0, 5, 1, 20, true); flat.End();
            flat.Begin(); flat.Paint(MapTool.River, 22, 22, 6, 3, 0, 0, 0, 0, false); flat.End();
            flat.Begin(); flat.Paint(MapTool.Cave, 80, 40, 4, 3, 20, 0, 0, 0, false); flat.End();
            flat.Begin(); flat.Paint(MapTool.Sand, 3, 3, 3, 0, 0, 0, 0, 0, false); flat.End();
            flat.Begin(); flat.Paint(MapTool.Natural, 3, 3, 3, 0, 0, 0, 0, 0, false); flat.End();
            check(flat.CoverAt(3, 3) == 0 && flat.Undo() && flat.CoverAt(3, 3) == 1, "cover undo");
            flat.Paint(MapTool.Snow, 12, 12, 2, 0, 0, 0, 0, 0, false);
            flat.Paint(MapTool.Stone, 8, 8, 2, 0, 0, 0, 0, 0, false);
            flat.Begin(); flat.Paint(MapTool.Natural, 8, 8, 2, 0, 0, 0, 0, 0, false); flat.End();
            check(flat.CoverAt(8, 8) == 0 && flat.Undo() && flat.CoverAt(8, 8) == 3, "stone reset and undo");
            var bytes = flat.Save(); var copy = Landscape.Load(bytes, new());
            check(copy.CoverAt(3, 3) == 1 && copy.CoverAt(12, 12) == 2 && copy.CoverAt(8, 8) == 3 && copy.At(3, 3) == 69, "material save");
            check(copy.BiomeAt(6, 6) == 6 && copy.BiomeAt(15, 15) == 4, "biome save");
            check(copy.Items.Count == flat.Items.Count && copy.Caves.SequenceEqual(flat.Caves) && copy.At(22, 22) < copy.Sea && copy.Pieces.Count > 0, "portable project");
            map.Paint(MapTool.Single, 314, 178, 4, 2, 70, 7, 0, 100, true);
            map.Paint(MapTool.Single, 329, 176, 4, 2, 70, 5, 1, 100, true);
            map.Paint(MapTool.Pattern, 400, 275, 60, 5, 0, 4, 0, 35, false);
            map.Paint(MapTool.Sand, 349, 222, 87, 0, 0, 0, 0, 0, false, new(5, 63));
            map.Paint(MapTool.Snow, 226, 131, 75, 0, 0, 0, 0, 0, false, new(5, 45));
            map.Paint(MapTool.Stone, 320, 350, 55, 0, 0, 0, 0, 0, false, new(5, 65)); Choose(MapTool.Stone); Redraw(); Capture(layout, 1200, 808, "snow");
            File.WriteAllBytes("demo.umfworld", map.Save());
            foreach (var v in new[] { "1.18.2", "1.20.1", "1.21.1", "1.21.11", "26.1", "26.3", "26.4.1" })
            {
                string folder = new MapExport(copy, v).Write(Store.Home, _ => { }, CancellationToken.None);
                if (v == "26.4.1") File.WriteAllText("biome-path.txt", folder);
                var level = (Dictionary<string, object>)MapNBT.ReadZip(File.ReadAllBytes(Path.Combine(folder, "level.dat")))["Data"];
                var file = Directory.GetFiles(folder, "r.0.0.mca", SearchOption.AllDirectories).Single();
                using var input = File.OpenRead(file); byte[] index = new byte[4096]; input.ReadExactly(index);
                int count = 0; for (int i = 0; i < 4096; i += 4)
                {
                    int offset = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(index.AsSpan(i)) >> 8;
                    if (offset == 0 || i / 4 % 32 >= copy.W / 16 || i / 128 >= copy.L / 16) continue;
                    input.Position = offset * 4096 + 5; using var z = new ZLibStream(input, CompressionMode.Decompress, true); var chunk = MapNBT.Read(z);
                    if (i == 0)
                    {
                        bool modern = MapExport.Versions[v] >= 5116;
                        var sections = (List<object>)chunk["sections"];
                        var section = (Dictionary<string, object>)sections[0];
                        var surface = (Dictionary<string, object>)((Dictionary<string, object>)sections[8])["block_states"];
                        var names = ((List<object>)surface["palette"]).Cast<Dictionary<string, object>>().Select(p => (string)p[MapExport.Versions[v] >= 5006 ? "id" : "Name"]).ToArray();
                        var indices = (long[])surface["data"];
                        string AtSurface(int x, int z) { int k = 5 * 256 + 16 * z + x; return names[(int)((indices[k / 16] >> (4 * (k % 16))) & 15)]; }
                        check(AtSurface(8, 8) == "minecraft:stone" && AtSurface(3, 3) == "minecraft:sand" && AtSurface(12, 12) == "minecraft:snow_block", "materials " + v);
                        var zone = (Dictionary<string, object>)section["biomes"];
                        var blocks = (Dictionary<string, object>)section["block_states"];
                        var state = (Dictionary<string, object>)((List<object>)blocks["palette"])[0];
                        check(chunk.ContainsKey(modern ? "status" : "Status") && state.ContainsKey(MapExport.Versions[v] >= 5006 ? "id" : "Name") && sections.Count == 24 && ((List<object>)zone["palette"]).Count == 3 && ((long[])zone["data"]).Length == (modern ? 128 : 2), "section format " + v);
                    }
                    if ((int)chunk["DataVersion"] == MapExport.Versions[v] && (int)chunk["xPos"] == i / 4 % 32 && (int)chunk["zPos"] == i / 128) count++;
                }
                check(count == 48 && (int)level["DataVersion"] == MapExport.Versions[v], "Anvil " + v + " 48 chunks");
            }
            if (Environment.GetCommandLineArgs().Contains("--fullmap"))
            {
                var sample = new MapExport(map, "1.21.1").Write(Store.Home, _ => { }, CancellationToken.None);
                File.WriteAllText("sample-path.txt", sample);
            }
            var sf = new Landscape(64, 64, 0, -62, map.Pieces); sf.Generate(3);
            check(sf.At(45, 33) == -61, "superflat");
            new MapExport(sf, "1.21.1").Write(Store.Home, _ => { }, CancellationToken.None);
            var timer = Stopwatch.StartNew();
            var huge = new Landscape(4096, 4096, 100, 63, map.Pieces); huge.Generate();
            view.Reset(huge); view.Draw(huge); check(huge.Heights.Length == 16777216, "4096 map " + timer.ElapsedMilliseconds + " ms");
            if (Environment.GetCommandLineArgs().Contains("--large"))
            {
                var dir = new MapExport(huge, "26.4.1").Write(Store.Home, _ => { }, CancellationToken.None);
                check(Directory.GetFiles(dir, "*.mca", SearchOption.AllDirectories).Length >= 100, "4096 export including shore " + timer.ElapsedMilliseconds + " ms");
            }
        }
    }
}
#endif
