using SuperEditor.Files;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>
/// Moves what an entity writes over the scene it places into that scene's own file, for <c>scene apply</c>, so that every
/// place gets it. When the value is of an entity that the placed scene has from yet another one, it's written over that one
/// there, and doesn't go deeper.
/// </summary>
internal static class SceneApply
{
    public static CommandResult Run(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string entity = call.Arguments.Next();
        if (!call.Arguments.Any)
        {
            return All(call, tree, entity);
        }

        string value = call.Arguments.Next();
        call.Arguments.End();
        return One(call, tree, entity, value);
    }

    /// <summary>
    /// Moves everything an entity changes of what it places. What can't go there stays where it is, and the answer says why.
    /// </summary>
    private static CommandResult All(CommandCall call, SceneTree tree, string entity)
    {
        string placed = tree.PlacedBy(entity)
            ?? throw new CommandRefused($"{tree.Name}: {entity} places no scene, so what it has is its own already.");
        var applied = new List<string>();
        var left = new List<string>();
        foreach (string change in PlacedChanges.Of(tree.Read()!.Find(entity)!))
        {
            try
            {
                One(call, tree, entity, change);
                applied.Add(change);
            }
            catch (CommandRefused refused)
            {
                left.Add(refused.Message);
            }
        }

        return applied.Count == 0
            ? throw new CommandRefused(left.Count == 0 ? $"{tree.Name}: {entity} changes nothing of {placed}, so there's nothing to apply." : string.Join(' ', left))
            : new CommandResult(true, $"{placed} has {Wording.Listed(applied)} of {tree.Name} {entity} now, everywhere it's placed.{Wording.Lines("This stayed where it is:", left)}");
    }

    private static CommandResult One(CommandCall call, SceneTree tree, string entity, string value)
    {
        var here = SceneValue.Of(call.Values, tree, entity, value);
        string placed = tree.PlacedBy(entity)
            ?? throw new CommandRefused($"{tree.Name}: {entity} places no scene, so what it has is its own already.");
        var source = SceneTree.Of(call, placed);
        if (source.Whole() is not { } whole)
        {
            throw new CommandRefused($"{tree.Name}: {entity} places {placed}, which can't be read. Fix {source.File} by hand first.");
        }

        string inside = ScenePath.ParentOf(here.Component) ?? "";
        string component = ScenePath.NameOf(here.Component);
        if (here.ComponentJson == "null")
        {
            throw TakenOut(source, whole, here, entity, placed);
        }

        tree.CheckInside(entity, here.Component);
        string json = here.Json ?? throw new CommandRefused($"{here.Name} isn't set here, so there's nothing to apply.");
        if (inside.Length == 0 && whole.Scene.Entities is not [_])
        {
            throw new CommandRefused($"{tree.Name}: {entity} only holds what's in {placed}, which has {(whole.Scene.Entities.Count == 0 ? "no entities" : "several entities")} at its top and so none that its {component} could go to.");
        }

        // The main value written alone is the whole component.
        string[] fields = JsonValues.IsObject(here.ComponentJson) ? here.Fields : [];
        CheckWhole(source, whole, inside, component, fields);
        json = Renamed(tree, entity, here, source, whole, json);

        var (holder, key) = Holder(source, inside, component);
        var there = new SceneValue(call.Values, source, holder, source.At(holder), [key, .. fields], $"{source.Name}: {holder} {string.Join('.', fields.Prepend(key))}");
        if (there.ComponentJson == "null")
        {
            throw new CommandRefused($"{source.Name}: {holder} takes {key} out of the scene it places, so it has nothing to change there. {SceneValue.Command(source.Name, holder, key, null)} puts it back.");
        }

        var before = Others(call, tree, entity, placed, inside, component);
        Write(call.Values, source, there, json);
        TakeAway(call.Values, tree, here, fields);
        var after = Others(call, tree, entity, placed, inside, component);
        return new CommandResult(true, $"{there.Name} is {JsonValues.Spaced(JsonFiles.Parse(json))}, and {tree.Name} {entity} has it from there.{Following(before, after)}");
    }

    /// <summary>What the answer says of the other places of the scene, by what each had before and has now.</summary>
    private static string Following(List<(string Place, string? Json)> before, List<(string Place, string? Json)> after)
    {
        string[] following = [.. before.Zip(after).Where(pair => !JsonValues.Same(pair.First.Json, pair.Second.Json)).Select(pair => pair.First.Place)];
        return following.Length == 0 ? " No other place changes with it."
            : $" {Wording.Listed(following)} {(following.Length == 1 ? "follows" : "follow")} it too.";
    }

    /// <summary>
    /// The refusal for something that's taken out. What's gone from the scene itself can still be changed or named by any
    /// other place of it, so that isn't done along with this.
    /// </summary>
    private static CommandRefused TakenOut(SceneTree source, WholeScene whole, SceneValue here, string entity, string placed)
    {
        string back = SceneValue.Command(here.Scene, entity, here.Component, null);
        string everywhere = "";
        if (whole.FindInside(here.Component) is not null)
        {
            var (holder, key) = Holder(source, here.Component, "");
            everywhere = key.Length == 0
                ? $"scene remove {CommandArguments.Written(placed)} {CommandArguments.Written(holder)}"
                : TakeOut(holder, key);
        }
        else if ((ScenePath.ParentOf(here.Component) is not { } inside || whole.FindInside(inside) is not null) && (here.Component.Contains(ScenePath.Separator) || whole.Scene.Entities is [_]))
        {
            var (holder, key) = Holder(source, ScenePath.ParentOf(here.Component) ?? "", ScenePath.NameOf(here.Component));
            bool own = source.Read()!.Find(holder)!.Has(key);
            everywhere = own ? SceneValue.Command(placed, holder, key, null) : TakeOut(holder, key);
        }

        return new CommandRefused($"{here.Scene}: {here.Component} is taken out of {entity}, and only a value can be applied to {placed}."
            + (everywhere.Length == 0 ? "" : $" To take it out everywhere, run {back} and then {everywhere}."));

        string TakeOut(string holder, string key) => $"scene take-out {CommandArguments.Written(placed)} {CommandArguments.Written(holder)} {CommandArguments.Written(key)}";
    }

    /// <summary>Refuses one value of a component that the source lacks, when that can't be there with this value alone.</summary>
    private static void CheckWhole(SceneTree source, WholeScene whole, string inside, string component, string[] fields)
    {
        var target = inside.Length == 0 ? whole.Scene.Entities[0] : whole.FindInside(inside)!;
        bool alone = component == SceneTransform.Component || source.Texts.FieldsOf(component) is { } known && known.Names.All(name => name == fields.FirstOrDefault() || !known.Requires(name));
        if (fields.Length > 0 && !target.Has(component) && !alone)
        {
            throw new CommandRefused($"{source.Name} has no {component} on {target.Path} for {string.Join('.', fields)} to go in. Apply the whole {component}.");
        }
    }

    /// <summary>
    /// The entity of the source's own file that has what's at a path from the placing one, or that places the scene which has
    /// it, and what the component is called there.
    /// </summary>
    /// <param name="component">The component, or nothing to look for the entity itself.</param>
    private static (string Entity, string Key) Holder(SceneTree source, string inside, string component)
    {
        var scene = source.Read()!;
        var at = scene.Entities is [var top] ? top : null;
        var children = at?.Children ?? scene.Entities;
        string[] names = inside.Length == 0 ? [] : inside.Split(ScenePath.Separator);
        int down = 0;
        while (down < names.Length && children.FirstOrDefault(child => child.Name == names[down]) is { } next)
        {
            at = next;
            children = next.Children;
            down++;
        }

        return (at!.Path, string.Join(ScenePath.Separator, names.Skip(down).Concat(component.Length == 0 ? [] : [component])));
    }

    /// <summary>
    /// The value with the entities it names by the paths they have in the source. One that isn't in there can't be named from
    /// its file, so that's refused.
    /// </summary>
    private static string Renamed(SceneTree tree, string entity, SceneValue here, SceneTree source, WholeScene whole, string json)
    {
        var known = tree.Paths();
        string? top = whole.Scene.Entities is [var only] ? only.Path : null;
        IReadOnlyList<string> keys = JsonValues.IsObject(here.ComponentJson) ? [here.Component, .. here.Fields] : [here.Component];
        var paths = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string text in tree.Texts.Named(keys, JsonFiles.Parse(json), known.Contains))
        {
            paths[text] = There(text) ?? throw new CommandRefused($"{here.Name} names {text}, which isn't in {source.Name}, so that scene can't say so. It has to stay here.");
        }

        return paths.Count == 0 ? json : JsonText.ChangeTexts(json, text => paths.GetValueOrDefault(text));

        string? There(string text) =>
            text == entity ? top
            : !ScenePath.IsUnder(text, entity) || whole.FindInside(text[(entity.Length + 1)..]) is null ? null
            : ScenePath.Join(top ?? "", text[(entity.Length + 1)..]);
    }

    /// <summary>Lays the value over what the source has, so that what it doesn't write stays there as it is.</summary>
    internal static void Write(RecordedValues values, SceneTree source, SceneValue there, string json)
    {
        var schema = source.Texts.FieldsOf(there.Component);
        string? was = there.ComponentJson;
        if (was is null || (there.Fields.Length > 0 && !JsonValues.IsObject(was)))
        {
            there.Set(json);
        }
        else if (there.Fields.Length == 0 && JsonValues.IsObject(was) != JsonValues.IsObject(json))
        {
            // One of the two is only the main value, which is that field of the other.
            if (JsonValues.IsObject(was))
            {
                Lay(values, source.File, [.. there.ComponentAt, SceneComponent.ValueField], json, SceneTexts.FieldOf(schema, SceneComponent.ValueField), schema?.Names);
            }
            else
            {
                values.Set(source.File, there.ComponentAt, JsonValues.Spaced(SceneComponent.Over(JsonFiles.Parse(was), JsonFiles.Parse(json))));
            }
        }
        else
        {
            var field = there.Fields.Aggregate(schema, (known, key) => SceneTexts.FieldOf(known, key));
            var holder = there.Fields.SkipLast(1).Aggregate(schema, (known, key) => SceneTexts.FieldOf(known, key));
            bool isTransform = ScenePath.NameOf(there.Component) == SceneTransform.Component;
            Lay(values, source.File, [.. there.ComponentAt, .. there.Fields], json, field, isTransform ? SceneTransform.Order : holder?.Names);
        }
    }

    /// <summary>Writes a value over another as the game does: an object's fields one by one, and anything else as a whole.</summary>
    /// <param name="order">The order of the fields beside it, for one that isn't there yet.</param>
    private static void Lay(RecordedValues values, string file, string[] at, string json, FieldSchema? schema, IReadOnlyList<string>? order)
    {
        string? was = values.Get(file, at);
        if (JsonValues.IsObject(was) && JsonValues.IsObject(json) && !IsWhole(schema))
        {
            var inside = schema?.Names is { Count: > 0 } names ? names : ScenePath.NameOf(at[^1]) == SceneTransform.Component ? SceneTransform.Order : null;
            foreach (string key in JsonValues.Keys(json).Distinct())
            {
                Lay(values, file, [.. at, key], JsonText.Get(json, [key])!, SceneTexts.FieldOf(schema, key), inside);
            }
        }
        else
        {
            values.Set(file, at, was is null ? json : JsonListText.Change(was, JsonValues.Spaced(JsonFiles.Parse(json))), order);
        }
    }

    /// <summary>Whether an object is one value, such as a curve or a dictionary, which is replaced and not gone into.</summary>
    private static bool IsWhole(FieldSchema? schema) => schema is not null && (schema.Kind is not null || schema.Entries is not null || schema.Ways.Any(IsWhole));

    /// <summary>Takes the value out of the placing entity, with what would be left empty round it.</summary>
    private static void TakeAway(RecordedValues values, SceneTree tree, SceneValue here, string[] fields)
    {
        int keep = fields.Length;
        while (keep > 0 && JsonValues.Keys(values.Get(tree.File, [.. here.ComponentAt, .. fields[..(keep - 1)]])).Count == 1)
        {
            keep--;
        }

        values.Remove(tree.File, [.. here.ComponentAt, .. fields[..keep]]);
    }

    /// <summary>Every other place of the scene, each with the component as it has it there, or null when it's not there.</summary>
    private static List<(string Place, string? Json)> Others(CommandCall call, SceneTree tree, string entity, string placed, string inside, string component)
    {
        var others = new List<(string, string?)>();
        foreach (var (other, placings) in SceneTree.ThatPlace(call, placed))
        {
            var whole = other.Whole();
            foreach (string placing in placings.Where(placing => other.Name != tree.Name || placing != entity))
            {
                var found = inside.Length == 0 ? whole?.Scene.Find(placing) : whole?.AllInside(placing).FirstOrDefault(one => one.Path == inside).Entity;
                bool has = found is not null && found.Has(component);
                others.Add(($"{other.Name} {placing}", has ? SceneComponent.AsObject(found!.Components[component]).GetRawText() : null));
            }
        }

        return others;
    }
}
