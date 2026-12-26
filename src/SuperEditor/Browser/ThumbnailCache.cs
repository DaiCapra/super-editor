using System.Buffers.Binary;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using SuperEditor.Commands;
using SuperEditor.Files;

namespace SuperEditor.Browser;

/// <summary>
/// The small pictures that were made of a project's files, kept in the editor's own folder of the project so that the
/// next start has them at once. Each is called after what it was made of and what made it, so none is ever out of date.
/// Everything here can be deleted at any time, and what can't be read or written is only made again.
/// </summary>
/// <param name="most">How many bytes all of them can have together. The ones that weren't used for longest go first.</param>
public sealed class ThumbnailCache(ProjectFolder project, long most = 100 * 1024 * 1024)
{
    public const string Name = "thumbnails";

    /// <summary>Raise this when pictures are made or kept in another way, so that the old ones aren't used any more.</summary>
    private const int Version = 1;

    private const int SumSize = SHA256.HashSizeInBytes;
    private const int HeaderSize = SumSize + 8;

    private static readonly string Editor =
        typeof(ThumbnailCache).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";

    private readonly string _folder = Path.Combine(project.Root, StateFolder.Name, Name);
    private bool _trimmed;

    /// <summary>What a picture is called.</summary>
    /// <param name="what">What kind of picture it is.</param>
    /// <param name="hash">The hash of what it was made of.</param>
    public static string KeyOf(string what, string hash) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{what} {hash} {ThumbnailMaker.Side} {Version} {Editor}")));

    /// <summary>The picture of this name, or null when there's none or its file is broken.</summary>
    public ThumbnailPixels? Read(string key)
    {
        if (!_trimmed)
        {
            _trimmed = true;
            TextFiles.Try(Trim);
        }

        string file = FileOf(key);
        byte[] bytes = [];
        if (!File.Exists(file) || !TextFiles.Try(() => bytes = File.ReadAllBytes(file)))
        {
            return null;
        }

        // The sum in front is of all the rest, so what it fits is whole.
        if (bytes.Length < HeaderSize || !SHA256.HashData(bytes.AsSpan(SumSize)).AsSpan().SequenceEqual(bytes.AsSpan(0, SumSize)))
        {
            return null;
        }

        // Its time says when it was last used, to the day.
        if (DateTime.UtcNow - File.GetLastWriteTimeUtc(file) > TimeSpan.FromDays(1))
        {
            TextFiles.Try(() => File.SetLastWriteTimeUtc(file, DateTime.UtcNow));
        }

        int width = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(SumSize));
        int height = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(SumSize + 4));
        byte[] pixels = new byte[width * height * 4];
        using var packed = new DeflateStream(new MemoryStream(bytes, HeaderSize, bytes.Length - HeaderSize), CompressionMode.Decompress);
        packed.ReadExactly(pixels);
        return new ThumbnailPixels(width, height, pixels);
    }

    /// <summary>Keeps a picture. It goes through a file of another name, so another editor never finds half of it.</summary>
    public void Write(string key, ThumbnailPixels picture)
    {
        var bytes = new MemoryStream();
        bytes.Write(new byte[SumSize]);
        using (var writer = new BinaryWriter(bytes, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(picture.Width);
            writer.Write(picture.Height);
        }

        using (var packed = new DeflateStream(bytes, CompressionLevel.Fastest, leaveOpen: true))
        {
            packed.Write(picture.Rgba);
        }

        byte[] all = bytes.ToArray();
        SHA256.HashData(all.AsSpan(SumSize), all);
        string temporary = $"{FileOf(key)}.{Guid.NewGuid():N}.tmp";
        if (!TextFiles.Try(() =>
            {
                MakeFolder();
                File.WriteAllBytes(temporary, all);
                File.Move(temporary, FileOf(key), overwrite: true);
            }))
        {
            TextFiles.Try(() => File.Delete(temporary));
        }
    }

    private string FileOf(string key) => Path.Combine(_folder, key);

    /// <summary>
    /// Makes the folder for the pictures. When the editor's own folder isn't there yet either, that's made under another
    /// name with its <c>.gitignore</c> in it and moved into place whole. A command that locks the project at the same
    /// moment then finds either no folder or all of it, and the two never write the same file.
    /// </summary>
    private void MakeFolder()
    {
        string state = Path.Combine(project.Root, StateFolder.Name);
        if (!Directory.Exists(project.Root))
        {
            throw new DirectoryNotFoundException($"There's no folder {project.Root}.");
        }

        if (!Directory.Exists(state))
        {
            string made = $"{state}.{Guid.NewGuid():N}";
            Directory.CreateDirectory(made);
            File.WriteAllText(Path.Combine(made, ".gitignore"), "*\n");
            if (!TextFiles.Try(() => Directory.Move(made, state)))
            {
                Directory.Delete(made, recursive: true);
            }
        }

        // When neither could be made, there's nowhere that git leaves alone, and a picture less is no loss.
        if (Directory.Exists(state))
        {
            Directory.CreateDirectory(_folder);
        }
    }

    /// <summary>Deletes the pictures that weren't used for longest while all together are too big, and what a stopped editor left half written with them.</summary>
    private void Trim()
    {
        if (!Directory.Exists(_folder))
        {
            return;
        }

        long size = 0;
        foreach (var file in new DirectoryInfo(_folder).EnumerateFiles().OrderByDescending(file => file.LastWriteTimeUtc))
        {
            size += file.Length;
            if (size > most)
            {
                TextFiles.Try(file.Delete);
            }
        }
    }
}
