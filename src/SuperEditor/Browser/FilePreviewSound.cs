using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using NLayer;
using NVorbis;
using Super;

namespace SuperEditor.Browser;

/// <summary>
/// Plays the selected sound once, and stops it when asked, when another file is selected or when the files are put away.
/// It plays as music does, as that's the one thing Super can stop. Music starts over at its end, so this stops it there.
/// </summary>
internal sealed class FilePreviewSound(ContentBrowser files, Content content, Audio audio)
{
    /// <summary>How long a sound takes to fade when it stops, in seconds. Cutting it off would click.</summary>
    private const float Fade = 0.03f;

    private readonly FilePreviewReading<SoundFile> _file = new(SoundFile.Read);

    /// <summary>Every sound that was played, by its content. Super keeps a sound it has read until the editor closes, so none is read twice.</summary>
    private readonly Dictionary<string, Task<SoundRef>> _sounds = [];

    /// <summary>
    /// Held while Super reads a sound. That's done in the background, as a long one takes a while, and Super keeps its
    /// sounds in a list that only one thread may add to. Nothing else in the editor adds to it.
    /// </summary>
    private readonly Lock _adding = new();

    private Task<SoundRef>? _playing;

    /// <summary>When the sound was first heard, or null before that.</summary>
    private double? _since;
    private string? _refused;

    /// <summary>Whether the sound plays, or is about to.</summary>
    public bool Playing => _playing is not null;

    /// <summary>Follows the selected sound, or none.</summary>
    public void Update((ContentItem Item, string File)? selected)
    {
        if (_file.Follow(selected))
        {
            Stop();
            _refused = null;
        }

        if (_playing is not { IsCompleted: true } sound)
        {
            return;
        }

        double length = _file.Value!.Seconds;
        if (!sound.IsCompletedSuccessfully)
        {
            _refused = sound.Exception?.InnerException?.Message;
            _playing = null;
        }
        else if (_since is not { } since)
        {
            audio.Music(sound.Result, 0f);
            _since = files.Seconds;
        }
        else if (files.Seconds - since >= length - FadeOf(length))
        {
            Stop();
        }
    }

    /// <summary>Plays the sound from its start, or stops it.</summary>
    public void Toggle()
    {
        if (Playing)
        {
            Stop();
        }
        else if (_file.Value is { } file)
        {
            if (!_sounds.TryGetValue(file.Key, out _playing))
            {
                _sounds[file.Key] = _playing = Task.Run(() =>
                {
                    lock (_adding)
                    {
                        return content.Sounds.Decode(file.Bytes, file.Name);
                    }
                });
            }
        }
    }

    public FileLooks Look(ContentItem item) =>
        !_file.Has(item) ? default : new FileLooks(Fact: _file.Value is { } file ? Length(file.Seconds) : null, Note: _file.Problem ?? _refused);

    private void Stop()
    {
        if (_since is not null)
        {
            audio.Music(null, FadeOf(_file.Value?.Seconds ?? Fade));
        }

        _playing = null;
        _since = null;
    }

    /// <summary>A very short sound fades faster, as it would be over before it's heard otherwise.</summary>
    private static float FadeOf(double seconds) => MathF.Min(Fade, (float)seconds * 0.1f);

    /// <summary>A length to read at a glance, such as <c>0.8 seconds</c> or <c>3:25</c>.</summary>
    private static string Length(double seconds) => seconds < 59.95
        ? string.Create(CultureInfo.InvariantCulture, $"{seconds:0.0#} seconds")
        : string.Create(CultureInfo.InvariantCulture, $"{(int)Math.Round(seconds) / 60}:{(int)Math.Round(seconds) % 60:00}");
}

/// <summary>A sound's file as it was read.</summary>
/// <param name="Key">The same for two files with the same content of the same kind.</param>
/// <param name="Seconds">How long it plays.</param>
internal sealed record SoundFile(string Name, byte[] Bytes, string Key, double Seconds)
{
    public static SoundFile Read(string name, string file)
    {
        byte[] bytes = File.ReadAllBytes(file);
        string kind = Path.GetExtension(name).ToLowerInvariant();
        double seconds;
        try
        {
            seconds = SecondsOf(bytes, kind);
        }
        catch (Exception e)
        {
            // What the decoders throw for a file that isn't theirs says nothing to a person.
            throw new InvalidDataException($"{name} isn't a sound this can read. Use WAV, OGG or MP3.", e);
        }

        return seconds > 0
            ? new SoundFile(name, bytes, kind + Convert.ToHexStringLower(SHA256.HashData(bytes)), seconds)
            : throw new InvalidDataException($"There's nothing to hear in {name}.");
    }

    /// <summary>How long a sound plays. Super knows it, but doesn't say. These are the decoders it uses itself.</summary>
    private static double SecondsOf(byte[] bytes, string kind)
    {
        switch (kind)
        {
            case ".ogg":
                using (var ogg = new VorbisReader(new MemoryStream(bytes)))
                {
                    return ogg.TotalTime.TotalSeconds;
                }

            case ".mp3":
                using (var mp3 = new MpegFile(new MemoryStream(bytes)))
                {
                    return mp3.Duration.TotalSeconds;
                }

            default:
                return SecondsOfWav(bytes);
        }
    }

    /// <summary>A WAV file is chunks, each with a name and a size: one says how many bytes a second takes, and one has the sound.</summary>
    private static double SecondsOfWav(ReadOnlySpan<byte> bytes)
    {
        if (!bytes.StartsWith("RIFF"u8) || !bytes[8..].StartsWith("WAVE"u8))
        {
            throw new InvalidDataException();
        }

        uint bytesASecond = 0;
        var rest = bytes[12..];
        while (true)
        {
            uint size = BinaryPrimitives.ReadUInt32LittleEndian(rest[4..]);
            if (rest.StartsWith("fmt "u8))
            {
                bytesASecond = BinaryPrimitives.ReadUInt32LittleEndian(rest[16..]);
            }
            else if (rest.StartsWith("data"u8))
            {
                return bytesASecond > 0 ? Math.Min(size, rest.Length - 8) / (double)bytesASecond : throw new InvalidDataException();
            }

            rest = rest[(int)(8 + size + (size & 1))..];
        }
    }
}
