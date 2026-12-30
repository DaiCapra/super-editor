using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace SuperEditor.Projects;

/// <summary>
/// Windows' own dialog for picking a folder. It runs on a thread of its own, so the window goes on drawing behind it, and
/// <see cref="Take"/> has what was picked once it's closed.
/// </summary>
/// <param name="ask">What asks for a folder over a window. Without one, it's Windows' dialog.</param>
public sealed class FolderDialog(Func<nint, string?>? ask = null)
{
    private const uint PickFolders = 0x20;
    private const uint OnlyFiles = 0x40;
    private const uint FilePath = 0x80058000;

    private Task<string?>? _asking;

    /// <summary>Whether this system has the dialog.</summary>
    public static bool IsSupported => OperatingSystem.IsWindows();

    /// <summary>Whether it was opened and what was picked hasn't been taken yet.</summary>
    public bool IsOpen => _asking is not null;

    /// <summary>Opens the dialog over a window, unless it's open already.</summary>
    public void Show(nint owner)
    {
        if (!OperatingSystem.IsWindows() || _asking is not null)
        {
            return;
        }

        _asking = AskAside(owner, ask ?? Ask);
    }

    /// <summary>The folder that was picked, once, or null while the dialog is open and when it was closed without one.</summary>
    /// <exception cref="COMException">Windows couldn't show the dialog.</exception>
    public string? Take()
    {
        if (_asking is not { IsCompleted: true } asked)
        {
            return null;
        }

        _asking = null;
        return asked.GetAwaiter().GetResult();
    }

    /// <summary>Asks on a thread that's set up for it, which the ones of tasks aren't.</summary>
    [SupportedOSPlatform("windows")]
    private static Task<string?> AskAside(nint owner, Func<nint, string?> ask)
    {
        var asking = new TaskCompletionSource<string?>();
        var thread = new Thread(() =>
        {
            try
            {
                asking.SetResult(ask(owner));
            }
            catch (Exception exception)
            {
                asking.SetException(exception);
            }
        })
        { IsBackground = true, Name = "Folder dialog" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return asking.Task;
    }

    [SupportedOSPlatform("windows")]
    private static string? Ask(nint owner)
    {
        var dialog = Make();
        try
        {
            // It answers with an error when it's closed without a folder.
            if (dialog.Show(owner) != 0)
            {
                return null;
            }

            dialog.GetResult(out var item);
            item.GetDisplayName(FilePath, out string path);
            return path;
        }
        finally
        {
            Marshal.FinalReleaseComObject(dialog);
        }
    }

    /// <summary>The dialog, set to pick a folder and not shown yet.</summary>
    [SupportedOSPlatform("windows")]
    internal static IFileDialog Make()
    {
        var kind = Type.GetTypeFromCLSID(new Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7"), throwOnError: true)!;
        var dialog = (IFileDialog)Activator.CreateInstance(kind)!;
        dialog.GetOptions(out uint options);
        dialog.SetOptions(options | PickFolders | OnlyFiles);
        dialog.SetTitle("Add a project");
        dialog.SetOkButtonLabel("Add project");
        return dialog;
    }

    /// <summary>Windows' IFileDialog. Its methods are found by their order, so the ones that aren't used are here too, up to the last that is.</summary>
    [ComImport, Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IFileDialog
    {
        [PreserveSig]
        int Show(nint owner);

        void SetFileTypes(uint count, nint types);

        void SetFileTypeIndex(uint index);

        void GetFileTypeIndex(out uint index);

        void Advise(nint events, out uint cookie);

        void Unadvise(uint cookie);

        void SetOptions(uint options);

        void GetOptions(out uint options);

        void SetDefaultFolder(IShellItem folder);

        void SetFolder(IShellItem folder);

        void GetFolder(out IShellItem folder);

        void GetCurrentSelection(out IShellItem item);

        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);

        void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);

        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);

        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string label);

        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);

        void GetResult(out IShellItem item);
    }

    /// <summary>Windows' IShellItem, up to what gives its path.</summary>
    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellItem
    {
        void BindToHandler(nint context, ref Guid handler, ref Guid kind, out nint result);

        void GetParent(out IShellItem parent);

        void GetDisplayName(uint form, [MarshalAs(UnmanagedType.LPWStr)] out string name);
    }
}
