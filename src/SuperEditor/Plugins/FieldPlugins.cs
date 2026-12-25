using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using SuperEditor.Fields;
using SuperEditor.Forms;
using SuperEditor.Logging;
using SuperEditor.Play;

namespace SuperEditor.Plugins;

/// <summary>
/// Loads the field editors that a project has of its own. It's the one piece of a project's code that runs in the editor.
/// What the assembly refers to is read before any of it is loaded, so one that isn't a plugin, or that needs the game's
/// assembly, never is. Whatever is wrong with it, the project opens all the same, and a field that one of its editors
/// throws at gets another.
/// </summary>
public static class FieldPlugins
{
    /// <summary>The oldest version of the interfaces a plugin can be built with. The newest is the one the editor has.</summary>
    private static readonly Version Oldest = new(1, 0);

    private static readonly AssemblyName Interfaces = typeof(IFieldPlugin).Assembly.GetName();

    /// <summary>
    /// What a project's fields are edited with. When the project has editors that can't be used, that's the editor's own
    /// alone, and one line in the log says why. An editor that fails later, at a field, has a line of its own.
    /// </summary>
    /// <param name="profile">What the project says about itself, or null when none is open.</param>
    public static FieldEditors Load(GameProfile? profile, EditorLog log)
    {
        if (profile?.FieldEditorAssembly(GameBuild.Configuration) is not { } file)
        {
            return FieldEditors.Own;
        }

        string project = profile.FromRoot(profile.FieldEditorProject!);
        var (editors, problem) = profile.Project.Equals(profile.FieldEditorProject, StringComparison.OrdinalIgnoreCase)
            ? (null, "that's the game's own project, which the editor never loads. Give them a project of their own.")
            : !File.Exists(file) ? (null, $"there's no {profile.FromRoot(file)}. The editor builds them when its window opens, so look for what the build said above.")
            : Read(file, (editor, failure) => Say($"The field editor {editor.GetType().Name} of {project} isn't used for the fields it fails at, as {failure}"));
        if (editors is null)
        {
            Say($"The field editors of {project} aren't used, as {problem}");
        }

        return editors ?? FieldEditors.Own;

        void Say(string text) => log.Add(LogKind.Editor, text.ReplaceLineEndings(" "), problem: true);
    }

    /// <param name="failed">Told of an editor and what went wrong the first time that it throws at a field.</param>
    private static (FieldEditors? Editors, string? Problem) Read(string file, Action<IFieldEditor, string> failed)
    {
        string name = Path.GetFileName(file);
        try
        {
            // It's loaded from memory, which leaves the file free to be built again while the editor is open.
            byte[] assembly = File.ReadAllBytes(file);
            if (Unfit(assembly, name) is { } problem)
            {
                return (null, problem);
            }

            // It has a context of its own, and what it refers to comes from the editor, so both have the same interfaces.
            var types = new AssemblyLoadContext(name).LoadFromStream(new MemoryStream(assembly)).GetExportedTypes();
            IFieldPlugin[] plugins = [.. types.Where(type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(IFieldPlugin))).Select(type => (IFieldPlugin)Activator.CreateInstance(type)!)];
            return plugins.Length > 0 ? (new FieldEditors(plugins, failed), null) : (null, $"no public class in {name} implements {nameof(IFieldPlugin)}.");
        }
        catch (BadImageFormatException)
        {
            return (null, $"{name} isn't an assembly that can be read.");
        }
        catch (Exception exception)
        {
            // It's someone else's code that runs here, so anything can go wrong in it.
            return (null, $"{name} didn't load: {(exception is TargetInvocationException { InnerException: { } thrown } ? thrown : exception).Message}");
        }
    }

    /// <summary>Why an assembly can't be a plugin of this editor, from what it refers to, or null when it can.</summary>
    private static string? Unfit(byte[] assembly, string name)
    {
        using var image = new PEReader(new MemoryStream(assembly));
        var reader = image.HasMetadata ? image.GetMetadataReader() : throw new BadImageFormatException();
        AssemblyName[] needed = [.. reader.AssemblyReferences.Select(reference => reader.GetAssemblyReference(reference).GetAssemblyName())];
        if (needed.FirstOrDefault(other => other.Name == Interfaces.Name)?.Version is not { } version)
        {
            return $"{name} isn't built with {Interfaces.Name}.";
        }

        if (version > Interfaces.Version)
        {
            return $"they're built with {Interfaces.Name} {version.ToString(2)} and this editor has {Interfaces.Version!.ToString(2)}. They need a newer editor.";
        }

        if (version < Oldest)
        {
            return $"they're built with {Interfaces.Name} {version.ToString(2)} and this editor takes none older than {Oldest}. Build them with a newer one.";
        }

        return needed.FirstOrDefault(other => !IsThere(other)) is { } missing
            ? $"they need {missing.Name} {missing.Version}, which the editor doesn't have. They can use {Interfaces.Name}, Super and .NET."
            : null;
    }

    /// <summary>Whether the editor has an assembly, in this version or a newer one.</summary>
    private static bool IsThere(AssemblyName name)
    {
        try
        {
            return AssemblyLoadContext.Default.LoadFromAssemblyName(name).GetName().Version >= name.Version;
        }
        catch (Exception exception) when (exception is IOException or BadImageFormatException)
        {
            return false;
        }
    }
}
