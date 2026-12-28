using System.Globalization;
using Super;
using SuperEditor.Keyboard;

namespace SuperEditor.Tests.Keyboard;

public class KeyChordTests
{
    public static TheoryData<string, KeyChord> Written => new()
    {
        { "F", new(Key.F) },
        { "F6", new(Key.F6) },
        { "Ctrl+,", new(Key.Comma, Ctrl: true) },
        { "Ctrl+Shift+F", new(Key.F, Ctrl: true, Shift: true) },
        { "Ctrl+Shift+Alt+Del", new(Key.Delete, Ctrl: true, Shift: true, Alt: true) },
        { "Alt+Num +", new(Key.KeyPadAdd, Alt: true) },
        { "Num 7", new(Key.KeyPad7) },
        { "7", new(Key.D7) },
    };

    [Theory]
    [MemberData(nameof(Written))]
    public void Writes_keys_and_reads_them_back(string text, KeyChord keys)
    {
        Assert.Equal(text, keys.ToString());
        Assert.Equal(keys, KeyChord.Read(text));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Ctrl+")]
    [InlineData("Hyper+F")]
    [InlineData("Ctrl")]
    // The editor keeps these.
    [InlineData("Down")]
    [InlineData("Ctrl+Enter")]
    [InlineData("Escape")]
    public void Reads_nothing_from_what_names_no_shortcut(string? text) => Assert.Null(KeyChord.Read(text));

    [Fact]
    public void Writes_every_key_the_same_way_in_every_language()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("da-DK");
            Assert.All(KeyChord.Keys.Where(key => !KeyChord.IsKept(key)), key => Assert.Equal(new KeyChord(key), KeyChord.Read(KeyChord.NameOf(key))));
            Assert.Equal("Num .", KeyChord.NameOf(Key.KeyPadDecimal));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Theory]
    [InlineData(Key.F6, 0x75)]
    [InlineData(Key.F12, 0x7B)]
    [InlineData(Key.KeyPad3, 0x63)]
    [InlineData(Key.Delete, 0x2E)]
    public void Knows_what_Windows_calls_a_key(Key key, int code) => Assert.Equal(code, WindowsKeys.Of(key));

    [Fact]
    public void Knows_what_Windows_calls_every_key_a_shortcut_can_have()
    {
        if (OperatingSystem.IsWindows())
        {
            var keys = KeyChord.Keys.Where(key => !KeyChord.IsKept(key)).ToList();
            Assert.All(keys, key => Assert.NotEqual(0, WindowsKeys.Of(key)));
            Assert.Distinct(keys.Select(WindowsKeys.Of));
        }
    }
}
