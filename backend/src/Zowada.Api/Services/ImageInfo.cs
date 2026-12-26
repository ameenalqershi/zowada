namespace Zowada.Api.Services;

/// <summary>Reads the type and size of a picture from its own bytes; the file name and the browser's word are never trusted.</summary>
public static class ImageInfo
{
    public static (string Ext, int Width, int Height)? Read(ReadOnlySpan<byte> b)
    {
        if (b.Length > 32 && b[..8].SequenceEqual((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) return ("png", Be32(b[16..]), Be32(b[20..]));
        if (b.Length > 32 && b[..4].SequenceEqual("RIFF"u8) && b.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            var k = b.Slice(12, 4);
            if (k.SequenceEqual("VP8X"u8)) return ("webp", 1 + (b[24] | b[25] << 8 | b[26] << 16), 1 + (b[27] | b[28] << 8 | b[29] << 16));
            if (k.SequenceEqual("VP8L"u8)) { var v = b[21] | b[22] << 8 | b[23] << 16 | b[24] << 24; return ("webp", 1 + (v & 0x3FFF), 1 + (v >> 14 & 0x3FFF)); }
            if (k.SequenceEqual("VP8 "u8)) return ("webp", (b[26] | b[27] << 8) & 0x3FFF, (b[28] | b[29] << 8) & 0x3FFF);
            return null;
        }
        if (b.Length < 4 || b[0] != 0xFF || b[1] != 0xD8) return null;
        for (var i = 2; i + 9 < b.Length;)
        {
            if (b[i] != 0xFF) return null;
            var m = b[i + 1];
            if (m == 0xFF) { i++; continue; }
            if (m is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC)) return ("jpg", b[i + 7] << 8 | b[i + 8], b[i + 5] << 8 | b[i + 6]);
            i += 2 + (b[i + 2] << 8 | b[i + 3]);
        }
        return null;
    }
    private static int Be32(ReadOnlySpan<byte> b) => b[0] << 24 | b[1] << 16 | b[2] << 8 | b[3];
}
