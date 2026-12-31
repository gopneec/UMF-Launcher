using System.Numerics;
sealed partial class ModelView
{
    // Match pixels and edges in model space, including seams between UV islands.
    public sealed class Surface
    {
        readonly int[] mirrors = new int[4096];
        readonly int[,] adjacent = new int[4096, 4];
        public int Mirror(int id) => mirrors[id];
        public Surface(bool slim)
        {
            Array.Fill(mirrors, -1);
            var centers = new Dictionary<(bool outer, int part, int x, int y, int z), int>();
            var edges = new Dictionary<(bool, int, int, int, int), (int id, int side)>();
            foreach (var face in faces.Where(f => f.Slim == slim))
            {
                var c = face.Corners;
                int width = (int)(c[2][3] - c[0][3]), height = (int)(c[2][4] - c[0][4]);
                Vector3 At(int n) => new(c[n][0], c[n][1], c[n][2]);
                var origin = At(0); var dx = (At(1) - origin) / width; var dy = (At(3) - origin) / height;
                (bool, int, int, int, int) Key(Vector3 p) => (face.Outer, face.Part, (int)MathF.Round(p.X * 1000), (int)MathF.Round(p.Y * 1000), (int)MathF.Round(p.Z * 1000));
                for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
                    {
                        int id = ((int)c[0][4] + y) * 64 + (int)c[0][3] + x;
                        var center = origin + dx * (x + .5f) + dy * (y + .5f);
                        centers.Add(Key(center), id);
                        for (int side = 0; side < 4; side++)
                        {
                            var edge = Key(center + (side switch { 0 => dx, 1 => -dx, 2 => dy, _ => -dy }) * .5f);
                            if (edges.Remove(edge, out var pair))
                            {
                                adjacent[id, side] = pair.id; adjacent[pair.id, pair.side] = id;
                            }
                            else edges.Add(edge, (id, side));
                        }
                    }
            }
            if (edges.Count != 0) throw new InvalidDataException("Ошибка граней модели");
            foreach (var (key, id) in centers)
                if (key.part >= 2) mirrors[id] = centers[(key.outer, key.part ^ 1, -key.x, key.y, key.z)];
        }
        public List<int> Region(int seed, Func<int, Color> read)
        {
            var color = read(seed);
            var seen = new bool[4096]; seen[seed] = true;
            var ids = new List<int> { seed };
            for (int i = 0; i < ids.Count; i++) for (int side = 0; side < 4; side++)
                {
                    int next = adjacent[ids[i], side];
                    if (seen[next]) continue;
                    seen[next] = true;
                    var c = read(next);
                    if (c == color || (c.A == 0 && color.A == 0)) ids.Add(next);
                }
            return ids;
        }
    }
    static readonly Lazy<Surface> wideSurface = new(() => new Surface(false)), narrowSurface = new(() => new Surface(true));
    public static Surface SurfaceFor(bool slim) => (slim ? narrowSurface : wideSurface).Value;
}
