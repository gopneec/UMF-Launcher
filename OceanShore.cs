// The editable rectangle stays at (0,0). A continuous perimeter lets the
// smoothing kernel cross corners without treating them as four separate ends.
sealed class OceanShore
{
    readonly Landscape map;
    readonly int w, l, length, shelf, descent;
    readonly int[] sums;
    public readonly int Chunks;
    public OceanShore(Landscape map)
    {
        this.map = map;
        w = map.W - 1; l = map.L - 1;
        length = 2 * (w + l);
        sums = new int[length * 3 + 1];
        int peak = map.Sea;
        for (int i = 0; i < length * 3; i++)
        {
            int p = i % length;
            int h = p < w ? map.At(p, 0) : p < w + l ? map.At(w, p - w)
                : p < 2 * w + l ? map.At(2 * w + l - p, l) : map.At(0, length - p);
            sums[i + 1] = sums[i] + h;
            peak = Math.Max(peak, h);
        }
        shelf = Math.Max(-63, map.Sea - 4);
        descent = Math.Max(24, map.Sea + 64);
        Chunks = (int)Math.Ceiling((Width(peak, 1) + descent + 2) / 16);
    }

    static double Ease(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }
    double Width(double h, double noise) =>
        54 + 26 * noise + Math.Max(0, h - map.Sea) * 1.3;

    double Edge(int x, int z, double distance)
    {
        int p = length + (z == 0 ? x : x == w ? w + z :
            z == l ? 2 * w + l - x : length - z);
        double radius = Math.Min(64, (distance - 1) * .55);
        int r = (int)radius;
        double Mean(int n) => (sums[p + n + 1] - sums[p - n]) / (2.0 * n + 1);
        return Mean(r) + (Mean(r + 1) - Mean(r)) * (radius - r);
    }
    public int Height(int x, int z)
    {
        int u = Math.Clamp(x, 0, w), v = Math.Clamp(z, 0, l);
        int dx = x - u, dz = z - v;
        if (dx == 0 && dz == 0) return map.At(x, z);
        double d = Math.Sqrt(dx * dx + dz * dz);
        double h = Edge(u, v, d);
        double noise = .69 * map.Noise(x / 46.0, z / 46.0)
                     + .23 * map.Noise(x / 18.0, z / 18.0)
                     + .08 * map.Noise(x / 7.0, z / 7.0);
        double width = Width(h, noise);
        double shallow = Math.Min(h, shelf);
        // Keep the deep slope independent of the beach wiggles on tall cliffs.
        double beach = h + (shallow - h) * Ease((d - 1) / width);
        double depth = Ease((d - width) / descent);
        return (int)Math.Round(beach + (-64 - beach) * depth);
    }
}
