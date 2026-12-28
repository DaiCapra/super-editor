using SuperEditor.Scenes;

namespace SuperEditor.Tests.Scenes;

public class SceneFolderTests() : ProjectTests(new TempProject())
{
    [Fact]
    public void Finds_a_projects_scenes_from_its_folder_and_names_each_by_its_path()
    {
        Project.Write("crypt", "{}");
        Project.Write("props/torch", "{}");
        Project.WriteFile("content/scenes/notes.txt", "Not a scene.");

        var (folder, scene) = SceneFolder.Locate(Project.Root);

        Assert.Null(scene);
        Assert.Equal(Project.Scenes, folder.Root);
        Assert.Equal(["crypt", "props/torch"], folder.Names());
        Assert.Equal(Project.FileOf("props/torch"), folder.FileOf("props/torch"));
    }

    [Theory]
    [InlineData("content/scenes/props/torch.scene", "props/torch")]
    [InlineData("content/scenes/props", null)]
    [InlineData("content/scenes", null)]
    public void Finds_a_projects_scenes_from_a_scene_file_or_a_folder_among_them(string path, string? scene)
    {
        Project.Write("props/torch", "{}");

        var found = SceneFolder.Locate(Path.Combine(Project.Root, path));

        Assert.Equal((Project.Scenes, scene), (found.Folder.Root, found.Scene));
    }

    [Fact]
    public void Takes_a_scene_file_in_no_project_with_the_files_beside_it_and_not_those_in_folders_under_it()
    {
        string level = Project.WriteFile("loose/level.scene", "{}");
        Project.WriteFile("loose/other.scene", "{}");
        Project.WriteFile("loose/bin/built.scene", "{}");

        var (folder, scene) = SceneFolder.Locate(level);

        Assert.Equal(Path.GetDirectoryName(level), folder.Root);
        Assert.Equal("level", scene);
        Assert.Equal(["level", "other"], folder.Names());
    }

    [Fact]
    public void Takes_a_folder_as_a_project_with_no_scenes_yet_whatever_else_is_in_it()
    {
        Directory.Delete(Project.Scenes);
        Directory.Delete(Path.GetDirectoryName(Project.Scenes)!);
        Project.WriteFile("launcher.json", "{}");

        var (folder, scene) = SceneFolder.Locate(Project.Root);

        Assert.Null(scene);
        Assert.Equal(Project.Scenes, folder.Root);
        Assert.Empty(folder.Names());
    }
}
