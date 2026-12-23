using System.Text.Json;
using System.Text.Json.Nodes;
using SuperEditor.Files;

namespace SuperEditor.Tests.Files;

/// <summary>
/// Changes texts written every way JSON can be: values, keys, comments, spaces and line breaks picked by chance, from
/// the same seeds each time.
/// </summary>
public class JsonTextInAnyTextTests
{
    private const int Texts = 3000;
    private static readonly JsonDocumentOptions Lenient = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    [Fact]
    public void Setting_a_value_changes_only_that_value()
    {
        for (int seed = 0; seed < Texts; seed++)
        {
            var any = new AnyText(seed);
            string text = any.Object(3);
            string[] path = any.Path();
            string[] order = any.Shuffled()[1..];
            var expected = Parse(text);
            if (!SetIn(expected, path, order, out var keys, out int depth))
            {
                Assert.Throws<JsonTextException>(() => JsonText.Set(text, path, "[7]", order));
                continue;
            }

            string? was = JsonText.Get(text, path);
            string changed = JsonText.Set(text, path, "[7]", order);

            string about = $"Seed {seed}, {string.Join('/', path)}:\n{text}\n\nbecame\n\n{changed}";
            Assert.True(JsonNode.DeepEquals(expected, Parse(changed)), about);
            Assert.True(JsonText.Get(changed, path) == "[7]", about);
            Assert.True(JsonText.Set(changed, path, "[7]", order) == changed, about);
            if (was is not null)
            {
                Assert.True(JsonText.Set(changed, path, was, order) == text, about);
                continue;
            }

            Assert.True(keys.SequenceEqual(KeysAt(Parse(changed), path[..depth])), about);
            Assert.True(IsWithin(text, changed), about);

            // One gets the comma it lacked, and one is cut in two when the closing brace stood on it after a comment.
            Assert.True(LinesChanged(text, changed) <= 2, about);
        }
    }

    [Fact]
    public void Removing_a_key_takes_only_that_key()
    {
        for (int seed = 0; seed < Texts; seed++)
        {
            var any = new AnyText(seed);
            string text = any.Object(3);
            string[] path = any.Path();
            var expected = Parse(text);
            bool there = RemoveIn(expected, path);

            string changed = JsonText.Remove(text, path);

            string about = $"Seed {seed}, {string.Join('/', path)}:\n{text}\n\nbecame\n\n{changed}";
            Assert.True(JsonNode.DeepEquals(expected, Parse(changed)), about);
            Assert.True(there ? changed.Length < text.Length : changed == text, about);
            Assert.True(IsWithin(changed, text), about);
        }
    }

    [Fact]
    public void Putting_back_what_was_cut_gives_the_text_to_the_character()
    {
        for (int seed = 0; seed < Texts; seed++)
        {
            var any = new AnyText(seed);
            string text = any.Object(3);
            string[] path = any.Path();
            var expected = Parse(text);
            if (!RemoveIn(expected, path))
            {
                Assert.Throws<JsonTextException>(() => JsonText.Cut(text, path));
                continue;
            }

            string json = JsonText.Get(text, path)!;
            string? next = KeysAt(Parse(text), path[..^1]).SkipWhile(key => key != path[^1]).Skip(1).FirstOrDefault();
            foreach (bool above in new[] { false, true })
            {
                var (changed, cut) = JsonText.Cut(text, path, above);

                string about = $"Seed {seed}, {string.Join('/', path)}, {above}:\n{text}\n\nbecame\n\n{changed}";
                Assert.True(JsonNode.DeepEquals(expected, Parse(changed)), about);
                Assert.True(IsWithin(changed, text), about);
                Assert.True(above || changed == JsonText.Remove(text, path), about);
                Assert.True(JsonText.PutBack(changed, path, json, cut, next) == text, about);
                Assert.True(JsonText.PutBack(text, path, json, cut, next) is null, about);
            }
        }
    }

    [Fact]
    public void Renaming_a_key_changes_only_the_key()
    {
        for (int seed = 0; seed < Texts; seed++)
        {
            var any = new AnyText(seed);
            string text = any.Object(3);
            string[] path = any.Path();
            if (JsonText.Get(text, path) is not { } value)
            {
                Assert.Throws<JsonTextException>(() => JsonText.Rename(text, path, "new"));
                continue;
            }

            string[] renamed = [.. path[..^1], "n\"🚪"];
            string changed = JsonText.Rename(text, path, renamed[^1]);

            string about = $"Seed {seed}, {string.Join('/', path)}:\n{text}\n\nbecame\n\n{changed}";
            Assert.True(JsonText.Get(changed, renamed) == value, about);
            Assert.True(JsonText.Get(changed, path) is null, about);
            Assert.True(KeysAt(Parse(text), path[..^1]).Select(key => key == path[^1] ? renamed[^1] : key).SequenceEqual(KeysAt(Parse(changed), path[..^1])), about);
            Assert.True(JsonText.Rename(changed, renamed, path[^1]) == text, about);
        }
    }

    [Fact]
    public void A_key_lands_in_another_text_with_its_value_and_all_its_comments()
    {
        for (int seed = 0; seed < Texts; seed++)
        {
            var any = new AnyText(seed);
            string from = any.Object(3);
            string[] at = any.Path();
            string text = any.Object(3);
            string[] path = [.. any.Path()[..^1], "new"];
            string[] order = ["new", .. any.Shuffled()[1..]];
            if (JsonText.Get(from, at) is not { } json || !SetIn(Parse(text), path, order, out var keys, out int depth))
            {
                continue;
            }

            var notes = JsonText.Notes(from, at);
            string changed = JsonText.Set(text, path, json, order, notes);

            string about = $"Seed {seed}, {string.Join('/', at)} of\n{from}\n\nto {string.Join('/', path)} of\n{text}\n\ngave\n\n{changed}";
            var expected = Parse(text);
            Place(expected, path, JsonNode.Parse(json, documentOptions: Lenient));
            Assert.True(JsonNode.DeepEquals(expected, Parse(changed)), about);
            Assert.True(keys.SequenceEqual(KeysAt(Parse(changed), path[..depth])), about);
            Assert.True(IsWithin(text, changed), about);
            foreach (string comment in notes.Above.Append(notes.Beside ?? string.Empty))
            {
                Assert.True(Said(changed).Contains(Said(comment)), about);
            }
        }
    }

    [Fact]
    public void Changing_texts_leaves_everything_else_in_the_value()
    {
        for (int seed = 0; seed < Texts; seed++)
        {
            string text = new AnyText(seed).Object(3);
            var asked = new List<string>();

            string same = JsonText.ChangeTexts(text, value =>
            {
                asked.Add(value);
                return null;
            });
            string changed = JsonText.ChangeTexts(text, _ => "ä");

            Assert.Equal(text, same);
            Assert.All(asked, value => Assert.Equal("// 🚪 \" , }", value));
            Assert.Equal(text.Replace("\"// 🚪 \\\" , }\"", "\"ä\""), changed);
        }
    }

    /// <summary>
    /// A text without spaces and the marks of comments: on a line shared with more keys, a comment that runs to the end
    /// of its line is written with an end of its own.
    /// </summary>
    private static string Said(string text) => string.Concat(text.Where(c => !char.IsWhiteSpace(c) && c is not ('/' or '*')));

    private static void Place(JsonObject document, string[] path, JsonNode? value)
    {
        var at = document;
        foreach (string key in path[..^1])
        {
            at[key] ??= new JsonObject();
            at = at[key]!.AsObject();
        }

        at[path[^1]] = value;
    }

    private static JsonObject Parse(string text) => JsonNode.Parse(text, documentOptions: Lenient)!.AsObject();

    /// <summary>
    /// Does to the document what the text should have done to it, and says whether it can be. When keys were missing,
    /// <paramref name="keys"/> are those the object that gets the first of them should then have, in order, and
    /// <paramref name="depth"/> is how many keys of the path lead to that object.
    /// </summary>
    private static bool SetIn(JsonObject document, string[] path, string[] order, out List<string> keys, out int depth)
    {
        keys = [];
        depth = -1;
        var at = document;
        for (int i = 0; i < path.Length; i++)
        {
            if (!at.ContainsKey(path[i]) && depth < 0)
            {
                keys = KeysWith(at, path[i], order);
                depth = i;
            }

            if (i == path.Length - 1)
            {
                break;
            }

            if (!at.ContainsKey(path[i]))
            {
                at[path[i]] = new JsonObject();
            }

            if (at[path[i]] is not JsonObject next)
            {
                return false;
            }

            at = next;
        }

        at[path[^1]] = new JsonArray(7);
        return true;
    }

    private static List<string> KeysWith(JsonObject at, string key, string[] order)
    {
        var keys = at.Select(member => member.Key).ToList();
        int before = order.Contains(key) ? keys.FindIndex(there => Array.IndexOf(order, there) > Array.IndexOf(order, key)) : -1;
        keys.Insert(before < 0 ? keys.Count : before, key);
        return keys;
    }

    private static IEnumerable<string> KeysAt(JsonNode document, IEnumerable<string> path) =>
        path.Aggregate(document, (at, key) => at[key]!).AsObject().Select(member => member.Key);

    private static bool RemoveIn(JsonObject document, string[] path)
    {
        JsonNode? at = document;
        foreach (string key in path[..^1])
        {
            at = (at as JsonObject)?[key];
        }

        return (at as JsonObject)?.Remove(path[^1]) ?? false;
    }

    /// <summary>Whether the longer text is the shorter one with characters added, and none changed or moved.</summary>
    private static bool IsWithin(string shorter, string longer)
    {
        int found = 0;
        foreach (char c in longer)
        {
            found += found < shorter.Length && shorter[found] == c ? 1 : 0;
        }

        return found == shorter.Length;
    }

    /// <summary>How many lines of the first text aren't in the second, where one run of lines differs.</summary>
    private static int LinesChanged(string before, string after)
    {
        string[] old = before.Split('\n');
        string[] now = after.Split('\n');
        int top = 0;
        while (top < old.Length && top < now.Length && old[top] == now[top])
        {
            top++;
        }

        int bottom = 0;
        while (bottom < old.Length - top && bottom < now.Length - top && old[^(bottom + 1)] == now[^(bottom + 1)])
        {
            bottom++;
        }

        return old.Length - top - bottom;
    }
}
