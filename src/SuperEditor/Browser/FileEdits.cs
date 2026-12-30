using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Hierarchy;
using SuperEditor.Scenes;

namespace SuperEditor.Browser;

/// <summary>
/// What the content browser does with whole files: it makes scenes and prefabs, turns one into the other and gives a file
/// another name. Each is one command. It also keeps the name that's being typed.
/// </summary>
/// <param name="entities">What puts a prefab in the open scene.</param>
public sealed class FileEdits(ContentBrowser files, SceneSession session, HierarchyEdits entities, ICommandRunner commands) : NameEdits
{
    /// <summary>What a new scene and a new prefab are called until they're given a name.</summary>
    private const string NewScene = "scene";
    private const string NewPrefab = "prefab";

    private ContentItem? _item;

    /// <summary>Whether a file can be given another name here. A record has an id, which the records rename.</summary>
    public static bool CanRename(ContentItem item) => item.Kind is not (FileKind.Folder or FileKind.Record or FileKind.Other);

    /// <summary>Starts typing another name for a file, which is selected.</summary>
    public void Rename(ContentItem item, bool empty = false)
    {
        Leave();
        files.Select(item.Path, reveal: true);
        if (files.Selected == item.Path)
        {
            _item = item;
            Begin(item.Path, Stem(item.Path), empty);
        }
    }

    /// <summary>Makes a scene, or a prefab, in the open folder when those go there, and starts typing its name.</summary>
    public void Add(bool prefab)
    {
        Leave();
        string root = prefab ? ContentFiles.Prefabs : ContentFiles.Scenes;
        string under = ContentFolder.IsIn(files.Folder, root) ? files.Folder[(root.Length + 1)..] + "/" : "";
        string name = Free(prefab, under + (prefab ? NewPrefab : NewScene));
        if (commands.Run($"{(prefab ? "prefab" : "scene")} new {CommandArguments.Written(name)}").Ok)
        {
            Name(name, prefab);
        }
    }

    /// <summary>Makes a prefab that's another one but for what's changed in it, beside that one, and starts typing its name.</summary>
    public void AddVariant(ContentItem item)
    {
        Leave();
        string of = SceneNames.Plain(ContentFiles.SceneIn(item.Path)!);
        string name = Free(true, of);
        if (commands.Run($"prefab variant {CommandArguments.Written(of)} {CommandArguments.Written(name)}").Ok)
        {
            Name(name, prefab: true);
        }
    }

    /// <summary>Makes a scene a prefab, which then is selected.</summary>
    public void Convert(ContentItem item)
    {
        Leave();
        string scene = ContentFiles.SceneIn(item.Path)!;
        if (commands.Run($"prefab convert {CommandArguments.Written(scene)}").Ok)
        {
            files.Reveal(ContentFiles.PathOf(SceneNames.Prefab(scene)));
        }
    }

    /// <summary>Whether a scene or a prefab can go in the open scene.</summary>
    public bool CanPlace(ContentItem item) => ContentFiles.SceneIn(item.Path) is { } placed && entities.CanPlace(placed);

    /// <summary>Puts a scene or a prefab in the open one.</summary>
    public void Place(ContentItem item) => entities.Place(ContentFiles.SceneIn(item.Path)!);

    /// <summary>Opens the scene with this name and selects these entities in it.</summary>
    public void Show(string scene, IReadOnlyList<string> entities)
    {
        if (scene != session.Name)
        {
            session.Open(scene);
        }

        files.SceneAsked?.Invoke();
        session.SelectSeveral([.. entities]);
        session.RevealSelected();
    }

    protected override void Follow()
    {
        if (files.Selected is null)
        {
            Cancel();
        }
        else if (!files.Showing || files.Selected != Renaming)
        {
            Leave();
        }
    }

    protected override bool Give(string name)
    {
        string path = _item!.Path;
        string ending = Ending(path);
        name = name.EndsWith(ending, StringComparison.OrdinalIgnoreCase) ? name[..^ending.Length] : name;
        if (!commands.Run($"rename {CommandArguments.Written(path)} {CommandArguments.Written(name + ending)}").Ok)
        {
            return false;
        }

        FollowTop(path, name);

        // Someone who clicked another file while this was typed keeps that one.
        bool stays = files.Selected == path;
        files.Refresh();
        if (stays)
        {
            files.Select(_item.Folder.Length == 0 ? name + ending : $"{_item.Folder}/{name}{ending}", reveal: true);
        }

        return true;
    }

    /// <summary>Has the one entity at the top of a prefab go by the prefab's new name too, when it went by the old one.</summary>
    private void FollowTop(string path, string name)
    {
        string old = Stem(path);
        if (_item!.Kind == FileKind.Prefab && ContentFiles.SceneIn(path) is { } was)
        {
            string prefab = SceneNames.Prefab(ScenePath.Join(ScenePath.ParentOf(SceneNames.Plain(was)) ?? "", name));
            string text = "";
            if (TextFiles.Try(() => text = File.ReadAllText(session.Folder!.FileOf(prefab)))
                && SceneReader.Read(text).Scene?.Entities is [{ Name: var top }] && top == old)
            {
                commands.Run($"scene rename {CommandArguments.Written(prefab)} {CommandArguments.Written(old)} {CommandArguments.Written(name)}");
            }
        }
    }

    /// <summary>Shows a scene or a prefab that was just made, and starts typing its name.</summary>
    private void Name(string name, bool prefab)
    {
        files.Reveal(ContentFiles.PathOf(prefab ? SceneNames.Prefab(name) : name));
        if (files.Item is { } made)
        {
            Rename(made, empty: true);
        }
    }

    private string Free(bool prefab, string name)
    {
        session.Refresh();
        string[] taken = [.. session.Folder!.Names().Where(known => SceneNames.IsPrefab(known) == prefab).Select(SceneNames.Plain)];
        string free = name;
        while (taken.Contains(free, StringComparer.OrdinalIgnoreCase))
        {
            free = EntityNames.Free(free, [free, .. taken]);
        }

        return free;
    }

    private static string Ending(string path) => Path.GetExtension(path);

    /// <summary>A file's name without its ending.</summary>
    private static string Stem(string path) => ContentFiles.NameOf(path)[..^Ending(path).Length];
}
