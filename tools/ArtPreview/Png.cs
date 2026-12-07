// 把 Pix 存成 PNG（不依賴其他套件）。
using System;
using System.IO;
using System.IO.Compression;
using BorderLord.App;

static class Png
{
    static readonly uint[] crcTable = MakeTable();
    static uint[] MakeTable()
    {
        var t = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            t[n] = c;
        }
        return t;
    }

    static void Chunk(Stream s, string type, byte[] data)
    {
        var len = BitConverter.GetBytes(data.Length);
        Array.Reverse(len);
        s.Write(len);
        var td = new byte[4 + data.Length];
        for (int i = 0; i < 4; i++) td[i] = (byte)type[i];
        Array.Copy(data, 0, td, 4, data.Length);
        s.Write(td);
        uint c = 0xFFFFFFFFu;
        foreach (var b in td) c = crcTable[(c ^ b) & 0xFF] ^ (c >> 8);
        var crc = BitConverter.GetBytes(c ^ 0xFFFFFFFFu);
        Array.Reverse(crc);
        s.Write(crc);
    }

    public static void Save(Pix p, string path, int scale = 1)
    {
        int w = p.W * scale, h = p.H * scale;
        var raw = new MemoryStream();
        for (int y = 0; y < h; y++)
        {
            raw.WriteByte(0);
            for (int x = 0; x < w; x++)
            {
                var c = p.Get(x / scale, y / scale);
                raw.WriteByte(c.r); raw.WriteByte(c.g); raw.WriteByte(c.b); raw.WriteByte(c.a);
            }
        }
        var z = new MemoryStream();
        using (var zs = new ZLibStream(z, CompressionLevel.Optimal, true)) zs.Write(raw.ToArray());
        using var f = File.Create(path);
        f.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var ihdr = new byte[13];
        void Be(int v, int o) { ihdr[o] = (byte)(v >> 24); ihdr[o + 1] = (byte)(v >> 16); ihdr[o + 2] = (byte)(v >> 8); ihdr[o + 3] = (byte)v; }
        Be(w, 0); Be(h, 4);
        ihdr[8] = 8; ihdr[9] = 6;
        Chunk(f, "IHDR", ihdr);
        Chunk(f, "IDAT", z.ToArray());
        Chunk(f, "IEND", new byte[0]);
    }
}
