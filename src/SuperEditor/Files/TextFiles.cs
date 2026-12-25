using System.Text;

namespace SuperEditor.Files;

/// <summary>Reads and writes a project's text files the way the editor always does.</summary>
public static class TextFiles
{
    /// <summary>
    /// How many times a file is put in its place before the write gives up, a second in all. A virus scanner or an
    /// indexer has a file that was just changed open for a moment, and a save shouldn't fail for that.
    /// </summary>
    private const int Tries = 40;
    private static readonly TimeSpan BetweenTries = TimeSpan.FromMilliseconds(25);
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Whether this is what the system throws when it can't read or write a file.</summary>
    public static bool IsFailure(Exception e) => e is IOException or UnauthorizedAccessException;

    /// <summary>Does something with files, and says whether the system could.</summary>
    public static bool Try(Action act)
    {
        try
        {
            act();
            return true;
        }
        catch (Exception e) when (IsFailure(e))
        {
            return false;
        }
    }

    /// <summary>The file's text, without the byte order mark some editors put first.</summary>
    /// <exception cref="IOException">
    /// The file can't be read, or isn't UTF-8. Reading it anyway would lose the letters that aren't, and the next write
    /// would lose them from the file.
    /// </exception>
    public static string Read(string file)
    {
        byte[] bytes = File.ReadAllBytes(file);
        try
        {
            return Utf8.GetString(WithoutByteOrderMark(bytes));
        }
        catch (DecoderFallbackException e)
        {
            throw new IOException($"{Path.GetFileName(file)} isn't UTF-8 text. Save it as UTF-8 in a text editor first.", e);
        }
    }

    /// <summary>A file's bytes without the byte order mark some editors put first.</summary>
    public static ReadOnlySpan<byte> WithoutByteOrderMark(ReadOnlySpan<byte> utf8) =>
        utf8.StartsWith(Encoding.UTF8.Preamble) ? utf8[Encoding.UTF8.Preamble.Length..] : utf8;

    /// <summary>
    /// Writes a file's text through a temporary file beside it that is moved into place, so the file is never left half
    /// written. A file that had a byte order mark keeps it. A folder that isn't there yet is made.
    /// </summary>
    /// <remarks>
    /// Windows won't replace a file that another program has open. A running game opens these files for an instant each
    /// time they change, so the move is tried for a second before the system's own error is thrown.
    /// </remarks>
    public static void Write(string file, string text)
    {
        file = Path.GetFullPath(file);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);

        // The name doesn't end as the file's does, so nothing that looks for files of its kind finds this one.
        string temporary = $"{file}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
            {
                if (HasByteOrderMark(file))
                {
                    stream.Write(Encoding.UTF8.Preamble);
                }

                stream.Write(Encoding.UTF8.GetBytes(text));

                // On the disk before it takes the file's place, so a power cut can't leave the name on an empty file.
                stream.Flush(flushToDisk: true);
            }

            MoveIntoPlace(temporary, file);
        }
        catch
        {
            // Why the write failed says more than why this would.
            Try(() => File.Delete(temporary));
            throw;
        }
    }

    private static bool HasByteOrderMark(string file)
    {
        if (!File.Exists(file))
        {
            return false;
        }

        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        Span<byte> first = stackalloc byte[Encoding.UTF8.Preamble.Length];
        return stream.ReadAtLeast(first, first.Length, throwOnEndOfStream: false) == first.Length && first.SequenceEqual(Encoding.UTF8.Preamble);
    }

    private static void MoveIntoPlace(string temporary, string file)
    {
        for (int tries = 1; tries < Tries; tries++)
        {
            if (Try(() => File.Move(temporary, file, overwrite: true)))
            {
                return;
            }

            Thread.Sleep(BetweenTries);
        }

        // The last try says why it failed.
        File.Move(temporary, file, overwrite: true);
    }
}
