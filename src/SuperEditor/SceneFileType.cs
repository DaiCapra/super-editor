using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;
using SuperEditor.Scenes;

namespace SuperEditor;

/// <summary>
/// Has Windows open a scene or a prefab file with the editor on a double click, for the person who's signed in alone. Another program
/// that has the files keeps them, and so does another copy of the editor for as long as it's there.
/// </summary>
/// <param name="classes">Where Windows keeps what opens a file, which is <c>Software\Classes</c>.</param>
/// <param name="program">The editor's own program file.</param>
public sealed class SceneFileType(RegistryKey classes, string program)
{
    /// <summary>What Windows knows the kind of file by.</summary>
    private const string Kind = "SuperEditor.Scene";

    private static readonly string[] Extensions = [SceneFolder.Extension, SceneNames.PrefabExtension];

    private const string Command = Kind + @"\shell\open\command";
    private const string Icon = Kind + @"\DefaultIcon";
    private const string ProgramName = "SuperEditor.exe";
    private const int AssociationsChanged = 0x08000000;

    private bool? _wanted;

    /// <summary>The one for the program that runs, or null on another system and when it's not the editor's own, such as in a test.</summary>
    public static SceneFileType? OfThisProgram() =>
        OperatingSystem.IsWindows() && Environment.ProcessPath is { } path && Path.GetFileName(path).Equals(ProgramName, StringComparison.OrdinalIgnoreCase)
            ? new SceneFileType(Registry.CurrentUser.CreateSubKey(@"Software\Classes"), path)
            : null;

    /// <summary>Does what the setting says when that changed, once someone works in the window.</summary>
    public void Update(bool awake, bool wanted)
    {
        if (!OperatingSystem.IsWindows() || !awake || wanted == _wanted)
        {
            return;
        }

        _wanted = wanted;
        try
        {
            if (wanted ? Take() : Leave())
            {
                SHChangeNotify(AssociationsChanged, 0, 0, 0);
            }
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            // Someone whose computer doesn't allow it can still open a scene from the editor.
        }
    }

    /// <summary>Has scene and prefab files open with this program, but for a kind that another has. It's false when nothing changed.</summary>
    [SupportedOSPlatform("windows")]
    public bool Take()
    {
        string line = $"\"{program}\" \"%1\"";
        string[] free = [.. Extensions.Where(extension => Read(extension) is null or "" or Kind)];
        if (free.Length == 0)
        {
            return false;
        }

        string? had = Read(Command);
        if ((free.All(extension => Read(extension) == Kind) && had == line) || (had is not null && had != line && File.Exists(ProgramOf(had))))
        {
            return false;
        }

        foreach (string extension in free)
        {
            Write(extension, Kind);
        }

        Write(Kind, "Super scene");
        Write(Icon, $"\"{program}\",0");
        Write(Command, line);
        return true;
    }

    /// <summary>Has scene files no longer open with this program. It's false when they didn't.</summary>
    [SupportedOSPlatform("windows")]
    public bool Leave()
    {
        if (Read(Command) is not { } line || !ProgramOf(line).Equals(program, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        classes.DeleteSubKeyTree(Kind);
        foreach (string extension in Extensions.Where(extension => Read(extension) == Kind))
        {
            // Only what this wrote goes, as Windows keeps things of its own there.
            using var key = classes.OpenSubKey(extension, writable: true);
            key!.DeleteValue("");
        }

        return true;
    }

    /// <summary>The program that a command line starts with, in quotes.</summary>
    private static string ProgramOf(string line) => line.Split('"').ElementAtOrDefault(1) ?? "";

    [SupportedOSPlatform("windows")]
    private string? Read(string path)
    {
        using var key = classes.OpenSubKey(path);
        return key?.GetValue("") as string;
    }

    [SupportedOSPlatform("windows")]
    private void Write(string path, string value)
    {
        using var key = classes.CreateSubKey(path);
        key.SetValue("", value);
    }

    /// <summary>Tells Windows that what opens a file changed, so Explorer shows it without a restart.</summary>
    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int what, uint flags, nint first, nint second);
}
