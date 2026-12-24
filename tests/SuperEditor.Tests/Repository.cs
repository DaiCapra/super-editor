using System.Runtime.CompilerServices;

namespace SuperEditor.Tests;

/// <summary>The repository the tests are in, for those that read its sample.</summary>
internal static class Repository
{
    /// <summary>The project in <c>samples/crypt</c>, as somebody wrote it by hand.</summary>
    public static string Sample { get; } = Path.GetFullPath(Path.Combine(ThisFile(), "..", "..", "..", "samples", "crypt"));

    /// <summary>The tests can be built into a folder outside the repository, and then only this file says where that is.</summary>
    private static string ThisFile([CallerFilePath] string file = "") => file;
}
