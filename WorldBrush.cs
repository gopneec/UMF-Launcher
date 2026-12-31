readonly record struct BrushProfile(int Shape, int Hardness)
{
    public static readonly string[] Names = ["Круг", "Квадрат", "Ромб", "Овал ↔", "Овал ↕", "Облако"];
    public double Distance(double x, double z) => Shape switch
    {
        1 => Math.Max(Math.Abs(x), Math.Abs(z)),
        2 => Math.Abs(x) + Math.Abs(z),
        3 => Math.Sqrt(x * x + 4 * z * z),
        4 => Math.Sqrt(4 * x * x + z * z),
        5 => Math.Sqrt(x * x + z * z) / Petals(Math.Atan2(z, x)),
        _ => Math.Sqrt(x * x + z * z)
    };
    static double Petals(double a) => .82 + .11 * Math.Cos(a * 5) + .07 * Math.Sin(a * 3);
    public double Weight(double d)
    {
        if (d > 1) return 0;
        double edge = Hardness * .01;
        if (d <= edge) return 1;
        double t = (1 - d) / (1 - edge);
        return t * t * (3 - 2 * t);
    }
    public double At(double x, double z, int r) => Weight(Distance(x, z) / r);
}
record WorldBiome(string Name, string Id, int Color)
{
    public override string ToString() => Name;
    // Indices are project IDs. Append only.
    public static readonly WorldBiome[] All = [
    new("Равнины","plains",0xa9cb6f),new("Лес","forest",0x42864a),new("Берёзовый лес","birch_forest",0x81b994),
 new("Тёмный лес","dark_forest",0x235444),new("Тайга","taiga",0x428582),new("Снежные равнины","snowy_plains",0xdceeff),
 new("Пустыня","desert",0xffd376),new("Саванна","savanna",0xc6ac4f),new("Джунгли","jungle",0x59bd39),
 new("Болото","swamp",0x75793c),new("Пустошь","badlands",0xcc693d),new("Луг","meadow",0x86d6af),
 new("Грибные поля","mushroom_fields",0xbb80bb),new("Океан","ocean",0x295ba7),new("Река","river",0x49b8db),new("Пляж","beach",0xece2af)];
}
