using System.Text.Json;
using SuperEditor.Files;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Live;

/// <summary>
/// Has the running game show a value of the open scene, such as a light's range, while it's dragged. The files get nothing
/// before the drag ends. One that's given up puts back what the game had, which needn't be what the file has. The place of
/// an entity goes by <see cref="LiveDrags"/>.
/// </summary>
internal sealed class LiveFieldDrags(LiveView live, SceneSession session)
{
    /// <summary>How many steps of a drag may wait for the game's answer. One that's stuck gets no more, and then the latest.</summary>
    private const int MostWaiting = 3;

    private readonly Dictionary<(string Id, string Component, string Field), Held> _held = [];

    /// <summary>Whether the game's entities are needed for a drag.</summary>
    public bool Follows => session.TriedFields.Count > 0 || _held.Count > 0;

    /// <summary>Sends the game what changed since the last tick.</summary>
    public void Update()
    {
        if (!live.Game.Linked)
        {
            _held.Clear();
        }

        if (!live.Game.Knows || !Follows)
        {
            return;
        }

        var wanted = new HashSet<(string, string, string)>();
        foreach (var tried in session.TriedFields)
        {
            var copies = live.Origins.CopiesOf(tried.Key).Where(copy => copy.Follows(tried.Component, tried.Field)).Select(copy => copy.Id);
            foreach (string id in live.Origins.IdsOf(tried.Key).Concat(copies))
            {
                var at = (id, tried.Component, tried.Field);
                if (!_held.TryGetValue(at, out var held))
                {
                    if (InGame(id, tried) is not { } was)
                    {
                        continue;
                    }

                    _held.Add(at, held = new Held(tried) { Last = was, File = InFile(tried) });
                }

                wanted.Add(at);
                Send(id, held, Fields(tried.Field, tried.Json));
            }
        }

        foreach (var (at, held) in _held.ToArray())
        {
            if (live.Game.World.Entities.GetValueOrDefault(at.Id)?.Components.ContainsKey(at.Component) != true)
            {
                _held.Remove(at);
            }
            else if (!wanted.Contains(at))
            {
                LetGo(at, held);
            }
        }
    }

    /// <summary>
    /// Gives the game what the file has now, when the drag changed that, and else what it had before. It's remembered until
    /// the game has said so, as a drag that begins before that would take the dragged value for the game's own.
    /// </summary>
    private void LetGo((string Id, string Component, string Field) at, Held held)
    {
        if (InFile(held.Field) is { } file && !JsonValues.Same(file, held.File))
        {
            (held.Last, held.File) = (Fields(at.Field, file), file);
        }

        Send(at.Id, held, held.Last);
        if (held.Sent == held.Last && held.Waiting == 0 && (held.Refused || live.Game.World.Revision != held.Answered))
        {
            _held.Remove(at);
        }
    }

    private void Send(string id, Held held, string fields)
    {
        if (held.Sent is { } sent && JsonValues.Same(sent, fields))
        {
            held.Sent = fields;
            return;
        }

        if (held.Waiting >= MostWaiting)
        {
            return;
        }

        held.Sent = fields;
        held.Waiting++;
        live.Game.Set(id, held.Field.Component, fields, why =>
        {
            held.Waiting--;
            held.Refused = why is not null;
            held.Answered = live.Game.World.Revision;
        });
    }

    /// <summary>
    /// What gives a field back the value the game has for it now. Where what it's in is null there, that's null again. It's
    /// null itself for one the game has no value for, which then can't be put back and so isn't dragged.
    /// </summary>
    private string? InGame(string id, TriedField tried)
    {
        if (live.Game.World.Entities.GetValueOrDefault(id)?.Components.GetValueOrDefault(tried.Component) is not { } component)
        {
            return null;
        }

        var value = JsonFiles.Parse(component);
        string[] names = tried.Field.Split('.');
        for (int i = 0; i < names.Length; i++)
        {
            if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty(names[i], out value))
            {
                return null;
            }

            if (value.ValueKind == JsonValueKind.Null)
            {
                return Fields(string.Join('.', names[..(i + 1)]), "null");
            }
        }

        return Fields(tried.Field, value.GetRawText());
    }

    /// <summary>The value the open scene's files have for a field, or null when they have none.</summary>
    private string? InFile(TriedField tried) =>
        session.Whole?.Scene.Find(tried.Key)?.Components.TryGetValue(tried.Component, out var written) == true && written.ValueKind != JsonValueKind.Null
            ? RecordSession.At(SceneComponent.AsObject(written), tried.Field)?.GetRawText()
            : null;

    /// <summary>A component with only this field, as the game is told of one.</summary>
    private static string Fields(string field, string json) =>
        field.Split('.').Reverse().Aggregate(json, (inside, name) => JsonValues.Object([(name, inside)]));

    /// <summary>A field that's dragged, or that was until a moment ago.</summary>
    private sealed record Held(TriedField Field)
    {
        /// <summary>What the game is to have once the drag has ended.</summary>
        public required string Last { get; set; }

        /// <summary>The value the file had before the drag, or null for none.</summary>
        public string? File { get; set; }

        public string? Sent { get; set; }

        /// <summary>How many steps the game hasn't answered.</summary>
        public int Waiting { get; set; }

        public bool Refused { get; set; }

        /// <summary>The world's revision when the game last answered. What it did shows in a later one.</summary>
        public int Answered { get; set; }
    }
}
