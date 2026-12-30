namespace SuperEditor.Projects;

/// <summary>The projects that were opened before, as they're remembered between runs.</summary>
public sealed class KeptProjects
{
    public List<KeptProject> Projects { get; set; } = [];
}

/// <summary>One project that was opened or added before.</summary>
public sealed class KeptProject
{
    /// <summary>The project's folder.</summary>
    public string Folder { get; set; } = "";

    /// <summary>What its game was called when that was last read, to show until it's read again.</summary>
    public string? Name { get; set; }

    /// <summary>When it was last opened, or null when it was only added.</summary>
    public DateTime? Opened { get; set; }
}
