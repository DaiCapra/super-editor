using Super.Ui;
using SuperEditor.Docking;
using SuperEditor.Keyboard;

namespace SuperEditor.Play;

/// <summary>
/// The Game panel: the running game as its player sees it. Play shows it, and once the game has ended what was in front
/// of it before shows again, unless someone chose a tab meanwhile. It's the game's own window, put inside the editor's by an <see cref="IGameHost"/>. Where that can't be
/// done, or when the settings say so, the game opens a window beside the editor and the panel says where it is.
/// </summary>
public sealed class GameView
{
    private readonly GamePlay _play;
    private bool _embeds;

    /// <summary>Whether the game that was started last got a place in here.</summary>
    private bool _inside;

    /// <summary>Whether it was Play that brought up the panel.</summary>
    private bool _byPlay;

    /// <summary>Whether the game gets the keyboard as soon as its window shows.</summary>
    private bool _takesKeys;

    /// <summary>Whether the window of the game that plays has been here.</summary>
    private bool _opened;
    private PlayState _was;
    private bool _showed;
    private bool _under;

    /// <summary>Whether the keys that <see cref="Pressed"/> looks for were down at the last look.</summary>
    private bool _held;
    private UiRect _pane;

    public GameView(GamePlay play)
    {
        _play = play;
        _was = play.State;
        play.Window = Open;
        play.WindowShows = () => _opened;
        play.WaitingWindow = () => _embeds ? Host!.OpenWaiting() : 0;
        play.TakeWaiting = Take;
        play.CloseWaiting = () => Host?.CloseWaiting() == true;
        play.CloseGame = () => Host?.CloseGame() == true;
    }

    public GamePlay Play => _play;

    /// <summary>Where the game's window goes. Without one the game always has a window of its own.</summary>
    public IGameHost? Host { get; set; }

    /// <summary>The window's panels, the game's among them. Without them it never shows.</summary>
    public EditorPanels? Panels { get; set; }

    /// <summary>Whether the panel shows.</summary>
    public bool Showing => Panels?.IsVisible(EditorPanel.Game) == true;

    /// <summary>Whether the game's window shows in the panel now, over whatever the interface has there.</summary>
    public bool GameShows { get; private set; }

    /// <summary>What the panel says while the game's window doesn't show in it.</summary>
    public string Note => (_play.State, _play.Profile) switch
    {
        (_, null) => _play.Unavailable ?? "",
        (PlayState.Stopped, { } game) => $"{game.Name} isn't playing.",
        (PlayState.Playing, { } game) when !_inside => $"{game.Name} plays in a window of its own.",
        (PlayState.Playing, { } game) when !_opened => $"Starting {game.Name}…",
        (PlayState.Playing, { } game) when _under => $"{game.Name} plays on under the panel that floats here. Move that away to see it.",
        _ => _play.Status,
    };

    /// <summary>Shows the panel, or what was in front of it. The game gets the keyboard with it.</summary>
    public void Show(bool on)
    {
        if (on)
        {
            Panels?.Show(EditorPanel.Game);
        }
        else
        {
            Panels?.PutBehind(EditorPanel.Game);
        }
    }

    /// <summary>
    /// Whether these keys went down since the last call while the game in the panel had the keyboard. It's to be called every
    /// tick, as it says so once for each press. A press that began in the editor isn't the game's when that gets the keyboard.
    /// </summary>
    public bool Pressed(KeyChord? keys)
    {
        bool was = _held;
        _held = keys is { } chord && Host is { IsSupported: true } && Host.Holds(chord);
        bool pressed = _held && !was && Host!.HasKeyboard;
        HeldFromGame = _held && (HeldFromGame || pressed);
        return pressed;
    }

    /// <summary>
    /// Whether the keys that <see cref="Pressed"/> last said were pressed are still down. The editor gets the keyboard back
    /// when the game ends, and is then told of keys that are held as if they were pressed anew.
    /// </summary>
    public bool HeldFromGame { get; private set; }

    /// <summary>Follows the game and keeps its window in its place.</summary>
    /// <param name="embeds">Whether a game that's started now is to open in here.</param>
    /// <param name="pane">Where the panel is in the window, in interface units, or null while it's put away.</param>
    /// <param name="scale">How many pixels one unit of the interface covers.</param>
    /// <param name="covered">Whether something of the interface is open that the game's window would hide.</param>
    /// <param name="under">Whether another panel floats over it, which the game's window would hide too.</param>
    public void Update(bool embeds, UiRect? pane, float scale, bool covered, bool under = false)
    {
        _embeds = embeds && Host is { IsSupported: true };
        _under = under;
        FollowPlay();
        FollowPanel();

        // A minimized window has no room for the game, which keeps the size it had, as it does while its panel is put away.
        _pane = pane ?? _pane;
        var bounds = new WindowBounds(Pixels(_pane.X), Pixels(_pane.Y), Pixels(_pane.Right), Pixels(_pane.Bottom));
        if (Host is null || bounds.Width < 1 || bounds.Height < 1)
        {
            return;
        }

        bool here = _inside && Host.HasGame;
        _opened |= here;
        GameShows = here && Showing && !covered && !under;
        Host.Place(bounds, GameShows);
        if (GameShows && _takesKeys)
        {
            _takesKeys = false;
            Host.Focus();
        }

        int Pixels(float units) => (int)MathF.Round(units * scale);
    }

    private void FollowPlay()
    {
        var state = _play.State;
        if (state == _was)
        {
            return;
        }

        _was = state;
        if (state == PlayState.Building && _embeds)
        {
            _byPlay |= !Showing;
            _takesKeys = true;
            Show(true);
        }
        else if (state == PlayState.Stopped && _byPlay)
        {
            _byPlay = false;
            Show(false);
        }
    }

    /// <summary>Gives the game the keyboard when its panel comes up. One that goes away is there by someone's own choice the next time.</summary>
    private void FollowPanel()
    {
        bool shows = Showing;
        if (shows != _showed)
        {
            _showed = shows;
            _takesKeys = shows;
            _byPlay &= shows;
        }
    }

    /// <summary>The window for a game that's about to start, or zero for one of its own.</summary>
    private nint Open()
    {
        nint window = _embeds ? Host!.Open() : 0;
        _inside = window != 0;
        _opened = false;
        return window;
    }

    /// <summary>Brings in the game that waited for Play. Returns whether there's a place for it.</summary>
    private bool Take()
    {
        _inside = _embeds && Host!.TakeWaiting();
        _opened = false;
        return _inside;
    }
}
