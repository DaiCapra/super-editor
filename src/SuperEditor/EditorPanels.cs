using Super.Ui;
using SuperEditor.Docking;
using SuperEditor.Remembering;

namespace SuperEditor;

/// <summary>Which of the window's parts were showing and where they were, kept between runs.</summary>
public sealed class OpenPanels
{
    /// <summary>Where the panels were, or null before anyone has moved or opened one.</summary>
    public DockLayout? Layout { get; set; }

    /// <summary>Whether the background tasks were showing.</summary>
    public bool Tasks { get; set; }
}

/// <summary>What the properties are of: whatever was selected last.</summary>
public enum PropertiesOf
{
    /// <summary>The selected entities of the open scene, or of the running game while that has the scene view.</summary>
    Entity,
    Record,
    File,
}

/// <summary>
/// The window's panels: where each is, which ones show, and which of them is worked in, whose keys the keyboard has then.
/// The next run starts with them as this one left them.
/// </summary>
public sealed class EditorPanels
{
    private readonly Remembered<OpenPanels> _kept;
    private DockLayout _layout;
    private DockPlaces? _places;
    private UiRect _room;
    private bool _hasLive;
    private bool _liveLeads;

    /// <param name="kept">How they were before. Without it they're where they usually are, and nothing is kept.</param>
    public EditorPanels(Remembered<OpenPanels>? kept = null)
    {
        _kept = kept ?? new Remembered<OpenPanels>();
        _layout = _kept.Value.Layout ?? DockLayout.Usual();
        _layout.Repair();
    }

    /// <summary>Rises whenever a panel is opened, moved or put away, or another one comes to the front.</summary>
    public int Revision { get; private set; }

    /// <summary>The room the panels have in the window, in interface units.</summary>
    public UiRect Room
    {
        get => _room;
        set
        {
            if (value != _room)
            {
                _room = value;
                _places = null;
            }
        }
    }

    /// <summary>Where everything is now. It's another one whenever something in it is.</summary>
    public DockPlaces Places => _places ??= DockPlaces.Of(_layout, _room, IsOpen);

    /// <summary>Whether there's a running game that can be looked into. The Live panel is only there while there is.</summary>
    public bool HasLive
    {
        get => _hasLive;
        set
        {
            if (value == _hasLive)
            {
                return;
            }

            _hasLive = value;
            _liveLeads = false;
            var group = _layout.GroupOf(EditorPanel.Live);
            if (group.Front == EditorPanel.Live && group.Tabs.Where(tab => tab != EditorPanel.Live && IsOpen(tab)).ToList() is [var first, ..] others)
            {
                // The next game's entities come in behind what shows, as the first one's did.
                _layout.Bring(group.Before is { } before && others.Contains(before) ? before : first);
            }

            Moved();
        }
    }

    /// <summary>
    /// Whether the scene view is of the running game: while the Live panel shows and was worked in after the hierarchy, or
    /// the hierarchy isn't in sight.
    /// </summary>
    public bool LiveLeads => IsVisible(EditorPanel.Live) && (_liveLeads || !IsVisible(EditorPanel.Hierarchy));

    /// <summary>
    /// The panel that was worked in last, of the ones that have keys of their own: the scene, which the hierarchy counts as
    /// too, the running game's entities, the records or the files. One that's out of sight has none.
    /// </summary>
    public EditorPanel Worked
    {
        get => IsVisible(field) ? field : EditorPanel.Scene;
        private set;
    } = EditorPanel.Scene;

    /// <summary>What the properties are of.</summary>
    public PropertiesOf Subject { get; private set; }

    /// <summary>Whether the log shows.</summary>
    public bool LogOpen => IsVisible(EditorPanel.Log);

    /// <summary>Whether the problems show.</summary>
    public bool ProblemsOpen => IsVisible(EditorPanel.Problems);

    /// <summary>Whether the small window with the background tasks shows in the corner. It takes no room from the rest.</summary>
    public bool TasksOpen => _kept.Value.Tasks;

    /// <summary>Whether a panel has a place in the window, in front of the others there or behind them.</summary>
    public bool IsOpen(EditorPanel panel) => !_layout.Closed.Contains(panel) && (panel != EditorPanel.Live || _hasLive);

    /// <summary>Whether a panel is in sight, in front of the others in its place.</summary>
    public bool IsVisible(EditorPanel panel) => PlaceOf(panel)?.Front == panel;

    public bool IsFloating(EditorPanel panel) => _layout.FloatOf(panel) is not null;

    /// <summary>The group a panel is in, or null while it's put away.</summary>
    public DockPlace? PlaceOf(EditorPanel panel) => Places.Places.FirstOrDefault(place => place.Tabs.Contains(panel));

    /// <summary>Where a panel's own part of the window is, also while it's behind another, or null while it's put away.</summary>
    public UiRect? InsideOf(EditorPanel panel) => PlaceOf(panel)?.Inside;

    /// <summary>Whether something floats over a panel, or over a part of it.</summary>
    public bool IsCovered(EditorPanel panel)
    {
        var places = Places.Places;
        return PlaceOf(panel) is { } place
            && places.SkipWhile(other => other != place).Skip(1).Any(other => other.Floating is not null && Overlap(place.Inside, other.Bounds));

        static bool Overlap(UiRect one, UiRect other) =>
            one.X < other.Right && other.X < one.Right && one.Y < other.Bottom && other.Y < one.Bottom;
    }

    /// <summary>Has a panel show, in front of the others in its place. One that was put away comes back where it was.</summary>
    public void Show(EditorPanel panel)
    {
        Work(panel);
        bool behind = !IsVisible(panel);
        bool under = _layout.FloatOf(panel) is { } floating && _layout.Floating[^1] != floating;
        if (!behind && !under)
        {
            return;
        }

        _layout.Closed.Remove(panel);
        _layout.Bring(panel);
        Raise(panel);
        Changed();
    }

    /// <summary>Puts a panel away. The others in its place stay.</summary>
    public void Close(EditorPanel panel)
    {
        if (!_layout.Closed.Contains(panel))
        {
            _layout.Closed.Add(panel);
            Changed();
        }
    }

    /// <summary>Has what was in front of a panel show again. One that's alone in its place stays.</summary>
    public void PutBehind(EditorPanel panel)
    {
        var group = _layout.GroupOf(panel);
        if (IsVisible(panel) && PlaceOf(panel)!.Tabs.Where(tab => tab != panel).ToList() is [var first, ..] others)
        {
            Show(group.Before is { } before && others.Contains(before) ? before : first);
        }
    }

    /// <summary>
    /// Puts away the log or the problems. While they share a place the other one goes too, as whoever puts one away wants
    /// the room back.
    /// </summary>
    public void PutAway(EditorPanel panel)
    {
        var tabs = PlaceOf(panel)?.Tabs ?? [];
        if (tabs.All(tab => tab is EditorPanel.Log or EditorPanel.Problems))
        {
            _layout.Closed.AddRange(tabs.Where(tab => tab != panel));
        }

        Close(panel);
    }

    /// <summary>Says that something was done in a panel, which has the keys from then on when it has keys of its own.</summary>
    public void Work(EditorPanel panel)
    {
        switch (panel)
        {
            case EditorPanel.Hierarchy:
                _liveLeads = false;
                Worked = panel;
                break;
            case EditorPanel.Live:
                _liveLeads = true;
                Worked = panel;
                break;
            case EditorPanel.Scene or EditorPanel.Records or EditorPanel.Files:
                Worked = panel;
                break;
        }
    }

    /// <summary>Says that something was selected in a panel, which the properties are of from then on.</summary>
    public void Select(EditorPanel panel)
    {
        Work(panel);
        Subject = panel switch
        {
            EditorPanel.Records => PropertiesOf.Record,
            EditorPanel.Files => PropertiesOf.File,
            _ => PropertiesOf.Entity,
        };
    }

    /// <summary>Puts a panel where a drag let go of it.</summary>
    public void Drop(EditorPanel panel, DockSpot spot)
    {
        switch (spot)
        {
            case { IsOver: true }:
                _layout.PutOver(panel, spot.Bounds.X - Room.X, spot.Bounds.Y - Room.Y, spot.Bounds.Width, spot.Bounds.Height);
                break;
            case { Side: DockSide.Tabs, Place: { } place }:
                _layout.PutIn(panel, place.Group);
                break;
            default:
                var beside = spot.Place?.Bounds ?? Room;
                _layout.PutBeside(panel, spot.Side, spot.Place?.Group, spot.Side is DockSide.Top or DockSide.Bottom ? beside.Height : beside.Width);
                break;
        }

        Settled(panel);
    }

    /// <summary>Gives a panel a window of its own in the middle of the others.</summary>
    public void Float(EditorPanel panel)
    {
        if (DockLayout.CanFloat(panel))
        {
            var size = DockSpots.FloatSize(panel, Room);
            _layout.PutOver(panel, (Room.Width - size.Width) / 2f, (Room.Height - size.Height) / 2f, size.Width, size.Height);
            Settled(panel);
        }
    }

    /// <summary>Docks a panel that floats where one of its kind usually is.</summary>
    public void Dock(EditorPanel panel)
    {
        _layout.PutHome(panel, Room.Width, Room.Height);
        Settled(panel);
    }

    /// <summary>Puts every panel back where it is the first time the editor runs.</summary>
    public void Reset()
    {
        _layout = DockLayout.Usual();
        Work(EditorPanel.Scene);
        Changed();
    }

    /// <summary>Moves the line between two pieces to here, in interface units along the row or the column. It's kept once <see cref="Keep"/> is called.</summary>
    public void Divide(DockNode before, DockNode after, float at)
    {
        // The places are others after every move, so the line is found by what's on both sides of it.
        if (Places.Dividers.FirstOrDefault(line => line.Before == before && line.After == after) is not { } divider)
        {
            return;
        }

        // What the pieces have now is what they're to keep, which can be less than what's written for them.
        foreach (var line in Places.Dividers.Where(line => line.Holder == divider.Holder))
        {
            float middle = line.Holder.Down ? line.Bounds.Y : line.Bounds.X;
            line.Before.Size = middle - line.Start;
            line.After.Size = line.End - middle - EditorLayout.Line;
        }

        float least = MathF.Min(DockPlaces.SmallestPart, (divider.End - divider.Start - EditorLayout.Line) / 2f);
        at = Math.Clamp(MathF.Round(at), divider.Start + least, MathF.Max(divider.End - EditorLayout.Line - least, divider.Start + least));
        before.Size = at - divider.Start;
        after.Size = divider.End - at - EditorLayout.Line;
        Moved();
    }

    /// <summary>Puts a window that floats here, in interface units from the window's corner. It's kept once <see cref="Keep"/> is called.</summary>
    public void Place(DockFloat floating, UiRect bounds)
    {
        floating.Width = Math.Clamp(bounds.Width, DockPlaces.SmallestFloat, MathF.Max(Room.Width, DockPlaces.SmallestFloat));
        floating.Height = Math.Clamp(bounds.Height, DockPlaces.SmallestFloat, MathF.Max(Room.Height, DockPlaces.SmallestFloat));
        floating.X = Math.Clamp(bounds.X - Room.X, 0f, MathF.Max(Room.Width - floating.Width, 0f));
        floating.Y = Math.Clamp(bounds.Y - Room.Y, 0f, MathF.Max(Room.Height - floating.Height, 0f));
        Moved();
    }

    /// <summary>Puts a window that floats over the others that do.</summary>
    public void Raise(DockFloat floating)
    {
        if (_layout.Floating.LastOrDefault() != floating && _layout.Floating.Remove(floating))
        {
            _layout.Floating.Add(floating);
            Moved();
        }
    }

    /// <summary>Keeps the panels as they are for the next run.</summary>
    public void Keep() => _kept.Change(open => open.Layout = _layout);

    public void ToggleTasks() => _kept.Change(open => open.Tasks = !open.Tasks);

    public void ShowLog(bool open) => Show(EditorPanel.Log, open);

    public void ShowProblems(bool open) => Show(EditorPanel.Problems, open);

    public void ToggleProblems() => ShowProblems(!ProblemsOpen);

    public void ToggleLog() => ShowLog(!LogOpen);

    private void Show(EditorPanel panel, bool open)
    {
        if (open)
        {
            Show(panel);
        }
        else if (IsVisible(panel))
        {
            PutAway(panel);
        }
        else
        {
            Close(panel);
        }
    }

    private void Raise(EditorPanel panel)
    {
        if (_layout.FloatOf(panel) is { } floating)
        {
            Raise(floating);
        }
    }

    /// <summary>What was moved by hand shows, and has the keys.</summary>
    private void Settled(EditorPanel panel)
    {
        _layout.Closed.Remove(panel);
        Work(panel);
        Changed();
    }

    private void Changed()
    {
        Moved();
        Keep();
    }

    private void Moved()
    {
        _places = null;
        Revision++;
    }
}
