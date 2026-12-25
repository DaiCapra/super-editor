using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Super;

namespace Crypt;

// What the scene files in content/scenes write beside Super's own components, each called what its struct is called in
// camelCase. The scenes only lay them out: nothing in this small game acts on them yet.

/// <summary>What opens a door.</summary>
[SceneComponent]
public readonly record struct OpensWith(Entity Value);

/// <summary>What a lever opens.</summary>
[SceneComponent]
public readonly record struct Opens(Entity Value);

/// <summary>Where the player comes in.</summary>
[SceneComponent]
public readonly record struct SpawnPoint([Range(0, 3), Description("Which team comes in here.")] int Team = 0);

/// <summary>What plays while the scene is open.</summary>
[SceneComponent]
public readonly record struct Music(string Track, [Range(0, 1)] float Volume = 1f);
