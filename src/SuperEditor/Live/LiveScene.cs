using System.Numerics;
using System.Text.Json;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Live;

/// <summary>
/// The running game's entities as the scene view draws a scene's: what shows for each and where it stands. Each goes by
/// its id on the link, such as <c>#12.0</c>. A game can move thousands of them on every tick, so a component is only read
/// when the game sent another one, and only what stands elsewhere is made anew.
/// </summary>
public sealed class LiveScene(LiveWorld world)
{
    private readonly Dictionary<string, Node> _byId = new(StringComparer.Ordinal);

    /// <summary>Every entity, parents before their children.</summary>
    private List<Node> _nodes = [];

    private IReadOnlyDictionary<string, ModelBox> _boxes = new Dictionary<string, ModelBox>();
    private int _told = -1;
    private int _ordered = -1;
    private bool _letsGo;

    /// <summary>
    /// Everything that shows and where it stands, parents before their children, each with the components it has now, and with what's <see cref="Tried"/> where it's
    /// tried. It's a new list whenever any of that changes, and holds the same entities in the same order until
    /// <see cref="Shape"/> rises. An entity's owner is itself, as each can be picked.
    /// </summary>
    public IReadOnlyList<PlacedEntity> Placed { get; private set; } = [];

    /// <summary>
    /// Rises when entities came, went or changed parents, and when one has another model than it did, or one at all. Between
    /// two rises <see cref="Placed"/> only has other places, other icons and models that look another way, such as one that
    /// fades.
    /// </summary>
    public int Shape { get; private set; }

    /// <summary>What's being tried on an entity, such as while it's dragged, which the game doesn't know of. Null when nothing is.</summary>
    public (string Id, TransformChange Change)? Tried { get; private set; }

    /// <summary>How many times a transform or a model was read, for a test to look at.</summary>
    public int Reads { get; private set; }

    /// <summary>Keeps up with what the game told. With nothing new it does nothing.</summary>
    public void Update()
    {
        if (_told == world.Revision)
        {
            return;
        }

        if (_letsGo)
        {
            _letsGo = false;
            Tried = null;
        }

        LayOut();
    }

    /// <summary>What shows for an entity, or null when the game has none by this id.</summary>
    public PlacedEntity? Find(string id) => _byId.GetValueOrDefault(id)?.Placed;

    /// <summary>The numbers of an entity's transform, with what's tried on it, or null when it has none.</summary>
    public TransformValues? ValuesOf(string id) => _byId.GetValueOrDefault(id) is { } node ? Tries(node) : null;

    /// <summary>Whether an entity is another one or anywhere under it.</summary>
    public bool IsWithin(string id, string top)
    {
        for (var node = _byId.GetValueOrDefault(id); node is not null; node = node.Above)
        {
            if (node.Id == top)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The place in the world that an entity's numbers are counted from: where its parent stands now, wherever the game has
    /// taken that. Null when it can't be moved: it has no transform, or its parent is squashed flat.
    /// </summary>
    public Matrix4x4? CountedFrom(string id)
    {
        if (_byId.GetValueOrDefault(id) is not { Values: not null } node)
        {
            return null;
        }

        var above = node.Above?.World ?? Matrix4x4.Identity;
        return IsFinite(above) && Matrix4x4.Invert(above, out _) ? above : null;
    }

    /// <summary>The position an entity has to have, counted from its parent, to stand at a place in the world, or null when it can't be moved.</summary>
    public Vector3? PositionAt(string id, Vector3 place) =>
        CountedFrom(id) is { } above && Matrix4x4.Invert(above, out var back) && Vector3.Transform(place, back) is var position
            && float.IsFinite(position.X + position.Y + position.Z) ? position : null;

    /// <summary>
    /// Shows an entity with these values of its transform until something else is tried or <see cref="StopTrying"/>. Those
    /// that aren't among them go on as the game has them. It's false, and nothing is tried, when it has no transform.
    /// </summary>
    public bool Try(string id, TransformChange change)
    {
        _letsGo = false;
        bool can = _byId.GetValueOrDefault(id) is { Values: not null };
        Show(can ? (id, change) : null);
        return can;
    }

    /// <summary>Shows everything where the game has it again.</summary>
    public void StopTrying()
    {
        _letsGo = false;
        Show(null);
    }

    /// <summary>
    /// Shows everything where the game has it once that has told more, which is for when it has just taken what was tried:
    /// the entity would be back where it was for a moment otherwise.
    /// </summary>
    public void StopTryingWhenTold() => _letsGo = Tried is not null;

    /// <summary>
    /// Takes over how big the models are, by their names, for what's clicked, outlined and framed. A model that isn't
    /// among them has a box one unit wide in its place.
    /// </summary>
    public void Measure(IReadOnlyDictionary<string, ModelBox> boxes)
    {
        _boxes = boxes;
        LayOut();
    }

    private void Show((string Id, TransformChange Change)? tried)
    {
        if (tried != Tried)
        {
            Tried = tried;
            LayOut();
        }
    }

    /// <summary>Works out what shows and where, and says what's new about it.</summary>
    private void LayOut()
    {
        _told = world.Revision;
        bool reshaped = false;
        if (_ordered != world.Shape)
        {
            _ordered = world.Shape;
            reshaped = Order();
        }

        bool changed = reshaped;
        foreach (var node in _nodes)
        {
            Read(node);
            var was = node.Placed;
            var now = Place(node);
            if (ReferenceEquals(was, now))
            {
                continue;
            }

            node.Placed = now;
            changed = true;
            reshaped |= was is null || was.Parent != now.Parent || was.Model != now.Model
                || (was.Look != now.Look && PlacedLook.Model is var solid && (was.Look == solid || now.Look == solid));
        }

        if (changed)
        {
            Placed = [.. _nodes.Select(node => node.Placed!)];
            Shape += reshaped ? 1 : 0;
        }
    }

    /// <summary>What shows for an entity now, which is what did when nothing about it changed. Its parent's turn has been.</summary>
    private PlacedEntity Place(Node node)
    {
        var local = Tries(node) is { } values ? SceneTransform.Of(values) : Super.Transform.Identity;
        string? parent = node.Above?.Id;
        var was = node.Placed;
        node.Moved = was is null || was.Parent != parent || was.Local != local || node.Above is { Moved: true };
        if (node.Moved)
        {
            node.World = local.Matrix * (node.Above?.World ?? Matrix4x4.Identity);
        }

        // Numbers too big for the picture put it nowhere, and nothing shows there.
        var look = !IsFinite(node.World) ? PlacedLook.None
            : node.HasModel ? PlacedLook.Model
            : node.Icon is not null ? PlacedLook.Icon
            : node.Values is not null ? PlacedLook.Marker
            : PlacedLook.None;
        ModelBox? size = node.BuiltIn ?? (node.Model is { } model && _boxes.TryGetValue(model, out var box) ? box : null);
        return !node.Moved && !node.IconMoved && was!.Look == look && was.Model == node.Model && was.Dress == node.Dress && was.Size == size && was.Icon == node.Icon
            ? was
            : new PlacedEntity(node.Id, node.Id, parent, local, node.World, look, node.Model) { Size = size, Dress = node.Dress, Components = node.Components, Icon = node.Icon };
    }

    private TransformValues? Tries(Node node) =>
        node.Values is { } values && Tried is { } tried && tried.Id == node.Id ? tried.Change.Over(values) : node.Values;

    /// <summary>Takes in the components that the game sent anew. One it didn't is the same text, and isn't read again.</summary>
    private void Read(Node node)
    {
        node.IconMoved = false;
        if (node.Revision == node.Entity.Revision)
        {
            return;
        }

        node.Revision = node.Entity.Revision;
        string? transform = node.Entity.TransformText;
        if (transform != node.TransformText)
        {
            node.TransformText = transform;
            node.Values = transform is null ? null : LinkTransform.Read(transform);
            Reads++;
        }

        string? model = node.Entity.ModelText;
        if (model != node.ModelText)
        {
            node.ModelText = model;
            node.HasModel = model is not null;
            node.Dress = ModelDress.None;
            node.Model = null;
            Reads++;
            if (model is not null)
            {
                var json = JsonFiles.Parse(model);
                node.Dress = ModelDress.Of(new SceneEntity
                {
                    Name = node.Id,
                    Path = node.Id,
                    Components = new Dictionary<string, JsonElement> { [LiveWorld.Model] = json },
                });

                // A model that code made has no file, and comes as a text such as <model 3>. A box stands in for it.
                node.Model = JsonValues.TextOf(SceneComponent.ValueOf(json)) is { Length: > 0 } name && name[0] != '<' ? name : null;
            }

            node.BuiltIn = ModelBox.OfShape(node.Model);
        }

        if (node.Kinds != node.Entity.Kinds)
        {
            node.Kinds = node.Entity.Kinds;
            node.Icon = node.HasModel ? null : ComponentIcons.Of(node.Components, placed: node.Values is not null);
        }

        node.IconMoved = node.Rest != node.Entity.Rest && node.Icon is { Place: not null };
        node.Rest = node.Entity.Rest;
    }

    /// <summary>
    /// Puts the entities in an order that has parents before their children, whichever the game told of first, and says
    /// whether that's another one than it was. In a ring of parents, which only a bug makes, one of them counts as the top.
    /// </summary>
    private bool Order()
    {
        var entities = world.Entities;
        var under = new Dictionary<string, List<LiveEntity>>(StringComparer.Ordinal);
        var tops = new List<LiveEntity>();
        foreach (var entity in entities.Values)
        {
            if (AboveOf(entity) is not { } above)
            {
                tops.Add(entity);
            }
            else if (under.TryGetValue(above, out var siblings))
            {
                siblings.Add(entity);
            }
            else
            {
                under.Add(above, [entity]);
            }
        }

        var nodes = new List<Node>(entities.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var waiting = new Stack<(LiveEntity Entity, Node? Above)>();
        foreach (var top in tops.Concat(entities.Values))
        {
            waiting.Push((top, null));
            while (waiting.TryPop(out var next))
            {
                if (!seen.Add(next.Entity.Id))
                {
                    continue;
                }

                // An id is only ever one entity's, but a game that starts anew uses them again.
                var node = _byId.GetValueOrDefault(next.Entity.Id) is { } known && ReferenceEquals(known.Entity, next.Entity) ? known : new Node(next.Entity);
                node.Above = next.Above;
                nodes.Add(node);
                foreach (var child in under.GetValueOrDefault(node.Id) ?? [])
                {
                    waiting.Push((child, node));
                }
            }
        }

        bool other = !nodes.SequenceEqual(_nodes);
        _nodes = nodes;
        _byId.Clear();
        foreach (var node in nodes)
        {
            _byId.Add(node.Id, node);
        }

        return other;
    }

    /// <summary>
    /// The id of the entity that this one's place is counted from, or null when that's the world. Super counts one with no
    /// transform from nothing, and so what's under it.
    /// </summary>
    private string? AboveOf(LiveEntity entity) =>
        entity.Parent is { } parent && HasTransform(entity) && world.Entities.TryGetValue(parent, out var above) && HasTransform(above) ? parent : null;

    private static bool HasTransform(LiveEntity entity) => entity.TransformText is not null;

    private static bool IsFinite(in Matrix4x4 matrix)
    {
        for (int row = 0; row < 4; row++)
        {
            for (int column = 0; column < 4; column++)
            {
                if (!float.IsFinite(matrix[row, column]))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>An entity with what was read of it.</summary>
    private sealed class Node(LiveEntity entity)
    {
        public LiveEntity Entity { get; } = entity;

        public string Id => Entity.Id;

        public Node? Above { get; set; }

        /// <summary>The entity's revision when it was read last.</summary>
        public int Revision { get; set; } = -1;

        /// <summary>The entity's other revisions then: of all but its transform, and of which components it has.</summary>
        public int Rest { get; set; } = -1;

        public int Kinds { get; set; } = -1;

        /// <summary>Whether its icon may stand elsewhere on it than when everything was last laid out, as a component can say where on its entity it is.</summary>
        public bool IconMoved { get; set; }

        public LiveComponents Components { get; } = new(entity);

        public ComponentIcon? Icon { get; set; }

        public string? TransformText { get; set; }

        /// <summary>The numbers of its transform, or null when it has none. One that isn't a number counts as left out.</summary>
        public TransformValues? Values { get; set; }

        public string? ModelText { get; set; }

        public bool HasModel { get; set; }

        /// <summary>The name of its model, or null when it has none that a file could name.</summary>
        public string? Model { get; set; }

        public ModelBox? BuiltIn { get; set; }

        public ModelDress Dress { get; set; } = ModelDress.None;

        public Matrix4x4 World { get; set; } = Matrix4x4.Identity;

        /// <summary>Whether it stands elsewhere than when everything was last laid out.</summary>
        public bool Moved { get; set; }

        public PlacedEntity? Placed { get; set; }
    }
}
