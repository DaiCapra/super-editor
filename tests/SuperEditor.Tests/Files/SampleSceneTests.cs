using System.Text.Json;
using System.Text.Json.Nodes;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Tests.Files;

/// <summary>Changes the scene in samples/crypt, as somebody wrote it by hand.</summary>
public class SampleSceneTests
{
    private static readonly JsonDocumentOptions Lenient = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    [Fact]
    public void Setting_the_position_of_any_entity_changes_only_the_lines_with_that_value()
    {
        string text = TextFiles.Read(Crypt());
        var entities = Entities(text);
        Assert.NotEmpty(entities);
        foreach (var entity in entities)
        {
            string[] path = [.. PathOf(entity), SceneTransform.Component, SceneTransform.Position];

            string changed = JsonText.Set(text, path, "[1.25, -7, 0.5]", SceneTransform.Order);

            var expected = Parse(text);
            JsonNode at = expected;
            foreach (string key in path[..^1])
            {
                at = at[key] ??= new JsonObject();
            }

            at[SceneTransform.Position] = new JsonArray(1.25, -7, 0.5);
            Assert.True(JsonNode.DeepEquals(expected, Parse(changed)), entity.Path);

            string[] before = text.Split('\n');
            string[] added = [.. changed.Split('\n').Except(before)];
            Assert.Contains("[1.25, -7, 0.5]", Assert.Single(added));
            Assert.InRange(changed.Split('\n').Length - before.Length, 0, entity.Has(SceneTransform.Component) ? 0 : 1);
        }
    }

    [Fact]
    public void Setting_every_value_to_what_it_is_leaves_the_text_as_it_was()
    {
        string text = TextFiles.Read(Crypt());
        var entities = Entities(text);
        Assert.NotEmpty(entities);
        foreach (var entity in entities)
        {
            foreach (string component in entity.Components.Keys)
            {
                string[] path = [.. PathOf(entity), component];
                Assert.Equal(text, JsonText.Set(text, path, JsonText.Get(text, path)!));
            }
        }
    }

    [Fact]
    public void Saving_the_same_value_twice_gives_the_same_bytes()
    {
        using var project = new TempProject();
        string file = project.FileOf("crypt");
        File.Copy(Crypt(), file);
        string[] path = ["entities", "door", "children", "handle", "transform", "rotation"];

        TextFiles.Write(file, JsonText.Set(TextFiles.Read(file), path, "[0, 90, 0]", SceneTransform.Order));
        byte[] first = File.ReadAllBytes(file);
        TextFiles.Write(file, JsonText.Set(TextFiles.Read(file), path, "[0, 90, 0]", SceneTransform.Order));

        Assert.Equal(first, File.ReadAllBytes(file));
        Assert.NotEqual(File.ReadAllBytes(Crypt()), first);
        Assert.Contains(
            """handle": { "transform": { "position": [0.55, 1.1, 0.12], "rotation": [0, 90, 0], "scale": 0.12 }, "model": "models/handle.glb" },""",
            File.ReadAllText(file));
    }

    private static string Crypt() => Path.Combine(Repository.Sample, "content", "scenes", "crypt.json");

    private static JsonObject Parse(string text) => JsonNode.Parse(text, documentOptions: Lenient)!.AsObject();

    private static List<SceneEntity> Entities(string text)
    {
        var all = new List<SceneEntity>();
        var left = new Queue<SceneEntity>(SceneReader.Read(text).Scene!.Entities);
        while (left.TryDequeue(out var entity))
        {
            all.Add(entity);
            entity.Children.ToList().ForEach(left.Enqueue);
        }

        return all;
    }

    /// <summary>The keys to an entity in its file, such as entities, door, children, handle for <c>door/handle</c>.</summary>
    private static IEnumerable<string> PathOf(SceneEntity entity) => ["entities", .. string.Join("/children/", entity.Path.Split('/')).Split('/')];
}
