using System.Text.Json;
using SuperEditor.Files;

namespace SuperEditor.Scenes;

/// <summary>Where the copies of one scene are inside another, and what's written over them there.</summary>
/// <param name="Keys">
/// The keys that the copied scene's <see cref="WholeScene"/> has for its entities, by the paths they have in the other one, such as
/// <c>torch/flame</c> for <c>torch-left/flame</c>.
/// </param>
/// <param name="Written">What entities that place a scene write over a component inside it, by the path and the component's name.</param>
internal sealed record CopiesInside(
    IReadOnlyDictionary<string, string> Keys, IReadOnlyDictionary<(string Path, string Component), List<JsonElement>> Written);

/// <summary>
/// Finds the copies of a scene or a prefab inside another scene, also those in what that places. The files are kept once they're
/// read, until <see cref="Refresh"/> finds that one changed.
/// </summary>
internal sealed class PlacedCopies(SceneFolder folder)
{
    private readonly Dictionary<string, (FileStamp Stamp, Scene? Scene)> _read = new(StringComparer.Ordinal);

    /// <summary>Forgets the files that changed since they were read, and says whether any did.</summary>
    public bool Refresh()
    {
        string[] changed = [.. _read.Where(file => FileStamp.Of(folder.FileOf(file.Key)) != file.Value.Stamp).Select(file => file.Key)];
        foreach (string name in changed)
        {
            _read.Remove(name);
        }

        return changed.Length > 0;
    }

    /// <summary>The copies of a scene inside another.</summary>
    /// <param name="scene">The name of the other one.</param>
    /// <param name="copied">The name of the one that's copied.</param>
    /// <param name="whole">What that one holds.</param>
    public CopiesInside In(string scene, string copied, WholeScene whole) => In(scene, copied, whole, [copied]);

    /// <param name="open">The scenes that this one is in, as one that's inside itself would never end.</param>
    private CopiesInside In(string scene, string copied, WholeScene whole, HashSet<string> open)
    {
        var keys = new Dictionary<string, string>(StringComparer.Ordinal);
        var written = new Dictionary<(string, string), List<JsonElement>>();
        if (!open.Add(scene))
        {
            return new CopiesInside(keys, written);
        }

        foreach (var entity in Read(scene)?.All ?? [])
        {
            // One that's written here is this scene's own, also where a copy had one of that name taken out.
            keys.Remove(entity.Path);
            if (entity.PlacedScene is not { } placed)
            {
                continue;
            }

            if (placed == copied)
            {
                foreach (var inside in whole.Scene.All)
                {
                    keys[Under(entity.Path, WholeScene.PathOf(inside.Path), whole.Scene)] = inside.Path;
                }
            }
            else if (Read(placed) is { } between)
            {
                var deeper = In(placed, copied, whole, open);
                foreach (var (path, key) in deeper.Keys)
                {
                    keys[Under(entity.Path, path, between)] = key;
                }

                foreach (var ((path, component), values) in deeper.Written)
                {
                    Add(Under(entity.Path, path, between), component, values);
                }
            }

            foreach (var (component, value) in entity.Components)
            {
                Add(ScenePath.ParentOf(component) is { } inside ? ScenePath.Join(entity.Path, inside) : entity.Path, ScenePath.NameOf(component), [value]);
            }
        }

        open.Remove(scene);
        return new CopiesInside(keys, written);

        void Add(string path, string component, List<JsonElement> values)
        {
            if (!written.TryGetValue((path, component), out var there))
            {
                written.Add((path, component), there = []);
            }

            there.AddRange(values);
        }
    }

    /// <summary>The path that something in a placed scene has from the top of the one it's placed in. The only entity at its top has the placing one's.</summary>
    private static string Under(string placing, string path, Scene placed) =>
        placed.Entities.Count != 1 ? ScenePath.Join(placing, path)
        : path.IndexOf(ScenePath.Separator) is >= 0 and var slash ? ScenePath.Join(placing, path[(slash + 1)..])
        : placing;

    private Scene? Read(string name)
    {
        if (!_read.TryGetValue(name, out var read))
        {
            // The stamp is taken first, so a change during the read shows as a newer one.
            string file = folder.FileOf(name);
            read = (FileStamp.Of(file), null);
            TextFiles.Try(() => read.Scene = SceneReader.Read(File.ReadAllBytes(file)).Scene);
            _read.Add(name, read);
        }

        return read.Scene;
    }
}
