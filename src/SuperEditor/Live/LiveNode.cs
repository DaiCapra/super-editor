using System.Numerics;
using System.Text.Json;
using Super;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Live;

/// <summary>One of the running game's entities in a <see cref="LiveScene"/>, with what was read of it and where it stands.</summary>
internal sealed class LiveNode(LiveEntity entity)
{
    /// <summary>The entity's revision when it was read last.</summary>
    private int _revision = -1;

    /// <summary>The entity's other revisions then: of all but its transform, and of which components it has.</summary>
    private int _rest = -1;
    private int _kinds = -1;
    private string? _transformText;
    private string? _modelText;

    public LiveEntity Entity { get; } = entity;

    public string Id => Entity.Id;

    /// <summary>What its place is counted from, or null when that's the world.</summary>
    public LiveNode? Above { get; set; }

    public LiveComponents Components { get; } = new(entity);

    /// <summary>The numbers of its transform, or null when it has none. One that isn't a number counts as left out.</summary>
    public TransformValues? Values { get; private set; }

    public bool HasModel { get; private set; }

    /// <summary>The name of its model, or null when it has none that a file could name.</summary>
    public string? Model { get; private set; }

    public ModelBox? BuiltIn { get; private set; }

    public ModelDress Dress { get; private set; } = ModelDress.None;

    public ComponentIcon? Icon { get; private set; }

    /// <summary>Whether its icon may stand elsewhere on it than when everything was last laid out, as a component can say where on its entity it is.</summary>
    public bool IconMoved { get; private set; }

    public Matrix4x4 World { get; set; } = Matrix4x4.Identity;

    /// <summary>Whether it stands elsewhere than when everything was last laid out.</summary>
    public bool Moved { get; set; }

    public PlacedEntity? Placed { get; set; }

    /// <summary>The numbers that <see cref="LocalOf"/> was last asked for, and what they came to.</summary>
    private (TransformValues Values, Transform Local)? _local;

    /// <summary>The place these numbers are. Working out a turn takes a while, so one that's the same is kept.</summary>
    public Transform LocalOf(TransformValues values)
    {
        var local = _local is { } last && last.Values.Rotation == values.Rotation
            ? last.Local with { Position = values.Position, Scale = values.Scale }
            : SceneTransform.Of(values);
        _local = (values, local);
        return local;
    }

    /// <summary>
    /// Takes in the components that the game sent anew, and returns how many of its transform and its model it read. One
    /// the game didn't send is the same text, and isn't read again.
    /// </summary>
    public int Read()
    {
        IconMoved = false;
        if (_revision == Entity.Revision)
        {
            return 0;
        }

        _revision = Entity.Revision;
        int reads = 0;
        if (Entity.TransformText != _transformText)
        {
            string? last = _transformText;
            _transformText = Entity.TransformText;
            Values = _transformText is null ? null : LinkTransform.Read(_transformText, last, Values);
            reads++;
        }

        if (Entity.ModelText != _modelText)
        {
            _modelText = Entity.ModelText;
            ReadModel(_modelText);
            reads++;
        }

        if (_kinds != Entity.Kinds)
        {
            _kinds = Entity.Kinds;
            Icon = HasModel ? null : ComponentIcons.Of(Components, placed: Values is not null);
        }

        IconMoved = _rest != Entity.Rest && Icon is { Place: not null };
        _rest = Entity.Rest;
        return reads;
    }

    private void ReadModel(string? text)
    {
        HasModel = text is not null;
        Dress = ModelDress.None;
        Model = null;
        if (text is not null)
        {
            var json = JsonFiles.Parse(text);
            Dress = ModelDress.Of(new SceneEntity
            {
                Name = Id,
                Path = Id,
                Components = new Dictionary<string, JsonElement> { [LiveWorld.Model] = json },
            });

            // A model that code made has no file, and comes as a text such as <model 3>. A box stands in for it.
            Model = JsonValues.TextOf(SceneComponent.ValueOf(json)) is { Length: > 0 } name && name[0] != '<' ? name : null;
        }

        BuiltIn = ModelBox.OfShape(Model);
    }
}
