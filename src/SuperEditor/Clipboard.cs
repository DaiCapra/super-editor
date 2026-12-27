using System.Runtime.InteropServices;

namespace SuperEditor;

/// <summary>Windows' clipboard, for text that's copied outside a text field. Super keeps the one its fields use to itself.</summary>
internal static class Clipboard
{
    /// <summary>How often to ask for the clipboard, which another program may have for a moment.</summary>
    private const int Tries = 5;

    /// <summary>Puts this text on the clipboard, in place of what's there. Without the clipboard it leaves it as it is.</summary>
    public static void Copy(string text)
    {
        if (!Open())
        {
            return;
        }

        try
        {
            nint memory = Marshal.StringToHGlobalUni(text);
            WindowsApi.EmptyClipboard();

            // The memory is Windows' own from here on, unless it didn't take it.
            if (WindowsApi.SetClipboardData(WindowsApi.CfUnicodeText, memory) == 0)
            {
                Marshal.FreeHGlobal(memory);
            }
        }
        finally
        {
            WindowsApi.CloseClipboard();
        }
    }

    private static bool Open()
    {
        for (int i = 0; i < Tries; i++)
        {
            // It needs a window of the program's own: without one, Windows refuses what's put there after it's emptied.
            if (WindowsApi.OpenClipboard(WindowsApi.GetActiveWindow()))
            {
                return true;
            }

            Thread.Sleep(5);
        }

        return false;
    }
}
