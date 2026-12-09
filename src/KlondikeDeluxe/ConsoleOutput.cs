using System.Runtime.InteropServices;

namespace KlondikeDeluxe;

/// <summary>
/// This is a WinExe, so it has no console of its own. When output is piped it goes
/// straight through; when run from a terminal we attach to the parent's console.
/// Never allocates a new console window.
/// </summary>
internal static class ConsoleOutput
{
    private static bool _ready;

    public static void Line(string text) { Ensure(); Console.Out.WriteLine(text); Console.Out.Flush(); }

    public static void Error(string text) { Ensure(); Console.Error.WriteLine(text); Console.Error.Flush(); }

    private static void Ensure()
    {
        if (_ready) return;
        _ready = true;
        if (GetStdHandle(StdOutputHandle) == IntPtr.Zero)
            AttachConsole(AttachParentProcess);
    }

    private const int StdOutputHandle = -11;
    private const int AttachParentProcess = -1;

    [DllImport("kernel32.dll")] private static extern IntPtr GetStdHandle(int nStdHandle);
    [DllImport("kernel32.dll")] private static extern bool AttachConsole(int dwProcessId);
}
