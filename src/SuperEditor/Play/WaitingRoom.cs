using System.Runtime.InteropServices;
using static SuperEditor.WindowsApi;

namespace SuperEditor.Play;

/// <summary>
/// A window no one sees, for a game that's loaded before it's played to open inside. It has a thread of its own: Windows
/// ties the input of a window to that of the ones inside it, and the editor's would stand still with a game that's frozen.
/// </summary>
internal static class WaitingRoom
{
    private static readonly Lock Making = new();
    private static nint _room;

    /// <summary>The game's window in here, or zero when there's none.</summary>
    public static nint Game => _room == 0 ? 0 : GetWindow(_room, GwChild);

    /// <summary>The window, at this size, so a game needn't change its own when it's played.</summary>
    /// <param name="kind">The kind of window it is, which has to be known to Windows already.</param>
    public static nint Open(string kind, int width, int height)
    {
        lock (Making)
        {
            if (_room == 0)
            {
                using var made = new ManualResetEventSlim();
                new Thread(() =>
                {
                    _room = CreateWindowExW(0, kind, "", WsPopup | WsClipChildren, 0, 0, width, height, 0, 0, GetModuleHandleW(null), 0);
                    made.Set();
                    while (_room != 0 && GetMessageW(out var message, 0, 0, 0) > 0)
                    {
                        DispatchMessageW(ref message);
                    }
                }) { IsBackground = true, Name = "Waiting game" }.Start();
                made.Wait();
            }

            SetWindowPos(_room, 0, 0, 0, width, height, SwpNoZOrder | SwpNoActivate | SwpAsync);
            return _room;
        }
    }
}
