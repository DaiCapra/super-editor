using SuperEditor.Commands;

namespace SuperEditor.Tests.Commands;

public class EntityNamesTests
{
    [Fact]
    public void Counts_a_number_in_a_name_as_a_number()
    {
        string[] sorted = ["2", "10", "Door", "door", "door-2", "door-002", "door-10", "door-10-a", "door-a", "door-99999999999999999999", "tree", "tür"];
        string[] expected = [.. sorted.Order(Comparer<string>.Create(EntityNames.Compare))];

        Assert.Equal(["2", "10", "Door", "door", "door-002", "door-2", "door-10", "door-10-a", "door-99999999999999999999", "door-a", "tree", "tür"], expected);
    }

    [Theory]
    [InlineData("door", "door")]
    [InlineData("lamp", "lamp-2")]
    [InlineData("pillar-4", "pillar-6")]
    [InlineData("pillar-5", "pillar-6")]
    [InlineData("crate-09", "crate-10")]
    [InlineData("7", "8")]
    [InlineData("rock-99999999999999999999", "rock-99999999999999999999-2")]
    public void Finds_a_free_name_that_goes_on_counting(string name, string free)
    {
        string[] taken = ["lamp", "pillar", "pillar-4", "pillar-5", "crate-09", "7", "rock-99999999999999999999"];

        Assert.Equal(free, EntityNames.Free(name, taken));
    }

    [Fact]
    public void Is_an_order_that_never_contradicts_itself()
    {
        string[] names = ["", "0", "00", "01", "1", "1a", "a", "a0", "a00", "a01", "a1", "a01b", "a1b", "a1c", "a10", "b", "1-2", "01-1"];
        foreach (string a in names)
        {
            foreach (string b in names)
            {
                Assert.Equal(Math.Sign(EntityNames.Compare(a, b)), -Math.Sign(EntityNames.Compare(b, a)));
                Assert.Equal(a == b, EntityNames.Compare(a, b) == 0);
                Assert.All(names, c => Assert.False(EntityNames.Compare(a, b) < 0 && EntityNames.Compare(b, c) < 0 && EntityNames.Compare(a, c) >= 0, $"{a} {b} {c}"));
            }
        }
    }
}
