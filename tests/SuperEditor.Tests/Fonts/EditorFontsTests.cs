using SuperEditor.Fonts;

namespace SuperEditor.Tests.Fonts;

public class EditorFontsTests
{
    private const string Yard = """{ "entities": { "0000000000": {} } }""";

    [Fact]
    public void Writes_an_entitys_row_in_the_body_font_and_its_name_over_the_properties_in_the_title_font()
    {
        using var project = TempProject.With(("yard", Yard));
        var session = project.Open();
        using var run = Editor.Start(session);
        session.Select("0000000000");
        run.Ticks(2);

        var row = Assert.Single(run.ShownText, shown => shown.Text == "0000000000" && shown.Size == 13f);
        var title = Assert.Single(run.ShownText, shown => shown.Text == "0000000000" && shown.Size == 15f);

        Assert.Same(EditorFonts.Body, row.Font);
        Assert.Same(EditorFonts.Titles, title.Font);
        Assert.Same(EditorFonts.Titles, Assert.Single(run.ShownText, shown => shown.Text == "Hierarchy").Font);
    }

    /// <summary>A digit of IBM Plex Sans is 0.6 of its size wide, so ten of size 13 are 78 wide. Left to itself, Super makes them 60.</summary>
    [Fact]
    public void Makes_letters_as_big_as_the_size_that_is_asked_for()
    {
        using var project = TempProject.With(("yard", Yard));
        using var run = Editor.Start(project.Open());

        var row = Assert.Single(run.ShownText, shown => shown.Text == "0000000000");

        Assert.Equal(13f, row.Size);
        Assert.InRange(row.Frame.Width, 77f, 79f);
    }
}
