using SuperEditor.Tests.Commands;
using SuperEditor.Tests.Play;
using Xunit.Abstractions;

namespace SuperEditor.Tests.Speed;

/// <summary>The speed of the commands that give a file another name or another folder. These run while no other test does, as those would slow them down.</summary>
[Collection(ProgramsStartedForReal.Name)]
public class FileCommandsSpeedTests(ITestOutputHelper output) : ProjectTests(CommandProject.Sample())
{
    /// <summary>One entity after the other, undo alone took 27 seconds.</summary>
    [Fact]
    public void A_model_that_1000_entities_name_is_renamed_and_given_back_within_a_second()
    {
        Project.Write("big", $"{{ \"entities\": {{ {string.Join(",\n", Enumerable.Range(0, 1000).Select(i => $"\"p{i}\": {{ \"model\": \"models/pillar.glb\" }}"))} }} }}");
        var commands = Project.Commands();

        SpeedBudget.Keeps(
            output,
            TimeSpan.FromSeconds(1),
            _ =>
            {
                commands.Does("rename models/pillar.glb post");
                commands.Does("undo");
            },
            _ => Assert.Contains("models/pillar.glb", Project.Read("big")));
    }
}
