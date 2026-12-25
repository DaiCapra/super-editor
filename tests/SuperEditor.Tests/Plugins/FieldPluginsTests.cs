using SuperEditor.Fields;
using SuperEditor.Logging;
using SuperEditor.Play;
using SuperEditor.Plugins;
using SuperEditor.Tests.Records;

namespace SuperEditor.Tests.Plugins;

/// <summary>What becomes of a project whose field editors can't be used: it opens with the editor's own, and the log says why.</summary>
public class FieldPluginsTests
{
    private const string Unused = "The field editors of src/Crypt.Fields/Crypt.Fields.csproj aren't used, as ";
    private const string Interfaces = "SuperEditor.Fields";

    /// <summary>Checks that the field the sample's editor is for is a number to type, and that the log has one line that says why.</summary>
    private static void AssertFallsBack(RecordHost host, string why)
    {
        Assert.Equal([Unused + why], host.Problems());
        string before = host.Text("axe");
        Assert.Equal("3", host.Value("chopPower"));

        host.Enter("chopPower", "5");

        Assert.Equal(before.Replace("\"chopPower\": 3,", "\"chopPower\": 5,"), host.Text("axe"));
    }

    [Fact]
    public void A_missing_assembly_falls_back()
    {
        using var host = PluginProject.Start("items/axe", null);

        AssertFallsBack(host, $"there's no {PluginProject.Built}. The editor builds them when its window opens, so look for what the build said above.");
    }

    [Fact]
    public void A_file_that_is_no_assembly_falls_back()
    {
        using var words = PluginProject.Start("items/axe", "Not an assembly, however long it's looked at."u8.ToArray());
        AssertFallsBack(words, "Crypt.Fields.dll isn't an assembly that can be read.");

        using var half = PluginProject.Start("items/axe", PluginProject.Sample[..1000]);
        AssertFallsBack(half, "Crypt.Fields.dll isn't an assembly that can be read.");

        using var nothing = PluginProject.Start("items/axe", []);
        AssertFallsBack(nothing, "Crypt.Fields.dll isn't an assembly that can be read.");
    }

    [Theory]
    [InlineData("1.1.0.0", "they're built with SuperEditor.Fields 1.1 and this editor has 1.0. They need a newer editor.")]
    [InlineData("2.0.0.0", "they're built with SuperEditor.Fields 2.0 and this editor has 1.0. They need a newer editor.")]
    [InlineData("0.9.0.0", "they're built with SuperEditor.Fields 0.9 and this editor takes none older than 1.0. Build them with a newer one.")]
    public void A_version_of_the_interfaces_that_is_not_supported_falls_back(string version, string why)
    {
        using var host = PluginProject.Start("items/axe", PluginProject.Referring((Interfaces, version)));

        AssertFallsBack(host, why);
    }

    [Theory]
    [InlineData("Crypt", "1.0.0.0")]
    [InlineData("Super", "99.0.0.0")]
    public void Editors_that_need_what_the_editor_does_not_have_fall_back(string name, string version)
    {
        using var host = PluginProject.Start("items/axe", PluginProject.Referring((Interfaces, "1.0.0.0"), (name, version)));

        AssertFallsBack(host, $"they need {name} {version}, which the editor doesn't have. They can use SuperEditor.Fields, Super and .NET.");
    }

    [Fact]
    public void An_assembly_with_no_editors_falls_back()
    {
        using var other = PluginProject.Start("items/axe", PluginProject.Referring(("Super", "1.0.0.0")));
        AssertFallsBack(other, "Crypt.Fields.dll isn't built with SuperEditor.Fields.");

        using var none = PluginProject.Start("items/axe", PluginProject.Referring((Interfaces, "1.0.0.0")));
        AssertFallsBack(none, "no public class in Crypt.Fields.dll implements IFieldPlugin.");
    }

    [Fact]
    public void Editors_that_throw_as_they_start_fall_back_with_one_line()
    {
        using var host = PluginProject.Start("items/axe", PluginProject.Throwing("The pips\nare all gone."));

        AssertFallsBack(host, "Crypt.Fields.dll didn't load: The pips are all gone.");
    }

    [Fact]
    public void The_games_own_assembly_is_never_loaded_even_when_the_project_names_it()
    {
        using var host = PluginProject.Start("items/axe", null, project =>
        {
            string launcher = project.ReadFile(GameProfile.FileName);
            project.WriteFile(GameProfile.FileName, launcher.Replace("src/Crypt.Fields/Crypt.Fields.csproj", "src/Crypt/Crypt.csproj"));
            string game = Path.Combine(project.Root, "src", "Crypt", "bin", "Debug", "net10.0", "Crypt.dll");
            Directory.CreateDirectory(Path.GetDirectoryName(game)!);
            File.WriteAllBytes(game, PluginProject.Sample);
        });

        Assert.Equal(["The field editors of src/Crypt/Crypt.csproj aren't used, as that's the game's own project, which the editor never loads. Give them a project of their own."], host.Problems());
        Assert.Equal("3", host.Value("chopPower"));
        Assert.DoesNotContain(AppDomain.CurrentDomain.GetAssemblies(), assembly => assembly.GetName().Name == "Crypt");
    }

    [Fact]
    public void A_project_that_names_no_field_editors_has_the_editors_own_and_says_nothing()
    {
        var log = new EditorLog();
        var (profile, _) = GameProfile.Read(Repository.Sample);

        Assert.Same(Forms.FieldEditors.Own, FieldPlugins.Load(null, log));
        Assert.Same(Forms.FieldEditors.Own, FieldPlugins.Load(profile! with { FieldEditorProject = null }, log));
        Assert.Empty(log.Lines);
    }

    [Fact]
    public void The_interfaces_have_a_version_of_their_own_and_need_nothing_of_the_editor()
    {
        var interfaces = typeof(IFieldPlugin).Assembly;

        Assert.Equal((Interfaces, new Version(1, 0, 0, 0)), (interfaces.GetName().Name, interfaces.GetName().Version));
        Assert.All(interfaces.GetReferencedAssemblies(), other => Assert.True(other.Name == "Super" || other.Name!.StartsWith("System.", StringComparison.Ordinal), other.Name));
    }
}
