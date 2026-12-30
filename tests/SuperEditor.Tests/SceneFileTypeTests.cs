using System.Runtime.Versioning;
using Microsoft.Win32;

namespace SuperEditor.Tests;

/// <summary>What Windows is told to open a scene file with, in a corner of the registry of the test's own.</summary>
[SupportedOSPlatform("windows")]
public sealed class SceneFileTypeTests : IDisposable
{
    private const string Kind = "SuperEditor.Scene";
    private const string Command = Kind + @"\shell\open\command";

    private readonly string _path = $@"Software\SuperEditorTests-{Guid.NewGuid():N}";
    private readonly RegistryKey _classes;
    private readonly TempFolder _folder = new();
    private readonly string _editor;

    public SceneFileTypeTests()
    {
        _classes = Registry.CurrentUser.CreateSubKey(_path);
        _editor = _folder.WriteFile("here/SuperEditor.exe", "");
    }

    public void Dispose()
    {
        _classes.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(_path);
        _folder.Dispose();
    }

    [Fact]
    public void Opens_scene_files_with_the_editor_until_it_is_turned_off()
    {
        var type = new SceneFileType(_classes, _editor);

        type.Update(awake: false, wanted: true);
        Assert.Null(Value(".scene"));

        type.Update(awake: true, wanted: true);
        Assert.Equal(Kind, Value(".scene"));
        Assert.Equal(Kind, Value(".prefab"));
        Assert.Equal($"\"{_editor}\" \"%1\"", Value(Command));
        Assert.Equal($"\"{_editor}\",0", Value(Kind + @"\DefaultIcon"));

        type.Update(awake: true, wanted: false);
        Assert.Null(Value(".scene"));
        Assert.Null(Value(".prefab"));
        Assert.Null(Value(Command));
    }

    [Fact]
    public void Takes_the_kind_of_file_that_no_other_program_has_and_gives_only_that_back()
    {
        using (var key = _classes.CreateSubKey(".prefab"))
        {
            key.SetValue("", "Other.Prefab");
        }

        var type = new SceneFileType(_classes, _editor);

        Assert.True(type.Take());
        Assert.Equal(Kind, Value(".scene"));
        Assert.Equal("Other.Prefab", Value(".prefab"));
        Assert.False(type.Take());
        Assert.True(type.Leave());
        Assert.Null(Value(".scene"));
        Assert.Equal("Other.Prefab", Value(".prefab"));
    }

    [Fact]
    public void Leaves_the_files_to_another_program_that_has_them()
    {
        foreach (string extension in new[] { ".scene", ".prefab" })
        {
            using var key = _classes.CreateSubKey(extension);
            key.SetValue("", "Other.Scene");
        }

        var type = new SceneFileType(_classes, _editor);

        Assert.False(type.Take());
        Assert.Null(Value(Command));
        Assert.False(type.Leave());
        Assert.Equal("Other.Scene", Value(".scene"));
    }

    [Fact]
    public void Leaves_the_files_to_another_copy_of_the_editor_until_that_is_gone()
    {
        string other = _folder.WriteFile("there/SuperEditor.exe", "");
        Assert.True(new SceneFileType(_classes, other).Take());
        var type = new SceneFileType(_classes, _editor);

        Assert.False(type.Take());
        Assert.False(type.Leave());
        Assert.Equal($"\"{other}\" \"%1\"", Value(Command));

        File.Delete(other);
        Assert.True(type.Take());
        Assert.Equal($"\"{_editor}\" \"%1\"", Value(Command));
        Assert.False(type.Take());
    }

    private string? Value(string path)
    {
        using var key = _classes.OpenSubKey(path);
        return key?.GetValue("") as string;
    }
}
