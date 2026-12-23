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
        return info.Exists ? new FileStamp(info.LastWriteTimeUtc, info.Length) : Missing;
    }
}
