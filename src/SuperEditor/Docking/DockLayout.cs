using System.Text.Json;
using System.Text.Json.Serialization;

namespace SuperEditor.Docking;

/// <summary>The parts of the window that can be moved, put on top of each other as tabs, floated and put away.</summary>
[JsonConverter(typeof(EditorPanelConverter))]
public enum EditorPanel
{
    Hierarchy,
    Scene,
    Game,
    Records,
    Files,
    Properties,
    Log,
    Problems,
}

/// <summary>
/// Writes a panel by its name. One that this editor doesn't have, from an older or a newer one, is read as none of them,
/// which <see cref="DockLayout.Repair"/> takes out, so the rest of the layout is kept.
/// </summary>
internal sealed class EditorPanelConverter : JsonConverter<EditorPanel>
{
    private const EditorPanel Unknown = (EditorPanel)(-1);

    public override EditorPanel Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String && Enum.TryParse(reader.GetString(), ignoreCase: true, out EditorPanel panel) && Enum.IsDefined(panel) ? panel
        : reader.TokenType is JsonTokenType.String or JsonTokenType.Number ? Unknown
        : throw new JsonException("A panel is written by its name.");

    public override void Write(Utf8JsonWriter writer, EditorPanel value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());
}

/// <summary>Where a panel goes against the group it's dropped on: in it as another tab, or beside it.</summary>
public enum DockSide
{
    Tabs,
    Left,
    Right,
    Top,
    Bottom,
}

/// <summary>
/// A piece of the window: a group of panels that share a place as tabs, or a row or a column of further pieces. It's kept
/// between runs as it is.
/// </summary>
public sealed class DockNode
{
    /// <summary>The group's panels in the order of their tabs, those that are put away too, so they come back here. It's empty for a row or a column.</summary>
    public List<EditorPanel> Tabs { get; set; } = [];

    /// <summary>The panel that shows, as long as it isn't put away.</summary>
    public EditorPanel? Front { get; set; }

    /// <summary>Whether <see cref="Parts"/> are under each other and not beside each other.</summary>
    public bool Down { get; set; }

    /// <summary>What a row or a column is made of. It's empty for a group.</summary>
    public List<DockNode> Parts { get; set; } = [];

    /// <summary>How long the piece is along the row or the column it's in, in interface units.</summary>
    public float Size { get; set; }

    /// <summary>The panel that showed before <see cref="Front"/>.</summary>
    [JsonIgnore]
    public EditorPanel? Before { get; set; }

    [JsonIgnore]
    public bool IsGroup => Parts.Count == 0;

    /// <summary>Every panel in the piece.</summary>
    [JsonIgnore]
    public IEnumerable<EditorPanel> Panels => IsGroup ? Tabs : Parts.SelectMany(part => part.Panels);

    /// <summary>Every group in the piece.</summary>
    [JsonIgnore]
    public IEnumerable<DockNode> Groups => IsGroup ? [this] : Parts.SelectMany(part => part.Groups);

    public static DockNode Of(float size, params EditorPanel[] tabs) => new() { Tabs = [.. tabs], Front = tabs[0], Size = size };
}

/// <summary>A group of panels in a small window of its own over the others, inside the editor's window.</summary>
public sealed class DockFloat
{
    public DockNode Group { get; set; } = new();

    /// <summary>Its place, in interface units from the corner of the room the panels have.</summary>
    public float X { get; set; }
    public float Y { get; set; }
    public float Width { get; set; }
    public float Height { get; set; }
}

/// <summary>Where every panel is and which are put away, kept between runs.</summary>
public sealed class DockLayout
{
    /// <summary>How big a panel is that comes in at a side, as long as that's no more than half of what's there.</summary>
    public const float NewWidth = EditorLayout.PropertiesWidth;
    public const float NewHeight = EditorLayout.LogHeight;

    /// <summary>The panels that keep each other company: one that has no place gets one with these.</summary>
    private static readonly EditorPanel[][] Company =
    [
        [EditorPanel.Hierarchy],
        [EditorPanel.Scene, EditorPanel.Game, EditorPanel.Records, EditorPanel.Files],
        [EditorPanel.Properties],
        [EditorPanel.Log, EditorPanel.Problems],
    ];

    /// <summary>What fills the window: a group, or a row or a column.</summary>
    public DockNode Docked { get; set; } = new();

    /// <summary>The groups that float, the one on top last.</summary>
    public List<DockFloat> Floating { get; set; } = [];

    /// <summary>The panels that are put away. Each keeps its place among the others.</summary>
    public List<EditorPanel> Closed { get; set; } = [];

    /// <summary>The layout the editor has the first time: the hierarchy, the scene and the properties beside each other, and under them the log, which is put away.</summary>
    public static DockLayout Usual() => new()
    {
        Docked = new DockNode
        {
            Down = true,
            Parts =
            [
                new DockNode
                {
                    Parts =
                    [
                        DockNode.Of(EditorLayout.HierarchyWidth, Company[0]),
                        DockNode.Of(NewWidth, Company[1]),
                        DockNode.Of(EditorLayout.PropertiesWidth, Company[2]),
                    ],
                },
                DockNode.Of(EditorLayout.LogHeight, Company[3]),
            ],
        },
        Closed = [EditorPanel.Log, EditorPanel.Problems],
    };

    /// <summary>The group a panel is in.</summary>
    public DockNode GroupOf(EditorPanel panel) => AllGroups.First(group => group.Tabs.Contains(panel));

    /// <summary>The window a panel floats in, or null for one that's docked.</summary>
    public DockFloat? FloatOf(EditorPanel panel) => Floating.FirstOrDefault(floating => floating.Group.Tabs.Contains(panel));

    private IEnumerable<DockNode> AllGroups => Floating.Select(floating => floating.Group).Concat(Docked.Groups);

    /// <summary>Puts a panel among the tabs of a group, in front.</summary>
    public void PutIn(EditorPanel panel, DockNode group)
    {
        if (group.Tabs.Contains(panel))
        {
            return;
        }

        TakeOut(panel);
        group.Tabs.Add(panel);
        Bring(panel);
        Tidy();
    }

    /// <summary>Puts a panel at a side of a docked group, or of everything that's docked for null.</summary>
    /// <param name="room">The size of what it goes beside, of which it gets no more than half.</param>
    public void PutBeside(EditorPanel panel, DockSide side, DockNode? group, float room)
    {
        var target = group ?? Docked;
        if (group is null && !Docked.Panels.Any(tab => tab != panel))
        {
            // With nothing else docked, it has all the room.
            TakeOut(panel);
            Docked = DockNode.Of(0f, panel);
            Tidy();
            return;
        }

        if (side == DockSide.Tabs || target.Panels.All(tab => tab == panel))
        {
            return;
        }

        TakeOut(panel);
        bool down = side is DockSide.Top or DockSide.Bottom;
        bool first = side is DockSide.Left or DockSide.Top;
        var added = DockNode.Of(MathF.Min(down ? NewHeight : NewWidth, room / 2f), panel);

        // The piece that was there goes a step further in and the new row or column takes its place, so whatever holds
        // the target needn't be found. Tidying up takes out the steps that weren't needed.
        var there = new DockNode { Tabs = target.Tabs, Front = target.Front, Before = target.Before, Down = target.Down, Parts = target.Parts, Size = room - added.Size };
        (target.Tabs, target.Front, target.Before, target.Down) = ([], null, null, down);
        target.Parts = first ? [added, there] : [there, added];
        Tidy();
    }

    /// <summary>Gives a panel a window of its own over the others.</summary>
    public void PutOver(EditorPanel panel, float x, float y, float width, float height)
    {
        TakeOut(panel);
        Floating.Add(new DockFloat { Group = DockNode.Of(0f, panel), X = x, Y = y, Width = width, Height = height });
        Tidy();
    }

    /// <summary>Docks a panel where one of its kind usually is.</summary>
    /// <param name="width">How wide the room is, for one that has to go along a side of it, and how tall.</param>
    public void PutHome(EditorPanel panel, float width, float height)
    {
        int company = Array.FindIndex(Company, known => known.Contains(panel));
        if (Docked.Groups.FirstOrDefault(group => group.Tabs.Any(tab => tab != panel && Company[company].Contains(tab))) is { } group)
        {
            PutIn(panel, group);
        }
        else
        {
            var side = company switch { 0 => DockSide.Left, 3 => DockSide.Bottom, _ => DockSide.Right };
            PutBeside(panel, side, null, side == DockSide.Bottom ? height : width);
        }
    }

    /// <summary>Has a panel show in its group, in place of the one that does.</summary>
    public void Bring(EditorPanel panel)
    {
        var group = GroupOf(panel);
        if (group.Front != panel)
        {
            (group.Before, group.Front) = (group.Front, panel);
        }
    }

    /// <summary>
    /// Makes a layout that was read from a file one that can be shown: with every panel in one place, and no size that's
    /// no number. The file may be from an older editor, or changed by hand.
    /// </summary>
    public void Repair()
    {
        var known = new HashSet<EditorPanel>();
        Docked ??= new DockNode();
        Floating = [.. (Floating ?? []).Where(floating => floating?.Group is not null)];
        Closed = [.. (Closed ?? []).Where(Enum.IsDefined).Distinct()];
        foreach (var floating in Floating)
        {
            Clean(floating.Group);
            floating.Group.Parts = [];

            // The scene view reads the mouse from under the interface, so it can't lie over a part of that.
            floating.Group.Tabs.RemoveAll(panel => !CanFloat(panel));
            (floating.X, floating.Y) = (Number(floating.X), Number(floating.Y));
            (floating.Width, floating.Height) = (Number(floating.Width), Number(floating.Height));
        }

        Clean(Docked);
        Tidy();
        foreach (var missing in Enum.GetValues<EditorPanel>().Except(known.Where(Has)))
        {
            var front = Docked.Groups.Select(group => (group, group.Front)).ToList();
            PutHome(missing, NewWidth * 4f, NewHeight * 4f);

            // It comes in behind what shows.
            foreach (var (group, shown) in front.Where(one => one.Front is not null))
            {
                group.Front = shown;
            }
        }

        bool Has(EditorPanel panel) => AllGroups.Any(group => group.Tabs.Contains(panel));

        void Clean(DockNode node)
        {
            node.Size = Number(node.Size);
            node.Tabs ??= [];
            node.Parts = [.. (node.Parts ?? []).Where(part => part is not null)];
            node.Tabs.RemoveAll(panel => !Enum.IsDefined(panel) || !known.Add(panel));
            foreach (var part in node.Parts)
            {
                Clean(part);
            }
        }

        static float Number(float size) => float.IsFinite(size) ? size : 0f;
    }

    /// <summary>Whether a panel can lie over others. The scene view can't, as it reads the mouse from under the interface.</summary>
    public static bool CanFloat(EditorPanel panel) => panel != EditorPanel.Scene;

    private void TakeOut(EditorPanel panel)
    {
        foreach (var group in AllGroups.Where(group => group.Tabs.Contains(panel)).ToList())
        {
            int at = group.Tabs.IndexOf(panel);
            group.Tabs.RemoveAt(at);
            if (group.Front == panel)
            {
                group.Front = group.Before is { } before && group.Tabs.Contains(before) ? before
                    : group.Tabs.Count > 0 ? group.Tabs[Math.Min(at, group.Tabs.Count - 1)]
                    : null;
            }

            group.Before = null;
        }
    }

    /// <summary>Takes out what's empty, and rows and columns of one piece or in one of the same kind.</summary>
    private void Tidy()
    {
        Floating.RemoveAll(floating => floating.Group.Tabs.Count == 0);
        Tidy(Docked);
    }

    private static void Tidy(DockNode node)
    {
        foreach (var part in node.Parts)
        {
            Tidy(part);
        }

        node.Parts.RemoveAll(part => part is { IsGroup: true, Tabs.Count: 0 });
        node.Parts = [.. node.Parts.SelectMany(part => !part.IsGroup && part.Down == node.Down ? part.Parts : [part])];
        if (node.Parts is [var only])
        {
            (node.Tabs, node.Front, node.Before, node.Down, node.Parts) = (only.Tabs, only.Front, only.Before, only.Down, only.Parts);
        }
        else if (!node.IsGroup)
        {
            node.Tabs = [];
        }
    }
}
