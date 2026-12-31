using SuperEditor.SceneView;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>Every command the editor has. What lists or runs commands gets them from here.</summary>
public static class CommandList
{
    public static IReadOnlyList<EditorCommand> All { get; } =
    [
        new("scene set", "<scene> <entity> <component.value> <json>",
            "Sets a value of an entity in a scene file, or a whole component when it's named alone. Several entities go in a JSON list, such as [\"door\", \"lever\"]. For an entity inside a placed scene, name the one that places it and write the way in before the component, such as flame/pointLight.range.",
            "scene set crypt door/handle transform.position [1, 0, 2]", SceneCommands.Set),
        new("scene unset", "<scene> <entity> <component.value>",
            "Removes a value of an entity from a scene file, or a whole component when it's named alone. Several entities are written as a list, as for scene set.",
            "scene unset crypt door/handle transform.scale", SceneCommands.Unset),
        new("scene change", "<scene> <entity> <json>",
            "Sets several values of an entity in a scene file together, or none when one is refused. The JSON has each by the name that scene set has for it.",
            "scene change crypt torch-left {\"flame/pointLight.range\": 4, \"transform.position\": [1, 0, 2]}", SceneChange.Run),
        new("scene arrange", "<scene> <json>",
            "Moves, turns and scales entities of a scene together. The JSON has each entity by its path, with any of position, rotation and scale. One inside a placed scene, such as torch-left/flame, is changed in that place only.",
            "scene arrange crypt {\"door\": {\"position\": [0, 0, 4]}, \"lever\": {\"position\": [2, 0, 3], \"rotation\": [0, 90, 0]}}", SceneArrange.Run),
        new("scene aim", "<scene> <entity> <position> <target>",
            "Puts an entity with a camera at a point of the world and turns it so that its camera looks at another one. A point is written as for camera place.",
            "scene aim crypt spawn 0,3,5 0,1,0", SceneAim.Run) { First = "scene set crypt spawn camera " + SceneCameraComponent.Start },
        new("scene apply", "<scene> <entity> [<component.value>]",
            "Moves a value that an entity writes over the scene or prefab it places into that one's own file, so that every place of it gets the value. It's named as for scene set. Without one, it's everything the entity changes.",
            "scene apply crypt torch-left flame/pointLight.range", SceneApply.Run) { First = "scene set crypt torch-left flame/pointLight.range 9" },
        new("scene revert", "<scene> <entity>",
            "Takes out everything an entity changes of the scene or prefab it places, but for where it stands and which way it faces. Several go in a JSON list, such as [\"torch-left\", \"torch-right\"].",
            "scene revert crypt torch-left", SceneCopies.Revert) { First = "scene set crypt torch-left flame/pointLight.range 9" },
        new("scene replace", "<scene> <entity> <placed scene>",
            "Has an entity place another scene or prefab where it stands. What it changed stays where the new one has the same entities. Several go in a JSON list, as for scene revert.",
            "scene replace crypt torch-right props/lantern.prefab", SceneCopies.Replace) { First = "prefab new props/lantern" },
        new("scene unpack", "<scene> <entity>",
            "Writes the scene or prefab that an entity places into the scene itself, with what the entity changes in it, so that it no longer follows that one.",
            "scene unpack crypt torch-right", SceneCopies.Unpack),
        new("scene extract", "<scene> <entity> <new scene>",
            "Makes a scene or prefab of its own out of an entity with everything under it, and places that where the entity was. It's a prefab when the name ends in .prefab.",
            "scene extract crypt sarcophagus props/sarcophagus.prefab", SceneExtract.Run),
        new("scene new", "<new scene>",
            "Makes a scene with nothing in it.",
            "scene new cellar", SceneCommands.New),
        new("prefab new", "<new prefab>",
            "Makes a prefab, which is a thing to place in scenes, with one entity in it.",
            "prefab new props/candle", PrefabCommands.New),
        new("prefab variant", "<prefab> <new prefab>",
            "Makes a prefab that's another one but for what's changed in it, and follows that one in the rest.",
            "prefab variant props/torch props/torch-blue", PrefabCommands.Variant),
        new("prefab convert", "<scene>",
            "Makes a scene a prefab with the same name, and has what places it place that. Several entities at its top go under one.",
            "prefab convert props/shelf", PrefabCommands.Convert) { First = "scene extract crypt floor props/shelf" },
        new("scene add", "<scene> <entity> [<json>]",
            "Adds an entity to a scene file, with the components in the JSON or else only a transform.",
            "scene add crypt door/knocker { \"transform\": { \"position\": [0, 1.4, 0.1] } }", SceneCommands.Add),
        new("scene place", "<scene> <placed scene> <entity>",
            "Places a scene or a prefab in a scene, on a new entity. A prefab's name ends in .prefab.",
            "scene place crypt props/torch.prefab torch-back", SceneCommands.Place),
        new("scene copy", "<scene> <entity> <new entity>",
            "Copies an entity with everything under it to a new path in the same scene.",
            "scene copy crypt door side-door", SceneCommands.Copy),
        new("scene move", "<scene> <entity> <parent>",
            "Puts an entity under another one, or at the top of the scene for /. Its transform counts from there then. It lists the lines of code that still have the old path.",
            "scene move crypt lever walls", SceneCommands.Move),
        new("scene rename", "<scene> <entity> <name>",
            "Gives an entity another name, and changes the components that name it by its path. It lists the lines of code that still have the old one.",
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
        new("scene bring", "<scene> <id> <new entity>",
            "Adds an entity of the running game to a scene, with everything under it, as it is at that moment, and says what no scene file can hold. The game says the id. Its place counts from the same parent as in the game, so put it under that one.",
            "scene bring crypt #12.0 goblin", SceneCapture.Bring),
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
        new("select", "<scene> <entity>",
            "Selects an entity in the open editor, and opens its scene when another one is open. Several go in a JSON list, such as [\"door\", \"lever\"].",
            "select crypt door/handle", ViewCommands.Select, CommandEffect.View),
        new("camera frame", "<scene> <entity>",
            "Points the scene view's camera at an entity, from far enough to see all of it. Several go in a JSON list, as for select.",
            "camera frame crypt sarcophagus", ViewCommands.Frame, CommandEffect.View),
        new("camera view", "<view>",
            $"Looks at the scene straight from one side with no perspective, or with perspective again: {string.Join(", ", CameraViews.Names)}.",
            "camera view top", ViewCommands.LookFrom, CommandEffect.View),
        new("camera place", "<position> <target>",
            "Puts the scene view's camera at a point of the world and has it look at another one. A point is x, y and z with commas and no spaces.",
            "camera place 0,6,8 0,1,0", ViewCommands.Place, CommandEffect.View),
        new("check", "",
            "Builds the game if it needs it and lists every mistake in its content and its scenes, with the command that fixes it under one when the game knows that. Without a game it's the scenes alone.",
            "check", call => Game(call).Check(), CommandEffect.Game),
        new("schemas refresh", "",
            "Builds the game if it needs it and has it write the schemas of its records and its scenes.",
            "schemas refresh", call => Game(call).Check(forSchemas: true), CommandEffect.Game),
        new("defender exclude", "",
            "Has Windows Defender leave out the folders a build reads and writes, which makes builds faster: the project, the engine and the packages. Windows asks first.",
            "defender exclude", call => Game(call).LeaveOutOfDefender(true), CommandEffect.Game),
        new("defender include", "",
            "Has Windows Defender look at the folders a build uses again. Windows asks first.",
            "defender include", call => Game(call).LeaveOutOfDefender(false), CommandEffect.Game),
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
