using System.Runtime.CompilerServices;

namespace SuperEditor.Tests;

/// <summary>The repository the tests are in, for those that read its sample.</summary>
internal static class Repository
{
    /// <summary>The project in <c>samples/crypt</c>, as somebody wrote it by hand.</summary>
    public static string Sample => Path.Combine(Root(), "samples", "crypt");

    private static string Root([CallerFilePath] string here = "")
    {
        // The tests can be built into a folder outside the repository, and then only this file says where that is.
        string? root = Above(AppContext.BaseDirectory) ?? Above(Path.GetDirectoryName(here)!);
        Assert.True(root is not null, $"There's no SuperEditor.slnx above {AppContext.BaseDirectory} or {here}.");
        return root;
    }

    /// <summary>The folder with the solution in it that a place is in.</summary>
    private static string? Above(string place)
    {
        var folder = new DirectoryInfo(place);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "SuperEditor.slnx")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName;
    }
}
