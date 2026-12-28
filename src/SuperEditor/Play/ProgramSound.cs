using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace SuperEditor.Play;

/// <summary>Turns the sound of one program off and on, as Windows' volume mixer does, so the program needn't know of it.</summary>
[SupportedOSPlatform("windows")]
internal static class ProgramSound
{
    private const int Playback = 0;
    private const int Active = 1;
    private const int AnyContext = 23;

    /// <summary>
    /// Mutes a program or lets it be heard again, on everything it plays on. Returns whether it plays on anything, which
    /// it doesn't until it has opened its sound.
    /// </summary>
    public static bool Mute(int process, bool muted)
    {
        try
        {
            bool found = false;
            ((IDevices)new DeviceEnumerator()).EnumAudioEndpoints(Playback, Active, out var devices);
            devices.GetCount(out int count);
            for (int i = 0; i < count; i++)
            {
                devices.Item(i, out var device);
                found |= MuteOn(device, process, muted);
            }

            return found;
        }
        catch (Exception exception) when (exception is COMException or InvalidCastException or UnauthorizedAccessException)
        {
            // The device was unplugged meanwhile, or this computer has no sound.
            return false;
        }
    }

    private static bool MuteOn(IDevice device, int process, bool muted)
    {
        bool found = false;
        var kind = typeof(ISessionManager).GUID;
        device.Activate(ref kind, AnyContext, 0, out object manager);
        ((ISessionManager)manager).GetSessionEnumerator(out var sessions);
        sessions.GetCount(out int count);
        for (int i = 0; i < count; i++)
        {
            sessions.GetSession(i, out object session);
            ((ISession)session).GetProcessId(out int owner);
            if (owner == process)
            {
                var nobody = Guid.Empty;
                ((IVolume)session).SetMute(muted, ref nobody);
                found = true;
            }
        }

        return found;
    }

    // Windows' own interfaces. The methods are found by their order, so those that aren't used are here too, up to the last that is.
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class DeviceEnumerator;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevices
    {
        void EnumAudioEndpoints(int flow, int states, out IDeviceList devices);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDeviceList
    {
        void GetCount(out int count);

        void Item(int index, out IDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevice
    {
        void Activate(ref Guid kind, int context, nint options, [MarshalAs(UnmanagedType.IUnknown)] out object made);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISessionManager
    {
        void GetAudioSessionControl();

        void GetSimpleAudioVolume();

        void GetSessionEnumerator(out ISessionList sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISessionList
    {
        void GetCount(out int count);

        void GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISession
    {
        void GetState();

        void GetDisplayName();

        void SetDisplayName();

        void GetIconPath();

        void SetIconPath();

        void GetGroupingParam();

        void SetGroupingParam();

        void RegisterAudioSessionNotification();

        void UnregisterAudioSessionNotification();

        void GetSessionIdentifier();

        void GetSessionInstanceIdentifier();

        void GetProcessId(out int process);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IVolume
    {
        void SetMasterVolume(float level, ref Guid context);

        void GetMasterVolume(out float level);

        void SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, ref Guid context);
    }
}
