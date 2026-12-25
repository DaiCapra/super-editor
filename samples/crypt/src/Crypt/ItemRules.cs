using Super;

namespace Crypt;

/// <summary>Food that gives nothing back is a mistake: it was meant to heal.</summary>
internal sealed class FoodHeals : IContentRule<Item>
{
    public void Check(Item item, RecordProblems problems)
    {
        if (item is { Kind: ItemKind.Food, Healing: null })
        {
            problems.Add(nameof(Item.Healing), "must be set, as food heals", fix: $$"""set items/{{item.Id}} healing { "amount": 10 }""");
        }
    }
}

/// <summary>What an item upgrades to has to chop harder than the item does.</summary>
internal sealed class UpgradesAreStronger(Catalog<Item> items) : IContentRule<Item>
{
    public void Check(Item item, RecordProblems problems)
    {
        if (item.UpgradesTo is { } upgrade && items[upgrade].ChopPower <= item.ChopPower)
        {
            problems.Add(
                nameof(Item.UpgradesTo),
                $"is no upgrade: {upgrade.Id} chops {items[upgrade].ChopPower} and this chops {item.ChopPower}",
                fix: $"unset items/{item.Id} upgradesTo");
        }
    }
}
