using SuperEditor.Scenes;

namespace SuperEditor.Tests.Scenes;

public class SceneFolderTests
{
    [Fact]
    public void Finds_a_projects_scenes_from_its_folder_and_names_each_by_its_path()
    {
        using var project = new TempProject();
        project.Write("crypt", "{}");
        project.Write("props/torch", "{}");
        File.WriteAllText(Path.Combine(project.Scenes, "notes.txt"), "Not a scene.");

        var (folder, scene) = SceneFolder.Locate(project.Root);

        Assert.Null(scene);
        Assert.Equal(project.Scenes, folder.Root);
        Assert.Equal(["crypt", "props/torch"], folder.Names());
        Assert.Equal(project.FileOf("props/torch"), folder.FileOf("props/torch"));
    }

    [Fact]
    public void Finds_the_project_a_scene_file_is_in_so_the_scenes_it_places_are_found_too()
    {
        using var project = new TempProject();
        string torch = project.Write("props/torch", "{}");

        var (folder, scene) = SceneFolder.Locate(torch);

        Assert.Equal("props/torch", scene);
        Assert.Equal(project.Scenes, folder.Root);
    }

    [Fact]
    public void Finds_a_projects_scenes_from_its_scenes_folder_or_a_folder_inside_that()
    {
        using var project = new TempProject();
        project.Write("props/torch", "{}");

        Assert.Equal(project.Scenes, SceneFolder.Locate(project.Scenes).Folder.Root);
        var (folder, scene) = SceneFolder.Locate(Path.Combine(project.Scenes, "props"));
        Assert.Equal(project.Scenes, folder.Root);
        Assert.Null(scene);
    }

    [Fact]
    public void Takes_a_scene_file_in_no_project_with_the_files_beside_it_and_not_those_in_folders_under_it()
    {
        using var project = new TempProject();
        string loose = Path.Combine(project.Root, "loose");
        Directory.CreateDirectory(Path.Combine(loose, "bin"));
        string level = Path.Combine(loose, "level.json");
        File.WriteAllText(level, "{}");
        File.WriteAllText(Path.Combine(loose, "other.json"), "{}");
        File.WriteAllText(Path.Combine(loose, "bin", "built.json"), "{}");

        var (folder, scene) = SceneFolder.Locate(level);

        Assert.Equal(loose, folder.Root);
        Assert.Equal("level", scene);
        Assert.Equal(["level", "other"], folder.Names());
    }

    [Fact]
    public void Takes_a_folder_as_a_project_with_no_scenes_yet_whatever_else_is_in_it()
    {
        using var project = new TempProject();
        Directory.Delete(project.Scenes);
        Directory.Delete(Path.GetDirectoryName(project.Scenes)!);
        File.WriteAllText(Path.Combine(project.Root, "launcher.json"), "{}");

        var (folder, scene) = SceneFolder.Locate(project.Root);

        Assert.Null(scene);
        Assert.Equal(project.Scenes, folder.Root);
        Assert.Empty(folder.Names());
    }
}
