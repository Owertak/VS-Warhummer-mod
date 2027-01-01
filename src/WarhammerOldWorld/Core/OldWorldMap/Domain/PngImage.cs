using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace WarhammerOldWorld.Core.OldWorldMap.Domain;

/// <summary>
/// Найменший потрібний читач PNG: 8 або 16 біт на канал, без палітри й черезрядковості.
/// Свій, бо Bitmap гри обрізає 16 біт висоти до 8, а Domain не залежить від рушія.
/// </summary>
public sealed class PngImage
{
    private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    // Карта 4096x4096 з чотирма каналами: байти замість ushort заощаджують 64 МБ.
    private readonly ushort[]? wide;
    private readonly byte[]? narrow;

    private PngImage(int width, int height, int channels, ushort[]? wide, byte[]? narrow)
        => (Width, Height, Channels, this.wide, this.narrow) = (width, height, channels, wide, narrow);

    public int Width { get; }

    public int Height { get; }

    public int Channels { get; }

    /// <summary>Значення каналу. Координати за краєм притискаються до краю.</summary>
    public ushort this[int x, int y, int channel = 0]
    {
        get
        {
            int at = (Math.Clamp(y, 0, Height - 1) * Width + Math.Clamp(x, 0, Width - 1)) * Channels + channel;
            return narrow is not null ? narrow[at] : wide![at];
        }
    }

    public static PngImage Decode(ReadOnlySpan<byte> png)
    {
        if (!png.StartsWith(Signature)) throw new InvalidDataException("Not a PNG file.");
        int width = 0, height = 0, channels = 0, bytes = 0;
        using var packed = new MemoryStream();
        for (int offset = 8; offset < png.Length;)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(png[offset..]);
            string type = Encoding.ASCII.GetString(png.Slice(offset + 4, 4));
            ReadOnlySpan<byte> body = png.Slice(offset + 8, length);
            offset += length + 12;
            if (type == "IHDR")
            {
                (width, height) = (BinaryPrimitives.ReadInt32BigEndian(body), BinaryPrimitives.ReadInt32BigEndian(body[4..]));
                bytes = body[8] switch { 8 => 1, 16 => 2, _ => throw new InvalidDataException($"Bit depth {body[8]} is not supported.") };
                channels = body[9] switch { 0 => 1, 2 => 3, 4 => 2, 6 => 4, _ => throw new InvalidDataException("Palette PNG is not supported.") };
                if (body[12] != 0) throw new InvalidDataException("Interlaced PNG is not supported.");
            }
            else if (type == "IDAT") packed.Write(body);
            else if (type == "IEND") break;
        }

        packed.Position = 0;
        using var data = new ZLibStream(packed, CompressionMode.Decompress);
        return Unfilter(data, width, height, channels, bytes);
    }

    private static PngImage Unfilter(Stream data, int width, int height, int channels, int bytes)
    {
        int step = channels * bytes, stride = width * step;
        byte[] previous = new byte[stride], row = new byte[stride];
        ushort[]? wide = bytes == 2 ? new ushort[width * height * channels] : null;
        byte[]? narrow = bytes == 1 ? new byte[width * height * channels] : null;
        for (int y = 0; y < height; y++)
        {
            int filter = data.ReadByte();
            data.ReadExactly(row);
            for (int i = 0; i < stride; i++)
            {
                int left = i >= step ? row[i - step] : 0, up = previous[i], corner = i >= step ? previous[i - step] : 0;
                row[i] += (byte)(filter switch { 0 => 0, 1 => left, 2 => up, 3 => (left + up) / 2, 4 => Paeth(left, up, corner), _ => throw new InvalidDataException($"PNG filter {filter} is unknown.") });
            }

            int start = y * width * channels;
            if (narrow is not null) row.CopyTo(narrow, start);
            else for (int i = 0; i < width * channels; i++) wide![start + i] = BinaryPrimitives.ReadUInt16BigEndian(row.AsSpan(i * 2));

            (previous, row) = (row, previous);
        }

        return new PngImage(width, height, channels, wide, narrow);
    }

    private static int Paeth(int left, int up, int corner)
    {
        int p = left + up - corner, a = Math.Abs(p - left), b = Math.Abs(p - up), c = Math.Abs(p - corner);
        return a <= b && a <= c ? left : b <= c ? up : corner;
    }
}
