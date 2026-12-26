using Microsoft.Extensions.DependencyInjection;
using Super;
using Super.Ui;
using SuperEditor.Play;

namespace SuperEditor.SceneView;

/// <summary>
/// A small picture of one model at a time, slowly turning, for a list of names to show what each stands for. The picture
/// is an inner game's, as the scene view's is, and it's only drawn while something keeps asking for it. The model is the
/// one the project's game was last built with, as Super draws what a build cooked and not the file it's made from.
/// </summary>
/// <param name="detail">
/// How many pixels the picture has for each unit of <see cref="Width"/> and <see cref="Height"/>. More than one smooths
/// its edges and keeps it sharp when the interface is scaled up, and a picture that also shows large needs more of them.
/// </param>
public sealed class ModelPreview(InnerGames inner, GamePlay play, int detail = 2)
{
    /// <summary>How big it shows over a list of names, in interface units.</summary>
    public const int Width = 250;
    public const int Height = 160;

    /// <summary>
    /// How many ticks it's drawn after it was last asked for. It's asked for once a frame, and a window in the background
    /// has fewer of those than ticks.
    /// </summary>
    public const int RestAfter = 30;

    private readonly ModelPreviewFiles _files = new();
    private InnerGame<ModelPreviewGame>? _game;

    /// <summary>The model that was asked for last, and the one that was last looked for in the game's build.</summary>
    private string? _wanted;
    private string? _sought;
    private Task<ModelPreviewData>? _reading;
    private int _left;

    /// <summary>Whether the picture is of a model that was asked for since it last rested.</summary>
    private bool _shows;
    private string? _problem;

    /// <summary>
    /// What there's to show of a model now: its picture, or why there's none, or neither while it's being read. Asking is
    /// what keeps it turning, so a view asks again on every update, and it rests once no view does.
    /// </summary>
    public (GameImage? Picture, string? Note) Look(string model)
    {
        if (play.Profile is null)
        {
            return (null, play.Unavailable);
        }

        _wanted = model;
        _left = RestAfter;
        _game ??= Start();
        _game.Paused = false;
        return (_shows ? _game.Image : null, _problem);
    }

    /// <summary>Moves on with what was asked for. The game inside calls it on each of its ticks, and has none while this rests.</summary>
    internal void Update()
    {
        if (_reading is { IsCompleted: true } read)
        {
            _reading = null;
            _shows = read.IsCompletedSuccessfully;
            _problem = read.Exception?.InnerException?.Message;
            if (_shows)
            {
                _files.Model = read.Result;
                _game!.Game.Show(read.Result);
            }
        }

        if (_reading is null && _sought != _wanted)
        {
            string content = Path.Combine(Path.GetDirectoryName(play.Profile!.Exe(GameBuild.Configuration))!, "content");
            string model = _sought = _wanted!;
            _reading = Task.Run(() => ModelPreviewData.Read(content, model));
        }

        _left--;
        if (_left <= 0 && _reading is null)
        {
            // It's looked for again the next time, as the game may have been built since.
            _sought = null;
            _shows = false;
            _problem = null;
            _game!.Paused = true;
        }

        _game!.Hidden = _left <= 0 || !_shows;
    }

    /// <summary>Starts the game inside, which isn't drawn before it has a model: its first frame is what takes time.</summary>
    private InnerGame<ModelPreviewGame> Start()
    {
        var game = inner.Start<ModelPreviewGame>(
            new InnerGameOptions(Width * detail, Height * detail) { Graphics = SceneViewport.ViewGraphics() },
            services => services.AddSingleton(this).AddContentFiles(_files));
        game.Hidden = true;
        return game;
    }
}
