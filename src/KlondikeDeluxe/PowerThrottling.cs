using System.Runtime.InteropServices;

namespace KlondikeDeluxe;

/// <summary>
/// Windows treats a process with no visible window as background work and, after a
/// couple of seconds, throttles it onto efficiency cores (EcoQoS). Recording frames
/// then runs several times slower. Headless modes opt out so they run at full speed.
/// </summary>
internal static class PowerThrottling
{
    public static void DisableForThisProcess()
    {
        var state = new ProcessPowerThrottlingState
        {
            Version = 1,               // PROCESS_POWER_THROTTLING_CURRENT_VERSION
            ControlMask = ExecutionSpeed,
            StateMask = 0,             // 0 = never throttle execution speed
        };
        // Best effort: on older Windows this simply fails and nothing changes.
        SetProcessInformation(GetCurrentProcess(), ProcessPowerThrottlingClass, ref state, (uint)Marshal.SizeOf<ProcessPowerThrottlingState>());
    }

    private const int ProcessPowerThrottlingClass = 4;
    private const uint ExecutionSpeed = 0x1;

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessPowerThrottlingState
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessInformation(IntPtr process, int infoClass, ref ProcessPowerThrottlingState info, uint size);
}
