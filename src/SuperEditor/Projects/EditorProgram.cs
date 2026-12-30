using System.ComponentModel;
using System.Diagnostics;

namespace SuperEditor.Projects;

/// <summary>
/// Starts the editor again, on a project or on the projects window. A session is one project's for as long as the editor
/// runs, so going to another is a new editor, and the one that asked for it closes.
/// </summary>
/// <param name="start">What starts a program. Without one, it's the system.</param>
public sealed class EditorProgram(Action<ProcessStartInfo>? start = null)
{
    private readonly Action<ProcessStartInfo> _start = start ?? (info => Process.Start(info)?.Dispose());

    /// <summary>Starts the editor on a project's folder, or on the projects window without one. It gives back why it couldn't, or null when it did.</summary>
    public string? Start(string? project = null)
    {
        if (Environment.ProcessPath is not { } path)
        {
            return "The editor couldn't be started: the system doesn't say where its program is.";
        }

        var info = new ProcessStartInfo(path) { UseShellExecute = false };

        // Started as "dotnet SuperEditor.dll", the program is .NET's own and has to be told what to run.
        if (Path.GetFileNameWithoutExtension(path).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            info.ArgumentList.Add(typeof(EditorProgram).Assembly.Location);
        }

        if (project is not null)
        {
            info.ArgumentList.Add(project);
        }

        try
        {
            _start(info);
            return null;
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException)
        {
            return $"The editor couldn't be started: {exception.Message}";
        }
    }
}
