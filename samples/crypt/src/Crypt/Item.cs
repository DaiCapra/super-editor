using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Numerics;
using Super;

namespace Crypt;

public enum ItemKind
{
    Tool,
    Weapon,
    Food,
    Key,
}

/// <summary>Something the player can carry, from <c>content/items</c>.</summary>
public sealed record Item(
    string Id,
    [Description("What the player reads in the bag.")] string Name,
    ItemKind Kind,
    [Group("Looks")] ModelRef Model,
    [Range(0, 10), Label("Chop power"), Unit("hp"), ShowIf(nameof(Item.Kind), ItemKind.Tool, ItemKind.Weapon), Description("Health taken by one swing.")] int ChopPower = 1,
    [Range(0, double.PositiveInfinity), Unit("kg")] float Weight = 1f,
    bool Stackable = false,
    [Group("Looks")] Vector3? HeldAt = null,
    Ref<Item>? UpgradesTo = null,
    Healing? Healing = null,
    string[]? Tags = null);

/// <summary>What eating something gives back, and over how long.</summary>
public sealed record Healing(
    [Range(0, 100), Unit("hp")] int Amount,
    [Range(0, double.PositiveInfinity), Unit("s")] float Seconds = 0f);
