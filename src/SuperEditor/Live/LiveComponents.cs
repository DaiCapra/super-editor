using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using SuperEditor.Files;

namespace SuperEditor.Live;

/// <summary>
/// The components of an entity of the running game as a scene has them: by name, each as JSON. A game changes some of them
/// on every tick, and hardly any is looked at, so each is only read when somebody asks for it.
/// </summary>
internal sealed class LiveComponents(LiveEntity entity) : IReadOnlyDictionary<string, JsonElement>
{
    private readonly Dictionary<string, (string Text, JsonElement Json)> _read = new(StringComparer.Ordinal);

    public int Count => entity.Components.Count;

    public IEnumerable<string> Keys => entity.Components.Keys;

    public IEnumerable<JsonElement> Values => Keys.Select(name => this[name]);

    public JsonElement this[string name] => TryGetValue(name, out var json) ? json : throw new KeyNotFoundException($"The entity has no {name}.");

    public bool ContainsKey(string name) => entity.Components.ContainsKey(name);

    public bool TryGetValue(string name, [MaybeNullWhen(false)] out JsonElement json)
    {
        if (!entity.Components.TryGetValue(name, out string? text))
        {
            json = default;
            return false;
        }

        if (!_read.TryGetValue(name, out var read) || read.Text != text)
        {
            _read[name] = read = (text, JsonFiles.Parse(text));
        }

        json = read.Json;
        return true;
    }

    public IEnumerator<KeyValuePair<string, JsonElement>> GetEnumerator() =>
        Keys.Select(name => KeyValuePair.Create(name, this[name])).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
