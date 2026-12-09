using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace KlondikeDeluxe;

/// <summary>
/// This is a WinExe, so it has no console of its own. When output is piped it goes
/// straight through as UTF-8 (so suit symbols survive); when run from a terminal we
/// attach to the parent's console. Never allocates a new console window.
/// </summary>
internal static class ConsoleOutput
{
    private static TextWriter? _out, _err;

    public static void Line(string text) { Ensure(); _out!.WriteLine(text); }

    public static void Error(string text) { Ensure(); _err!.WriteLine(text); }

    private static void Ensure()
    {
        if (_out is not null) return;

        if (GetStdHandle(StdOutputHandle) == IntPtr.Zero)
            AttachConsole(AttachParentProcess);

        if (!Console.IsOutputRedirected)
        {
            try { Console.OutputEncoding = Encoding.UTF8; }
            catch (IOException) { /* no real console behind the handle; keep its encoding */ }
        }

        _out = Writer(Console.IsOutputRedirected, Console.OpenStandardOutput, Console.Out);
        _err = Writer(Console.IsErrorRedirected, Console.OpenStandardError, Console.Error);
    }

    private static TextWriter Writer(bool redirected, Func<Stream> open, TextWriter console) =>
        redirected
            ? new StreamWriter(open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)) { AutoFlush = true }
            : console;

    private const int StdOutputHandle = -11;
    private const int AttachParentProcess = -1;

    [DllImport("kernel32.dll")] private static extern IntPtr GetStdHandle(int nStdHandle);
    [DllImport("kernel32.dll")] private static extern bool AttachConsole(int dwProcessId);
}
