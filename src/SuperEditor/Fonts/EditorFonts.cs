using System.Buffers.Binary;
using System.Text;
using Super;
using Super.Ui;

namespace SuperEditor.Fonts;

/// <summary>
/// The editor's typefaces, which are built into it: IBM Plex Sans for what's read, IBM Plex Mono for the log, and
/// Space Grotesk for titles.
/// </summary>
public static class EditorFonts
{
    // How tall a line is, for letters of size 1.
    private const float LineHeight = 1.15f;

    private static readonly Content Files = new(new FontFiles());

    /// <summary>What everything is written in, unless it says otherwise. The whole window has it.</summary>
    public static GameFont Body { get; } = Files.Fonts.Font("IBMPlexSans-Regular.ttf", bold: "IBMPlexSans-SemiBold.ttf");

    /// <summary>What the log's lines are written in. Its letters are all equally wide, so what's printed in columns lines up.</summary>
    public static GameFont Mono { get; } = Files.Fonts.Font("IBMPlexMono-Regular.ttf");

    /// <summary>What the names of panels, of their parts and of what they show are written in. It's always bold.</summary>
    public static GameFont Titles { get; } = Files.Fonts.Font("SpaceGrotesk-Bold.ttf");

    /// <summary>Makes a text a title of this size.</summary>
    public static UiView AsTitle(this UiView text, float size) => text.Font(Titles).FontSize(size).Weight(FontWeight.SemiBold);

    /// <summary>Reads a file that's built into the editor.</summary>
    public static byte[] ReadBuiltIn(string name)
    {
        using var stream = typeof(EditorFonts).Assembly.GetManifestResourceStream(name)
            ?? throw new FileNotFoundException($"{name} isn't built into the editor.");
        byte[] bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    /// <summary>
    /// Has a font's letters be the size that's asked for, with the capitals in the middle of the line. Super fits a
    /// font's ascent and descent into the size, so letters of size 13 come out at 10 or 11 pixels, and each font's at
    /// another size. This makes the two add up to exactly 1 and puts the rest of the line in the gap after them. Only
    /// what's in memory changes, not the font's file.
    /// </summary>
    private static void Measure(Span<byte> font)
    {
        var head = Table(font, "head");
        var hhea = Table(font, "hhea");
        var os2 = Table(font, "OS/2");
        float unitsPerEm = BinaryPrimitives.ReadUInt16BigEndian(head[18..]);
        float capitals = BinaryPrimitives.ReadInt16BigEndian(os2[88..]);

        short ascent = (short)MathF.Round((LineHeight * unitsPerEm + capitals) / 2f);
        BinaryPrimitives.WriteInt16BigEndian(hhea[4..], ascent);
        BinaryPrimitives.WriteInt16BigEndian(hhea[6..], (short)(ascent - unitsPerEm));
        BinaryPrimitives.WriteInt16BigEndian(hhea[8..], (short)MathF.Round((LineHeight - 1f) * unitsPerEm));
    }

    /// <summary>One of the tables a font file is made of, which the list at its start gives the places of.</summary>
    private static Span<byte> Table(Span<byte> font, string tag)
    {
        int count = BinaryPrimitives.ReadUInt16BigEndian(font[4..]);
        for (int i = 0; i < count; i++)
        {
            var entry = font.Slice(12 + i * 16, 16);
            if (Encoding.ASCII.GetString(entry[..4]) == tag)
            {
                return font[(int)BinaryPrimitives.ReadUInt32BigEndian(entry[8..])..];
            }
        }

        throw new InvalidDataException($"The font has no {tag} table.");
    }

    /// <summary>The fonts, as Super reads a game's own fonts from its content.</summary>
    private sealed class FontFiles : IContentFiles
    {
        public ContentKind? KindOf(string name) => name.EndsWith(".ttf", StringComparison.Ordinal) ? ContentKind.Data : null;

        public IReadOnlyList<string>? List(string folder) => null;

        public byte[] Read(string name)
        {
            byte[] font = ReadBuiltIn(name);
            Measure(font);
            return font;
        }
    }
}
