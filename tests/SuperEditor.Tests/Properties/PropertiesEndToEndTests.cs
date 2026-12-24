using Super;

namespace SuperEditor.Tests.Properties;

public class PropertiesEndToEndTests
{
    [Fact]
    public void A_typed_position_is_written_to_the_scenes_file_and_undo_puts_the_file_back()
    {
        using var host = PropertiesHost.Start("door/handle");
        string file = host.Project.FileOf("yard");
        string before = File.ReadAllText(file);

        host.Enter("edit:transform.position.y", "1.5");

        string after = File.ReadAllText(file);
        Assert.Equal(before.Replace("[0.55, 1.1, 0.12]", "[0.55, 1.5, 0.12]"), after);
        Assert.NotEqual(before, after);
        Assert.Equal(["0.55", "1.5", "0.12"], host.Row("position"));

        host.PressWithControl(Key.Z);

        Assert.Equal(before, File.ReadAllText(file));
        Assert.Equal(["0.55", "1.1", "0.12"], host.Row("position"));
    }
}
