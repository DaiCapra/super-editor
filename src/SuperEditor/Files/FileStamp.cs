namespace SuperEditor.Files;

/// <summary>When a file was last written and how long it is, which together say whether it changed.</summary>
internal readonly record struct FileStamp(DateTime Written, long Length)
{
    public static FileStamp Missing { get; } = new(default, -1);

    /// <summary>The stamp of a file that was there and couldn't be read. No file has it, so it's read again.</summary>
    public static FileStamp Unread { get; } = new(default, -2);

    public static FileStamp Of(string file)
    {
        var info = new FileInfo(file);
        return info.Exists ? Of(info) : Missing;
    }

    /// <summary>The stamp of a file that's there, as it was when a folder gave it.</summary>
    public static FileStamp Of(FileInfo file) => new(file.LastWriteTimeUtc, file.Length);
}
