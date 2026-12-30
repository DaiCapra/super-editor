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

    /// <summary>The keys that <see cref="Pressed"/> found down at its last look for them.</summary>
    private readonly HashSet<KeyChord> _held = [];

    /// <summary>Those of them that were pressed while the game had the keyboard.</summary>
    private readonly HashSet<KeyChord> _fromGame = [];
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

    /// <summary>Whether the game is to cover the whole screen now, with nothing of the editor round it.</summary>
    public bool Borderless { get; private set; }

    /// <summary>Whether the panel waits for the game: it's being built, started or stopped.</summary>
    public bool Waits => _play.State is PlayState.Building or PlayState.Stopping || (_play.State == PlayState.Playing && _inside && !_opened);

    /// <summary>Why the game doesn't show in the panel while it plays, or that there's none. Empty when there's nothing a person needs to know.</summary>
    public string Note => (_play.State, _play.Profile) switch
    {
        (_, null) => _play.Unavailable ?? "",
        (PlayState.Playing, { } game) when !_inside => $"{game.Name} plays in a window of its own.",
        (PlayState.Playing, { } game) when _opened && _under => $"{game.Name} plays on under the panel that floats here. Move that away to see it.",
        _ => "",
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
    /// tick for each key it's asked about, as it says so once for each press. A press that began in the editor isn't the game's when that gets the keyboard.
    /// </summary>
    public bool Pressed(KeyChord? keys)
    {
        if (keys is not { } chord)
        {
            return false;
        }

        if (Host is not { IsSupported: true } || !Host.Holds(chord))
        {
            _held.Remove(chord);
            _fromGame.Remove(chord);
            return false;
        }

        bool pressed = _held.Add(chord) && Host.HasKeyboard;
        if (pressed)
        {
            _fromGame.Add(chord);
        }

        return pressed;
    }

    /// <summary>
    /// Whether these keys are still down since <see cref="Pressed"/> said they were pressed. The editor gets the keyboard
    /// back when the game ends, and is then told of keys that are held as if they were pressed anew.
    /// </summary>
    public bool HeldFromGame(KeyChord? keys) => keys is { } chord && _fromGame.Contains(chord);

    /// <summary>Follows the game and keeps its window in its place.</summary>
    /// <param name="embeds">Whether a game that's started now is to open in here.</param>
    /// <param name="pane">Where the panel is in the window, in interface units, or null while it's put away.</param>
    /// <param name="scale">How many pixels one unit of the interface covers.</param>
    /// <param name="covered">Whether something of the interface is open that the game's window would hide.</param>
    /// <param name="under">Whether another panel floats over it, which the game's window would hide too.</param>
    /// <param name="maximizes">Whether the panel is to have the room of all the others while a game plays in it.</param>
    /// <param name="screen">All of the window, in interface units, when the game is to cover the whole screen with it. Null otherwise.</param>
    public void Update(bool embeds, UiRect? pane, float scale, bool covered, bool under = false, bool maximizes = false, UiRect? screen = null)
    {
        _embeds = embeds && Host is { IsSupported: true };
        _under = under;
        FollowPlay();
        FollowPanel();
        FollowSize(maximizes, screen is not null);

        // A minimized window has no room for the game, which keeps the size it had, as it does while its panel is put away.
        _pane = (Borderless ? screen : pane) ?? _pane;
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

    /// <summary>
    /// Has the panel fill the window or the screen, or go back to its place. A game that gets more room gets the keyboard
    /// again.
    /// </summary>
    private void FollowSize(bool maximizes, bool borderless)
    {
        if (Panels is null)
        {
            return;
        }

        bool plays = _embeds && _play.State != PlayState.Stopped && Showing;
        var was = (Panels.Maximized, Borderless);
        Panels.Maximize(maximizes && plays ? EditorPanel.Game : null);
        Borderless = borderless && plays;
        _takesKeys |= (was.Maximized is null && Panels.Maximized is not null) || (!was.Borderless && Borderless);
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
