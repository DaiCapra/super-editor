using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace SuperEditor.Play;

/// <summary>
/// Programs that Windows ends with the editor, however that ends. A game that's frozen out of sight would otherwise stay
/// for good when the editor is killed.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class EditorJob
{
    private const int ExtendedLimits = 9;
    private const uint KillOnClose = 0x2000;

    // Held open for as long as the editor runs: Windows closes it with the editor, which is what ends them.
    private static readonly nint Job = Make();

    /// <summary>Has a program, and what it starts from now on, end with the editor.</summary>
    public static void Add(Process process) => AssignProcessToJobObject(Job, process.Handle);

    private static nint Make()
    {
        nint job = CreateJobObjectW(0, 0);
        var limits = new Limits { Flags = KillOnClose };
        SetInformationJobObject(job, ExtendedLimits, ref limits, Marshal.SizeOf<Limits>());
        return job;
    }

    /// <summary>JOBOBJECT_EXTENDED_LIMIT_INFORMATION, of which only the flags are used.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Limits
    {
        public long ProcessTime;
        public long JobTime;
        public uint Flags;
        public nint LeastMemory;
        public nint MostMemory;
        public uint MostProcesses;
        public nint Affinity;
        public uint Priority;
        public uint Scheduling;
        public ulong ReadCount;
        public ulong WriteCount;
        public ulong OtherCount;
        public ulong ReadBytes;
        public ulong WriteBytes;
        public ulong OtherBytes;
        public nint ProcessMemory;
        public nint JobMemory;
        public nint PeakProcessMemory;
        public nint PeakJobMemory;
    }

    [DllImport("kernel32.dll")]
    private static extern nint CreateJobObjectW(nint security, nint name);

    [DllImport("kernel32.dll")]
    private static extern bool SetInformationJobObject(nint job, int kind, ref Limits limits, int size);

    [DllImport("kernel32.dll")]
    private static extern bool AssignProcessToJobObject(nint job, nint process);
}
