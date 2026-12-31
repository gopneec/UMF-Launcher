static class CustomTrees
{
    public static readonly string[] Species = ["Дуб", "Ива", "Берёза", "Пихта", "Секвойя", "Сосна", "Акация", "Пальма", "Баобаб", "Сакура", "Ель"];
    public static string Variant(int kind, bool young, int n) => Species[kind] + " · " + (young ? "молодые" : "старые") + " " + n;
    public static void Install(string library)
    {
        InstallVariants(library);
        var marker = Path.Combine(library, ".umf-trees-v1");
        if (File.Exists(marker)) return;
        foreach (var (folder, name, wood, kind, height, spread) in new[]{
 ("Лиственные","Дуб старожил","oak",0,15,7),
 ("Лиственные","Плакучая ива","oak",1,12,6),
 ("Лиственные","Берёза белая","birch",2,17,3),
 ("Хвойные","Северная пихта","spruce",3,20,5),
 ("Хвойные","Секвойя","spruce",4,32,6),
 ("Хвойные","Сосна на ветру","spruce",5,15,5),
 ("Экзотические","Акация зонтичная","acacia",6,10,7),
 ("Экзотические","Пальма лагуны","jungle",7,13,6),
 ("Экзотические","Баобаб","acacia",8,15,6),
 ("Лиственные","Цветущая сакура","cherry",9,10,5)})
        {
            var dir = Path.Combine(library, "Деревья", folder);
            foreach (var p in new[] { library, Path.Combine(library, "Деревья"), dir })
            {
                if (Directory.CreateDirectory(p).Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Недоступная папка деревьев");
            }
            var file = Path.Combine(dir, name + ".litematic");
            if (File.Exists(file)) continue;
            var data = Build(name, wood, kind, height, spread);
            using var stream = new FileStream(file, FileMode.CreateNew);
            stream.Write(data);
        }
        Store.Atomic(marker, []);
    }
    public static void InstallVariants(string library)
    {
        var marker = Path.Combine(library, ".umf-forest-v2");
        if (File.Exists(marker)) return;
        string[] wood = ["oak", "oak", "birch", "spruce", "spruce", "spruce", "acacia", "jungle", "acacia", "cherry", "spruce"];
        int[] heights = [17, 15, 19, 23, 34, 18, 13, 16, 19, 13, 19];
        int[] radii = [8, 7, 4, 6, 7, 6, 8, 7, 8, 6, 5];
        for (int k = 0; k < Species.Length; k++)
        {
            var dir = Path.Combine(library, "Деревья", Species[k]);
            foreach (var path in new[] { library, Path.Combine(library, "Деревья"), dir })
                if (Directory.CreateDirectory(path).Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Недоступная папка деревьев");
            for (int v = 1; v <= 10; v++)
            {
                bool young = v <= 5;
                int n = (v - 1) % 5 + 1;
                string name = Variant(k, young, n);
                var file = Path.Combine(dir, name + ".litematic");
                if (File.Exists(file)) continue;
                int h = (int)Math.Round(heights[k] * (young ? .5 : 1)) + n - 3;
                int r = Math.Max(2, (int)Math.Round(radii[k] * (young ? .48 : 1)) + n % 3 - 1);
                var bytes = Build(name, wood[k], k, Math.Max(5, h), r, v);
                using var output = new FileStream(file, FileMode.CreateNew);
                output.Write(bytes);
            }
        }
        Store.Atomic(marker, []);
    }
    static byte[] Build(string name, string wood, int kind, int h, int r, int variant = 0)
    {
        var cells = new Dictionary<(int, int, int), string>();
        var rng = new Random(710 + kind + variant * 101);
        bool young = variant is >= 1 and <= 5;
        double phase = variant * 1.71;
        string log = wood + "_log|axis|", leaf = wood + "_leaves|persistent|true";
        int Round(double n) => (int)Math.Round(n);
        void Limb(int x, int y, int z, int u, int v, int w)
        {
            cells[(x, y, z)] = log + "y";
            int n = Math.Max(1, Math.Max(Math.Abs(u - x), Math.Max(Math.Abs(v - y), Math.Abs(w - z))));
            int a = x, b = y, c = z;
            for (int i = 1; i <= n; i++)
            {
                int dx = x + (u - x) * i / n, dy = y + (v - y) * i / n, dz = z + (w - z) * i / n;
                if (a != dx) cells[(a = dx, b, c)] = log + "x";
                if (c != dz) cells[(a, b, c = dz)] = log + "z";
                if (b != dy) cells[(a, b = dy, c)] = log + "y";
            }
        }
        void Crown(int x, int y, int z, int width, int tall)
        {
            for (int i = -width; i <= width; i++) for (int j = -width; j <= width; j++) for (int k = -tall; k <= tall; k++)
                        if ((i * i + j * j) / Math.Pow(width + .35, 2) + k * k / Math.Pow(tall + .35, 2) < .84 + rng.NextDouble() * .35) cells.TryAdd((x + i, y + k, z + j), leaf);
        }
        int thick = young ? 0 : kind switch { 8 => 2, 0 or 4 => 1, _ => 0 };
        int top = kind is 3 or 4 or 7 or 10 ? h : h * 2 / 3;
        int shift = kind is 5 or 7 ? 3 : kind is 1 or 9 ? 1 : 0;
        if (variant != 0 && kind is not (3 or 4 or 10))
        {
            shift = kind is 5 or 7 ? (young ? 1 : 3) + variant % 3 - 1 : variant % 3 - 1;
            if (!young && kind == 0 && variant == 10) thick = 2;
        }
        for (int i = -thick; i <= thick; i++) for (int j = -thick; j <= thick; j++)
            {
                if (i * i + j * j > thick * thick) continue;
                Limb(i, 0, j, i, top / 3, j); Limb(i, top / 3, j, i + shift, top, j);
            }
        if (thick > 0) for (int i = 0; i < 7; i++) Limb(0, 5, 0, Round((thick + 2) * Math.Cos(i * .9)), 0, Round((thick + 2) * Math.Sin(i * .9)));
        if (kind is 3 or 4 or 10)
        {
            for (int y = h - 2; y > (kind == 10 ? 1 : h / 4); y -= young || kind == 10 ? 2 : 3)
            {
                int width = 1 + Round((h - y) * r / (double)h);
                Crown(0, y, 0, width, 2);
                for (int j = 0; j < 6; j++)
                {
                    double a = j * Math.PI / 3 + y + phase;
                    int x = Round(width * Math.Cos(a)), z = Round(width * Math.Sin(a));
                    Limb(0, y + 1, 0, x, y - 1, z); Crown(x, y - 1, z, 1, 1);
                }
            }
            Crown(0, h, 0, 1, 2);
        }
        else if (kind == 7)
        {
            for (int j = 0; j < 10; j++) for (int i = 0; i <= r; i++)
                {
                    double a = j * Math.PI / 5 + phase;
                    int x = shift + Round(i * Math.Cos(a)), z = Round(i * Math.Sin(a)), y = h + Round((young ? 1 : 2) * Math.Sin(i * Math.PI * 1.3 / r)) - i / 4;
                    Crown(x, y, z, 1, 1);
                }
        }
        else
        {
            for (int i = 0; i < (young ? 4 + variant % 3 : 10 + variant % 4); i++)
            {
                double a = i * 2.4 + phase; double len = r * (.63 + rng.NextDouble() * .37);
                int x = shift + Round(len * Math.Cos(a)), z = Round(len * Math.Sin(a));
                if (kind == 5) x += young ? 1 : 2;
                int y = Math.Max(4, h - (kind == 6 ? i % 2 : kind == 2 ? i : i % (young ? 3 : 5)));
                int baseY = Math.Max(1, Math.Min(top, y - 2) - rng.Next(3));
                int midX = (x + shift) / 2, midZ = z / 2;
                int start = shift * Math.Max(0, baseY - top / 3) / (top - top / 3);
                Limb(start, baseY, 0, midX, y - 2, midZ); Limb(midX, y - 2, midZ, x, y, z);
                Crown(x, y, z, young ? 1 + variant % 2 : kind is 2 or 8 ? 2 : 3, kind is 6 or 8 ? 1 : young ? 1 : kind == 2 ? 3 : 2);
                if (kind == 1) for (int j = 0; j < (young ? 3 : 9); j++)
                    {
                        int dx = x + rng.Next(-2, 3), dz = z + rng.Next(-2, 3);
                        for (int k = y; k > Math.Max(1, y - 4 - j % 5); k--) cells.TryAdd((dx, k, dz), leaf);
                    }
            }
            Limb(shift, top, 0, shift, h, 0); Crown(shift, h, 0, young ? 1 : kind == 2 ? 2 : 3, kind == 6 ? 1 : 2);
        }
        return MapPiece.Build(name, cells);
    }
}
