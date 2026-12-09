using System.IO.Compression;
using System.Runtime.Versioning;

namespace FairyGuiCli.Platform;

/// <summary>
/// 极简 PNG 编码器 — 手工写 PNG（不依赖 System.Drawing，NativeAOT 友好）。
/// 使用 DeflateStream（zlib）压缩 IDAT，CRC32 手工计算。
/// </summary>
[SupportedOSPlatform("windows")]
public static class PngWriter
{
    /// <summary>写 RGBA 像素数据为 PNG 文件</summary>
    public static bool Write(string path, int width, int height, byte[] rgba)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
            WritePng(fs, width, height, rgba);
            return true;
        }
        catch { return false; }
    }

    private static void WritePng(Stream stream, int width, int height, byte[] rgba)
    {
        // PNG 签名
        stream.Write(PngSignature, 0, PngSignature.Length);

        // IHDR
        byte[] ihdr = new byte[13];
        WriteBigEndianInt(ihdr, 0, width);
        WriteBigEndianInt(ihdr, 4, height);
        ihdr[8] = 8;   // bit depth
        ihdr[9] = 6;   // color type: RGBA
        ihdr[10] = 0;  // compression
        ihdr[11] = 0;  // filter
        ihdr[12] = 0;  // interlace
        WriteChunk(stream, "IHDR", ihdr);

        // IDAT（扫描线 + filter byte，然后 deflate 压缩）
        // 每行前加 filter=0 (None)
        int rowBytes = width * 4;
        byte[] raw = new byte[(rowBytes + 1) * height];
        for (int y = 0; y < height; y++)
        {
            raw[y * (rowBytes + 1)] = 0; // filter byte
            Buffer.BlockCopy(rgba, y * rowBytes, raw, y * (rowBytes + 1) + 1, rowBytes);
        }

        byte[] idat = DeflateCompress(raw);
        WriteChunk(stream, "IDAT", idat);

        // IEND
        WriteChunk(stream, "IEND", Array.Empty<byte>());
    }

    private static byte[] DeflateCompress(byte[] data)
    {
        // PNG 的 zlib 格式 = 2字节 zlib header + deflate data + 4字节 adler32
        using var ms = new MemoryStream();
        // zlib header
        ms.WriteByte(0x78);
        ms.WriteByte(0x9C);
        // deflate data
        using (var ds = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true))
        {
            ds.Write(data, 0, data.Length);
        }
        // adler32 checksum
        uint adler = Adler32(data);
        ms.WriteByte((byte)((adler >> 24) & 0xFF));
        ms.WriteByte((byte)((adler >> 16) & 0xFF));
        ms.WriteByte((byte)((adler >> 8) & 0xFF));
        ms.WriteByte((byte)(adler & 0xFF));
        return ms.ToArray();
    }

    private static uint Adler32(byte[] data)
    {
        uint a = 1, b = 0;
        foreach (byte c in data)
        {
            a = (a + c) % 65521;
            b = (b + a) % 65521;
        }
        return (b << 16) | a;
    }

    private static void WriteChunk(Stream stream, string type, byte[] data)
    {
        // length (4B BE)
        WriteBigEndianInt32(stream, data.Length);
        // type
        byte[] typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
        stream.Write(typeBytes, 0, 4);
        // data
        stream.Write(data, 0, data.Length);
        // CRC32 over type+data
        uint crc = Crc32(typeBytes, data);
        WriteBigEndianInt32(stream, (int)crc);
    }

    private static uint Crc32(byte[] type, byte[] data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (byte b in type) crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        foreach (byte b in data) crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFF;
    }

    private static void WriteBigEndianInt(byte[] buf, int offset, int value)
    {
        buf[offset] = (byte)((value >> 24) & 0xFF);
        buf[offset + 1] = (byte)((value >> 16) & 0xFF);
        buf[offset + 2] = (byte)((value >> 8) & 0xFF);
        buf[offset + 3] = (byte)(value & 0xFF);
    }

    private static void WriteBigEndianInt32(Stream s, int value)
    {
        s.WriteByte((byte)((value >> 24) & 0xFF));
        s.WriteByte((byte)((value >> 16) & 0xFF));
        s.WriteByte((byte)((value >> 8) & 0xFF));
        s.WriteByte((byte)(value & 0xFF));
    }

    private static readonly byte[] PngSignature = { 137, 80, 78, 71, 13, 10, 26, 10 };

    private static readonly uint[] CrcTable = BuildCrcTable();

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            table[i] = c;
        }
        return table;
    }
}
