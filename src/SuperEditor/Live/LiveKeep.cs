using System.Text.Json;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Forms;
using SuperEditor.Properties;
using SuperEditor.Scenes;

namespace SuperEditor.Live;

/// <summary>A value of an entity that the running game has another one for.</summary>
/// <param name="Field">What a command calls it, such as <c>pointLight.range</c>.</param>
/// <param name="Saved">What the file has, in a few words.</param>
public sealed record LiveDifference(string Field, string Saved, string Now, string Json);

/// <summary>
/// Keeps what the running game has for an entity of the open scene in the scene's file: all the values that differ, once
/// a person has seen which. They're kept as they were when they were shown, though the game goes on. An entity that the game
/// made can be added to the scene.
/// </summary>
public sealed class LiveKeep(LiveView live, LiveValues values, SceneSession session, ComponentSubject components, ICommandRunner commands)
{
    private string? _scene;

    /// <summary>The open scene's key of the entity that's asked about, or null when none is.</summary>
    public string? Asked { get; private set; }

    /// <summary>What would be kept.</summary>
    public IReadOnlyList<LiveDifference> Differences { get; private set; } = [];

    /// <summary>Whether the running game has an entity.</summary>
    public bool Has(string key) => live.Game.Linked && live.Origins.IdsOf(key).Count > 0;

    /// <summary>Shows what the game has for an entity that its file hasn't.</summary>
    public void Ask(string key) => (_scene, Asked, Differences) = (session.Name, key, Find(key));

    public void GiveUp() => (Asked, Differences) = (null, []);

    /// <summary>Has the file keep what's shown, as one command.</summary>
    public void Keep()
    {
        if (Asked is { } key && Differences.Count > 0 && session.Name == _scene)
        {
            commands.Run($"scene change {CommandArguments.Written(_scene!)} {CommandArguments.Written(WholeScene.OwnerOf(key))} {JsonValues.Object(Differences.Select(one => (one.Field, one.Json)))}");
        }

        GiveUp();
    }

    /// <summary>
    /// Whether one of the game's own entities can be added to the open scene. Its place counts from what it's under, so that has
    /// to be an entity of the scene's file too, or nothing.
    /// </summary>
    public bool CanAdd(string id) =>
        live.Game.Linked && session.Scene is { } scene && live.Game.World.Entities.GetValueOrDefault(id) is { Path: null } entity
        && (entity.Parent is { } parent ? live.Origins.KeyOf(parent) is { } key && scene.Find(key) is not null : !SceneNames.IsPrefab(session.Name!));

    /// <summary>Adds one of the game's own entities to the open scene, with what's under it, and selects it there.</summary>
    public void Add(string id)
    {
        if (!CanAdd(id))
        {
            return;
        }

        var entity = live.Game.World.Entities[id];
        string parent = entity.Parent is { } above ? live.Origins.KeyOf(above)! : "";
        var beside = session.Whole!.Scene.All.Select(one => WholeScene.PathOf(one.Path)).Where(path => (ScenePath.ParentOf(path) ?? "") == parent);
        string path = ScenePath.Join(parent, EntityNames.Free(entity.Name, beside.Select(ScenePath.NameOf)));
        if (commands.Run($"scene bring {CommandArguments.Written(session.Name!)} {id} {CommandArguments.Written(path)}").Ok)
        {
            session.Select(path, reveal: true);
        }
    }

    private List<LiveDifference> Find(string key)
    {
        var found = new List<LiveDifference>();
        if (session.Scene?.Find(WholeScene.OwnerOf(key)) is not { } entity)
        {
            return found;
        }

        // What an entity changes inside the scene it places is of the entities there, which are asked about by themselves.
        string inside = WholeScene.PathInside(key) ?? "";
        foreach (string name in session.Whole!.Scene.Find(key)?.Components.Keys.Where(name => !name.Contains(ScenePath.Separator)) ?? [])
        {
            if (components.Field(entity, ScenePath.Join(inside, name)) is { } component)
            {
                Look(component);
            }
        }

        return found;

        void Look(FormField holder)
        {
            var set = holder.Set is { ValueKind: JsonValueKind.Object } has ? has : JsonFiles.Parse("{}");

            // No command can name a field with a dot in its name, or one that's part of a list.
            foreach (var field in holder.Schema.Names.Where(name => !name.Contains('.')).Select(name => FieldForm.FieldOf(holder, set, name)))
            {
                if (!FieldForm.Applies(field, holder.Schema, set))
                {
                    continue;
                }

                if (values.Now(key, field) is { } now)
                {
                    if (now.Json is { } json)
                    {
                        found.Add(new LiveDifference(field.Path, LiveValues.Said(field.Value!.Value)!, now.Text, json));
                    }
                }
                else if (field.Schema.Entries is null && field.Schema.Names.Count > 0)
                {
                    Look(field);
                }
            }
        }
    }
}
