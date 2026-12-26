using System.Numerics;

namespace SuperEditor.Browser;

/// <summary>A small picture before it's on the screen.</summary>
/// <param name="Rgba">Rows from the top, four bytes a pixel, in sRGB with straight alpha.</param>
public sealed record ThumbnailPixels(int Width, int Height, byte[] Rgba)
{
    private static readonly float[] Linear =
    [
        .. Enumerable.Range(0, 256).Select(value => value / 255f).Select(value => value <= 0.04045f ? value / 12.92f : MathF.Pow((value + 0.055f) / 1.055f, 2.4f)),
    ];

    /// <summary>How much light a byte of a colour stands for, from 0 to 1.</summary>
    public static float ToLight(byte value) => Linear[value];

    /// <summary>The byte of a colour that stands for this much light.</summary>
    public static byte FromLight(float light) =>
        ToByte(light <= 0.0031308f ? light * 12.92f : 1.055f * MathF.Pow(light, 1f / 2.4f) - 0.055f);

    public static byte ToByte(float value) => (byte)MathF.Round(Math.Clamp(value, 0f, 1f) * 255f);

    /// <summary>
    /// The picture in its own shape, no wider or taller than this. Each pixel is the average of all those it's made from,
    /// by how much light they are and how solid, so fine lines stay even and nothing bleeds in from clear parts. A
    /// smaller picture stays as it is.
    /// </summary>
    public ThumbnailPixels Fit(int side)
    {
        int longest = Math.Max(Width, Height);
        if (longest <= side)
        {
            return this;
        }

        int width = Math.Max(1, (int)MathF.Round((float)Width * side / longest));
        int height = Math.Max(1, (int)MathF.Round((float)Height * side / longest));
        var columns = Shares(Width, width);
        var rows = Shares(Height, height);
        byte[] small = new byte[width * height * 4];
        var sums = new Vector4[width];
        for (int y = 0; y < height; y++)
        {
            Array.Clear(sums);
            for (int row = 0; row < rows[y].Weights.Length; row++)
            {
                AddRow((rows[y].First + row) * Width * 4, rows[y].Weights[row], columns, sums);
            }

            for (int x = 0; x < width; x++)
            {
                var sum = sums[x];
                int at = (y * width + x) * 4;
                if (sum.W > 0f)
                {
                    small[at] = FromLight(sum.X / sum.W);
                    small[at + 1] = FromLight(sum.Y / sum.W);
                    small[at + 2] = FromLight(sum.Z / sum.W);
                    small[at + 3] = ToByte(sum.W);
                }
            }
        }

        return new ThumbnailPixels(width, height, small);
    }

    /// <summary>Adds a row of the picture to the sums of a row of the small one.</summary>
    private void AddRow(int start, float weight, (int First, float[] Weights)[] columns, Vector4[] sums)
    {
        for (int x = 0; x < columns.Length; x++)
        {
            var (first, weights) = columns[x];
            var sum = Vector4.Zero;
            int at = start + first * 4;
            foreach (float share in weights)
            {
                float solid = Rgba[at + 3] / 255f * share;
                sum += new Vector4(Linear[Rgba[at]], Linear[Rgba[at + 1]], Linear[Rgba[at + 2]], 1f) * solid;
                at += 4;
            }

            sums[x] += sum * weight;
        }
    }

    /// <summary>For each of the fewer pixels along a side, the first of those it's made from and the share each has in it.</summary>
    private static (int First, float[] Weights)[] Shares(int from, int to)
    {
        double step = (double)from / to;
        return
        [
            .. Enumerable.Range(0, to).Select(i =>
            {
                double start = i * step;
                double end = Math.Min(from, start + step);
                int first = (int)start;
                int last = Math.Min(from, (int)Math.Ceiling(end));
                return (first, Enumerable.Range(first, last - first).Select(at => (float)((Math.Min(at + 1, end) - Math.Max(at, start)) / (end - start))).ToArray());
            }),
        ];
    }
}
