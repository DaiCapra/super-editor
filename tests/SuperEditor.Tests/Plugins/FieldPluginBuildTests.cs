using SuperEditor.Play;
using SuperEditor.Plugins;
using SuperEditor.Tests.Commands;
using SuperEditor.Tests.Play;

namespace SuperEditor.Tests.Plugins;

/// <summary>A project's own field editors are built when they're missing or older than their code.</summary>
public sealed class FieldPluginBuildTests
{
    private static string BuiltFile(TempProject project) => Path.Combine(project.Root, PluginProject.Built);

    private static void WriteBuilt(TempProject project, DateTime written)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(BuiltFile(project))!);
        File.WriteAllBytes(BuiltFile(project), PluginProject.Sample);
        File.SetLastWriteTimeUtc(BuiltFile(project), written);
    }

    [Fact]
    public void Editors_that_were_never_built_are_built_and_the_log_says_so()
    {
        using var project = CommandProject.Sample();
        var programs = new FakePrograms();
        using var play = GamePlay.For(project.Root, programs);
        var build = new FieldPluginBuild(play);

        Assert.True(build.Start());

        Assert.Equal("dotnet", programs.Last.Command.FileName);
        Assert.Equal(["build", Path.Combine(project.Root, "src", "Crypt.Fields", "Crypt.Fields.csproj"), "-c", "Debug", "-nologo", "-v:q"], programs.Last.Command.Arguments);
        Assert.False(build.Update());

        programs.Last.Say("A line of the build.");
        programs.Last.Exit(0);

        Assert.True(build.Update());
        Assert.False(build.Update());
        Assert.Equal(
            ["Building the field editors of src/Crypt.Fields/Crypt.Fields.csproj…", "A line of the build.", "Built the field editors of src/Crypt.Fields/Crypt.Fields.csproj."],
            play.Log.Lines.Select(line => line.Text));
    }

    [Fact]
    public void A_build_that_fails_says_so_as_a_problem()
    {
        using var project = CommandProject.Sample();
        var programs = new FakePrograms();
        using var play = GamePlay.For(project.Root, programs);
        var build = new FieldPluginBuild(play);
        build.Start();

        programs.Last.Exit(1);

        Assert.True(build.Update());
        Assert.Contains(play.Log.Lines, line => line.Problem && line.Text == "The field editors of src/Crypt.Fields/Crypt.Fields.csproj didn't build.");
    }

    [Fact]
    public void Editors_newer_than_their_code_are_left_alone_and_older_ones_are_built()
    {
        using var project = CommandProject.Sample();
        var programs = new FakePrograms();
        using var play = GamePlay.For(project.Root, programs);
        var build = new FieldPluginBuild(play);

        WriteBuilt(project, DateTime.UtcNow.AddMinutes(1));
        Assert.False(FieldPluginBuild.IsStale(play.Profile));
        Assert.False(build.Start());
        Assert.Empty(programs.Started);

        WriteBuilt(project, new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.True(FieldPluginBuild.IsStale(play.Profile));
        Assert.True(build.Start());
    }

    [Fact]
    public void A_project_with_no_field_editors_builds_nothing()
    {
        using var project = CommandProject.Sample();
        var programs = new FakePrograms();
        using var play = new GamePlay(GameProfile.Read(project.Root).Profile! with { FieldEditorProject = null }, null, programs);

        Assert.False(FieldPluginBuild.IsStale(play.Profile));
        Assert.False(new FieldPluginBuild(play).Start());
    }

    [Fact]
    public void A_build_that_cannot_start_says_why()
    {
        using var project = CommandProject.Sample();
        using var play = GamePlay.For(project.Root, new FakePrograms { Missing = "dotnet" });

        Assert.False(new FieldPluginBuild(play).Start());

        Assert.Contains(play.Log.Lines, line => line.Problem && line.Text.StartsWith("The field editors of src/Crypt.Fields/Crypt.Fields.csproj weren't built, as dotnet didn't start:", StringComparison.Ordinal));
    }
}
