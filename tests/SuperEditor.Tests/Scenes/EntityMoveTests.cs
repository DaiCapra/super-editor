using SuperEditor.Scenes;

namespace SuperEditor.Tests.Scenes;

public class EntityMoveTests
{
    [Theory]
    [InlineData("door", "hall/gate")]
    [InlineData("door/handle", "hall/gate/handle")]
    [InlineData("door-2", null)]
    [InlineData("hall", null)]
    public void Takes_along_what_is_under_the_entity_and_nothing_else(string path, string? moved)
    {
        var move = new EntityMove("crypt", "door", "hall/gate");

        Assert.Equal(moved, move.Moved(path));
        if (moved is not null)
        {
            Assert.Equal(path, move.Back().Moved(moved));
        }
    }
}
