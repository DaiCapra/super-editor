using SuperEditor.Checking;
using SuperEditor.Records;

namespace SuperEditor.Tests.Checking;

public class ContentProblemTests
{
    private static readonly FieldSchema Schema = FieldSchema.Read("""
        {
          "properties": {
            "id": { "type": "string" },
            "chopPower": { "type": "integer" },
            "healing": { "type": "object", "properties": { "amount": { "type": "integer" } } },
            "tags": { "type": "array", "items": { "type": "string" } }
          }
        }
        """);

    [Theory]
    [InlineData("items/axe.json:4: chopPower must be from 0 to 10", "items/axe.json", 4, "chopPower")]
    [InlineData("items/axe.json:1: healing.amount is missing", "items/axe.json", 1, "healing.amount")]
    [InlineData("items/axe.json:7: tags[1] must be text", "items/axe.json", 7, "tags[1]")]
    [InlineData("items/axe.json: Exception: no", "items/axe.json", null, null)]
    [InlineData("content/items: there is no such folder", "content/items", null, null)]
    public void Reads_the_mistakes_the_game_prints(string line, string file, int? at, string? field)
    {
        var problem = ContentProblem.FromGame(line, name => name);

        Assert.Equal((file, at, line), (problem.File, problem.Line, problem.ToString()));
        Assert.Equal(field is not null, problem.ShowsIn(Schema));
        if (field is not null)
        {
            Assert.Equal(field, problem.Field);
        }
    }

    [Theory]
    [InlineData("foo is not a field of Item")]
    [InlineData("healing.foo is not a field of Healing")]
    [InlineData("id axe is already used by items/other.json:2")]
    [InlineData("this file must be an object")]
    public void Knows_which_have_no_field_in_a_form_to_show_beside(string text) =>
        Assert.False(ContentProblem.FromGame("items/axe.json:2: " + text, name => name).ShowsIn(Schema));

    [Theory]
    [InlineData("Loading the crypt")]
    [InlineData("No mistakes in items.")]
    public void Takes_nothing_else_the_game_prints_for_a_mistake_in_a_file(string line) =>
        Assert.Equal(new ContentProblem(null, null, line), ContentProblem.FromGame(line, name => name));

    [Fact]
    public void Takes_a_fix_with_the_mistake_it_is_under()
    {
        string[] printed =
        [
            "    fix: set items/axe weight 1",
            "items/axe.json:4: chopPower must be from 0 to 10",
            "    fix: set items/axe chopPower 10",
            "items/bread.json:1: healing.amount is missing",
        ];

        var problems = ContentProblem.FromGame(printed, name => name);

        Assert.Equal(["set items/axe chopPower 10", null], problems.Select(problem => problem.Fix));
        Assert.Equal(printed[1..], problems.SelectMany(problem => problem.ToString().Split('\n')));
        Assert.Equal("chopPower must be from 0 to 10", problems[0].Text);
    }

    [Fact]
    public void Reads_an_error_the_build_finds_in_a_content_file_and_no_other()
    {
        var scene = ContentProblem.FromBuild(@"content\scenes\crypt.scene(3): error SUPER001: ',' is wrong.", name => name);
        Assert.Equal((@"content\scenes\crypt.scene", 3), (scene.File, scene.Line));

        var problem = ContentProblem.FromBuild(@"content\items\axe.json(3): error SUPER001: ',' is an invalid start of a property name. LineNumber: 2 | BytePositionInLine: 14.", name => "game/" + name);

        Assert.Equal(@"game/content\items\axe.json:3: ',' is an invalid start of a property name.", problem.ToString());
        Assert.Null(ContentProblem.FromBuild("src/Demo/Program.cs(3,4): error CS1002: ; expected", name => name).File);
    }
}
