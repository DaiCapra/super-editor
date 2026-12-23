using System.Text;
using SuperEditor.Files;

namespace SuperEditor.Tests.Files;

public class TextFilesTests
{
    private const string Text = "{\r\n  \"tür\": \"🚪\",\n}";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Keeps_the_byte_order_mark_a_file_has_and_adds_none(bool marked)
    {
        using var project = new TempProject();
        string file = project.FileOf("yard");
        File.WriteAllText(file, "{}", new UTF8Encoding(encoderShouldEmitUTF8Identifier: marked));

        Assert.Equal("{}", TextFiles.Read(file));
        TextFiles.Write(file, Text);

        Assert.Equal(marked, File.ReadAllBytes(file).AsSpan().StartsWith(Encoding.UTF8.Preamble));
        Assert.Equal(Text, TextFiles.Read(file));
    }

    [Fact]
    public void Writes_a_new_file_in_a_new_folder_with_nothing_beside_it()
    {
        using var project = new TempProject();
        string file = project.FileOf("props/lamps/torch");

        TextFiles.Write(file, Text);

        Assert.Equal(Encoding.UTF8.GetBytes(Text), File.ReadAllBytes(file));
        Assert.Equal([file], Directory.GetFiles(Path.GetDirectoryName(file)!));
    }

    [Fact]
    public void Leaves_the_file_as_it_was_and_nothing_beside_it_when_it_cannot_be_replaced()
    {
        using var project = new TempProject();
        string file = project.Write("yard", "{}");
        string folder = project.FileOf("blocked");
        Directory.CreateDirectory(folder);

        var problem = Record.Exception(() => TextFiles.Write(folder, Text));

        Assert.True(problem is IOException or UnauthorizedAccessException, $"{problem}");
        Assert.Equal([file], Directory.GetFiles(project.Scenes));
        Assert.Equal("{}", File.ReadAllText(file));
    }

    [Fact]
    public void Waits_for_a_program_that_has_the_file_open_for_an_instant()
    {
        using var project = new TempProject();
        string file = project.Write("yard", "{}");
        var open = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);

        // A thread of its own, so it lets go on time however busy the other tests keep the shared ones.
        var closing = new Thread(() =>
        {
            Thread.Sleep(60);
            open.Dispose();
        });
        closing.Start();

        TextFiles.Write(file, Text);

        closing.Join();
        Assert.Equal(Text, TextFiles.Read(file));
        Assert.Equal([file], Directory.GetFiles(project.Scenes));
    }

    [Fact]
    public void Refuses_a_file_whose_letters_it_would_lose()
    {
        using var project = new TempProject();
        string file = project.FileOf("yard");
        File.WriteAllBytes(file, [.. "{ \"t"u8, 0xFC, .. "r\": 1 }"u8]);

        var problem = Assert.Throws<IOException>(() => TextFiles.Read(file));

        Assert.Equal("yard.json isn't UTF-8 text. Save it as UTF-8 in a text editor first.", problem.Message);
    }
}
