using System.Runtime.InteropServices;
using static SuperEditor.WindowsApi;

namespace SuperEditor.Play;

/// <summary>
/// Lets a game play inside the editor's window when both of them get their windows from GLFW, as every Super game does.
/// <para>
/// GLFW marks each window it makes with a property named "GLFW", whose value is a pointer of the program that made it.
/// Whenever it looks for events it takes that mark from the active window and follows the pointer. A game inside the
/// editor shares its input with it, so the active window it finds is the editor's, and following a pointer of another
/// program crashes the game. GLFW has no option for this and a game may be built with any Super, so it's put right here: the
/// editor's own GLFW is given another name for its mark, and the game finds none.
/// </para>
/// <para>
/// The name is swapped where GLFW calls Windows: the three calls that set, read and remove a property go through the
/// table of what the library imports, and lead here instead. Only this program's copy of the library is changed.
/// </para>
/// </summary>
internal static class GlfwMark
{
    private const string Library = "glfw3.dll";
    private const string Name = "GLFW";
    private const string OwnName = "SuperEditorGlfw";

    /// <summary>The first four letters of <see cref="Name"/> as they are in memory.</summary>
    private const long NameLetters = 0x0057_0046_004C_0047;

    private const uint ReadWrite = 0x04;

    // Where things are in a 64-bit library that Windows has loaded, from its start or from its header.
    private const int HeaderAt = 0x3C;
    private const int KindAt = 24;
    private const short Is64Bit = 0x20B;
    private const int ImportsAt = 24 + 112 + 8;
    private const int ImportSize = 20;
    private const int ImportNameAt = 12;
    private const int ImportCallsAt = 16;

    // The library calls these for as long as the editor runs, and only holds pointers to them.
    private static readonly GetCall Get = (window, name) => GetPropW(window, Own(name));
    private static readonly SetCall Set = (window, name, value) => SetPropW(window, Own(name), value);
    private static readonly GetCall Remove = (window, name) => RemovePropW(window, Own(name));

    private static readonly nint OwnNameText = Marshal.StringToHGlobalUni(OwnName);
    private static bool? _renamed;

    private delegate nint GetCall(nint window, nint name);

    private delegate int SetCall(nint window, nint name, nint value);

    /// <summary>
    /// Gives the mark on the editor's window its own name, and has GLFW use that from now on. It must run on the window's
    /// thread. Says whether the mark is gone from where another program's GLFW looks, and changes nothing when it can't be.
    /// </summary>
    public static bool Rename(nint window)
    {
        _renamed ??= Redirect();
        if (_renamed == true && Marshal.StringToHGlobalUni(Name) is var name)
        {
            if (GetPropW(window, name) is var mark and not 0)
            {
                SetPropW(window, OwnNameText, mark);
                RemovePropW(window, name);
            }

            Marshal.FreeHGlobal(name);
        }

        return _renamed == true;
    }

    private static nint Own(nint name) =>
        Marshal.ReadInt64(name) == NameLetters && Marshal.ReadInt16(name, sizeof(long)) == 0 ? OwnNameText : name;

    private static bool Redirect()
    {
        nint library = GetModuleHandleW(Library);
        if (library == 0 || library + Marshal.ReadInt32(library, HeaderAt) is var header && Marshal.ReadInt16(header, KindAt) != Is64Bit)
        {
            return false;
        }

        (string Call, Delegate Instead)[] calls = [(nameof(GetPropW), Get), (nameof(SetPropW), Set), (nameof(RemovePropW), Remove)];
        nint[] slots = [.. calls.Select(call => Slot(library, header, call.Call))];
        if (slots.Contains(0))
        {
            return false;
        }

        // All of them can be written before any is, as GLFW with half of them would lose its window.
        var before = new uint[slots.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            if (!VirtualProtect(slots[i], nint.Size, ReadWrite, out before[i]))
            {
                return false;
            }
        }

        for (int i = 0; i < slots.Length; i++)
        {
            Marshal.WriteIntPtr(slots[i], Marshal.GetFunctionPointerForDelegate(calls[i].Instead));
        }

        for (int i = slots.Length - 1; i >= 0; i--)
        {
            VirtualProtect(slots[i], nint.Size, before[i], out _);
        }

        return true;
    }

    /// <summary>Where a library keeps the address of a call it imports, or zero when it doesn't import it by name.</summary>
    private static nint Slot(nint library, nint header, string call)
    {
        int imports = Marshal.ReadInt32(header, ImportsAt);
        for (nint import = library + imports; imports != 0 && Marshal.ReadInt32(import, ImportNameAt) != 0; import += ImportSize)
        {
            int names = Marshal.ReadInt32(import);
            nint calls = library + Marshal.ReadInt32(import, ImportCallsAt);
            for (int i = 0; names != 0 && Marshal.ReadIntPtr(library + names, i * nint.Size) is var name and not 0; i++)
            {
                // A negative one is imported by its number. Before the name are two bytes that hint at where it is.
                if (name > 0 && Marshal.PtrToStringAnsi(library + name + sizeof(short)) == call)
                {
                    return calls + i * nint.Size;
                }
            }
        }

        return 0;
    }
}
