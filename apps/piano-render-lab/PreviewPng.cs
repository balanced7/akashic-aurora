using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Arsenal.Piano.RenderLab;

internal static class PreviewPng
{
    // An SDR inspection copy only. Reinhard + sRGB encoding; never display this
    // image as evidence of actual HDR monitor brightness or gamut.
    public static unsafe void Save(string path, Half* data, ulong offset, uint pitch, int width, int height)
    {
        using var file = File.Create(path); file.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        byte[] header = new byte[13]; BinaryPrimitives.WriteInt32BigEndian(header, width); BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height); header[8] = 8; header[9] = 2;
        Chunk(file, "IHDR", header);
        using var compressed = new MemoryStream();
        using (var zip = new ZLibStream(compressed, CompressionLevel.Fastest, true))
        {
            byte[] row = new byte[1 + width * 3];
            for (int y = 0; y < height; y++)
            {
                var source = (Half*)((byte*)data + offset + y * pitch);
                for (int x = 0; x < width; x++) for (int c = 0; c < 3; c++)
                {
                    float v = Math.Max(0, (float)source[x * 4 + c]); v = v / (1 + v);
                    v = v <= .0031308f ? v * 12.92f : 1.055f * MathF.Pow(v, 1 / 2.4f) - .055f;
                    row[1 + x * 3 + c] = (byte)Math.Clamp((int)MathF.Round(v * 255), 0, 255);
                }
                zip.Write(row);
            }
        }
        Chunk(file, "IDAT", compressed.ToArray()); Chunk(file, "IEND", []);
    }
    static void Chunk(Stream stream, string type, byte[] data)
    {
        Span<byte> word = stackalloc byte[4]; BinaryPrimitives.WriteInt32BigEndian(word, data.Length); stream.Write(word);
        byte[] name = Encoding.ASCII.GetBytes(type); stream.Write(name); stream.Write(data);
        uint crc = uint.MaxValue;
        void Feed(byte b) { crc ^= b; for (int bit = 0; bit < 8; bit++) crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xedb88320u : 0u); }
        foreach (byte b in name) Feed(b); foreach (byte b in data) Feed(b);
        BinaryPrimitives.WriteUInt32BigEndian(word, ~crc); stream.Write(word);
    }
}
