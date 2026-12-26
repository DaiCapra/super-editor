namespace SuperEditor.Commands;

/// <summary>Every command the editor has. What lists or runs commands gets them from here.</summary>
public static class CommandList
{
    public static IReadOnlyList<EditorCommand> All { get; } =
    [
        new("scene set", "<scene> <entity> <component.value> <json>",
            "Sets a value of an entity in a scene file, or a whole component when it's named alone. For an entity inside a placed scene, name the one that places it and write the way in before the component, such as flame/pointLight.range.",
            "scene set crypt door/handle transform.position [1, 0, 2]", SceneCommands.Set),
        new("scene unset", "<scene> <entity> <component.value>",
            "Removes a value of an entity from a scene file, or a whole component when it's named alone.",
            "scene unset crypt door/handle transform.scale", SceneCommands.Unset),
        new("scene add", "<scene> <entity> [<json>]",
            "Adds an entity to a scene file, with the components in the JSON or else only a transform.",
            "scene add crypt door/knocker { \"transform\": { \"position\": [0, 1.4, 0.1] } }", SceneCommands.Add),
        new("scene place", "<scene> <placed scene> <entity>",
            "Places a scene in another one, on a new entity.",
            "scene place crypt props/torch torch-back", SceneCommands.Place),
        new("scene copy", "<scene> <entity> <new entity>",
            "Copies an entity with everything under it to a new path in the same scene.",
            "scene copy crypt door side-door", SceneCommands.Copy),
        new("scene move", "<scene> <entity> <parent>",
            "Puts an entity under another one, or at the top of the scene for /. Its transform counts from there then.",
            "scene move crypt lever walls", SceneCommands.Move),
        new("scene rename", "<scene> <entity> <name>",
            "Gives an entity another name, and changes the components that name it by its path.",
            "scene rename crypt door gate", SceneCommands.Rename),
        new("scene remove", "<scene> <entity>",
            "Removes an entity from a scene file, with everything under it. Several go in a JSON list, such as [\"door\", \"lever\"].",
            "scene remove crypt pillars/pillar-4", SceneCommands.Remove),
        new("scene take-out", "<scene> <entity> <path>",
            "Takes an entity or a component out of the scene that an entity places, there only. It's named by its path from that entity, such as flame or flame/pointLight. scene unset puts it back.",
            "scene take-out crypt torch-left flame", SceneCommands.TakeOut),
        new("scene capture", "<new scene>",
            "Saves the entities of the running game as a new scene, as they are at that moment, and says what no scene file can hold.",
            "scene capture before-the-crash", SceneCapture.Run),
        new("scene describe", "<scene>",
            "Prints a scene's tree with its components, and what's wrong with its files.",
            "scene describe crypt", SceneCommands.Describe, CommandEffect.None),
        new("set", "<record> <field> <json>",
            "Sets a field of a content record, or one inside another field, such as healing.amount. Several records are written as a list, such as [\"items/axe\", \"items/torch\"].",
            "set items/axe chopPower 4", RecordCommands.Set),
        new("unset", "<record> <field>",
            "Removes a field from a content record, or one inside another field, so that it has its default again. Several records are written as a list, as for set.",
            "unset items/axe chopPower", RecordCommands.Unset),
        new("add", "<record>",
            "Adds a content record in a file of its own, with a first value for every field that has no default.",
            "add items/pickaxe", RecordCommands.Add),
        new("copy", "<record> <id>",
            "Copies a content record to a new one with another id, in a file beside it.",
            "copy items/axe hatchet", RecordCommands.Copy),
        new("rename", "<record or file> <name>",
            "Gives a content record another id, or a file in the content folder another name, and changes what names it. A file is written with its extension, such as models/axe.glb, and keeps that. It lists the lines of code and content that may still say the old name.",
            "rename items/steel-axe great-axe", FileCommands.Rename),
        new("move", "<record or file> <folder>",
            "Puts a file of the content folder in another folder there, which needn't be there yet, and changes what names it. The file is written as for rename, and a record stays in its catalog.",
            "move models/axe.glb models/tools", FileCommands.Move),
        new("remove", "<record>",
            "Deletes a content record's file, unless another record names it. Several records are written as a list, as for set.",
            "remove items/bread", RecordCommands.Remove),
        new("check", "",
            "Builds the game if it needs it and lists every mistake in its content and its scenes, with the command that fixes it under one when the game knows that. Without a game it's the scenes alone.",
            "check", call => Game(call).Check(), CommandEffect.Game),
        new("schemas refresh", "",
            "Builds the game if it needs it and has it write the schemas of its records and its scenes.",
            "schemas refresh", call => Game(call).Check(forSchemas: true), CommandEffect.Game),
        new("undo", "", "Takes back your own last command that changed something.", "undo", Undo, CommandEffect.History),
        new("redo", "", "Does the command you last undid again.", "redo", Redo, CommandEffect.History),
    ];

    /// <summary>What builds and runs the game, for a command that takes nothing after its name.</summary>
    private static IGameRuns Game(CommandCall call)
    {
        call.Arguments.End();
        return call.Game ?? throw new CommandRefused("There's nothing here that can build and run the project's game.");
    }

    /// <summary>Takes back the last command the caller ran that changed something, whatever others have run since.</summary>
    private static CommandResult Undo(CommandCall call)
    {
        call.Arguments.End();
        var undone = call.History.Undo();
        return new CommandResult(true, $"Took back {undone.Command}.") { Moved = undone.Moved?.Back() };
    }

    /// <summary>Does the command the caller last undid again, until they run another that changes something.</summary>
    private static CommandResult Redo(CommandCall call)
    {
        call.Arguments.End();
        var redone = call.History.Redo();
        return new CommandResult(true, $"Did again {redone.Command}.") { Moved = redone.Moved };
    }
}
