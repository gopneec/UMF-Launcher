using System.Buffers.Binary;
using System.Text;
using NCompound = System.Collections.Generic.Dictionary<string, object>;

// Big-endian Java NBT. Read only bounded schematic/project data, never extract files.
static class MapNBT
{
    internal static string Str(BinaryReader r)
    {
        int count = BinaryPrimitives.ReverseEndianness(r.ReadUInt16());
        return Encoding.UTF8.GetString(r.ReadBytes(count));
    }
    public static NCompound Read(Stream stream)
    {
        using var r = new BinaryReader(stream, Encoding.UTF8, true);
        int budget = 1500000;
        int I() => BinaryPrimitives.ReverseEndianness(r.ReadInt32());
        long L() => BinaryPrimitives.ReverseEndianness(r.ReadInt64());
        int Length(int limit) { int n = I(); if (n < 0 || n > limit) throw new InvalidDataException("Слишком большой массив NBT"); return n; }
        object ReadValue(byte type, int depth)
        {
            if (depth > 40 || --budget < 0) throw new InvalidDataException("Слишком сложная схема");
            switch (type)
            {
                case 1: return r.ReadByte();
                case 2: return BinaryPrimitives.ReverseEndianness(r.ReadInt16());
                case 3: return I();
                case 4: return L();
                case 5: return BitConverter.Int32BitsToSingle(I());
                case 6: return BitConverter.Int64BitsToDouble(L());
                case 7: return r.ReadBytes(Length(33554432));
                case 8: return Str(r);
                case 9:
                    {
                        byte tag = r.ReadByte(); int n = Length(500000);
                        List<object> list = new();
                        for (int i = 0; i < n; i++) list.Add(ReadValue(tag, depth + 1));
                        return list;
                    }
                case 10:
                    {
                        NCompound obj = new(); byte tag;
                        while ((tag = r.ReadByte()) != 0) { var key = Str(r); obj[key] = ReadValue(tag, depth + 1); }
                        return obj;
                    }
                case 11: { int n = Length(4194304); var arr = new int[n]; for (int i = 0; i < n; i++) arr[i] = I(); return arr; }
                case 12: { int n = Length(4194304); var arr = new long[n]; for (int i = 0; i < n; i++) arr[i] = L(); return arr; }
                default: throw new InvalidDataException("Неизвестный тег NBT");
            }
        }
        if (r.ReadByte() != 10) throw new InvalidDataException("Ожидался файл NBT");
        Str(r); return (NCompound)ReadValue(10, 0);
    }
    public static NCompound ReadZip(byte[] bytes)
    {
        using var compressed = new MemoryStream(bytes);
        using var gzip = new GZipStream(compressed, CompressionMode.Decompress);
        using var stream = new MemoryStream();
        var buffer = new byte[65536]; int n;
        while ((n = gzip.Read(buffer)) > 0) { if (stream.Length + n > 64 * 1024 * 1024) throw new InvalidDataException("NBT больше 64 МБ"); stream.Write(buffer, 0, n); }
        stream.Position = 0; return Read(stream);
    }
    public static byte[] Zip(NCompound obj)
    {
        using var s = new MemoryStream();
        using (var z = new GZipStream(s, CompressionLevel.Fastest, true)) Write(z, obj);
        return s.ToArray();
    }
    public static void Write(Stream stream, NCompound obj)
    {
        using var w = new BinaryWriter(stream, Encoding.UTF8, true);
        void I(int value) => w.Write(BinaryPrimitives.ReverseEndianness(value));
        void L(long value) => w.Write(BinaryPrimitives.ReverseEndianness(value));
        void Text(string s) { int length = Encoding.UTF8.GetByteCount(s); w.Write(BinaryPrimitives.ReverseEndianness(checked((ushort)length))); Span<byte> buffer = length < 512 ? stackalloc byte[length] : new byte[length]; Encoding.UTF8.GetBytes(s, buffer); w.Write(buffer); }
        byte Type(object value) => value switch { byte => 1, short => 2, int => 3, long => 4, float => 5, double => 6, byte[] => 7, string => 8, int[] => 11, long[] => 12, NCompound => 10, System.Collections.IList => 9, _ => throw new InvalidDataException() };
        void Value(object value)
        {
            switch (value)
            {
                case byte b: w.Write(b); break;
                case short s: w.Write(BinaryPrimitives.ReverseEndianness(s)); break;
                case int i: I(i); break;
                case long l: L(l); break;
                case float f: I(BitConverter.SingleToInt32Bits(f)); break;
                case double d: L(BitConverter.DoubleToInt64Bits(d)); break;
                case byte[] a: I(a.Length); w.Write(a); break;
                case int[] a: I(a.Length); foreach (var x in a) I(x); break;
                case long[] a: I(a.Length); foreach (var x in a) L(x); break;
                case string t: Text(t); break;
                case NCompound c: foreach (var (key, v) in c) { w.Write(Type(v)); Text(key); Value(v); } w.Write((byte)0); break;
                case System.Collections.IList list: w.Write(list.Count == 0 ? (byte)0 : Type(list[0]!)); I(list.Count); foreach (var x in list) Value(x!); break;
            }
        }
        w.Write((byte)10); Text(""); Value(obj);
    }
}
