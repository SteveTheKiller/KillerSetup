using System.IO;
using System.Runtime.InteropServices;

namespace KillerSetup.Services;

/// <summary>Lets this windowed program print to the terminal that started it. A pipe or a file that takes one of its streams
/// keeps it, because joining the terminal can put the terminal in its place.</summary>
internal static class CliConsole
{
    private const int Output = -11, Error = -12;

    internal static void AttachToParent()
    {
        bool outputGoesElsewhere = IsRedirected(Output), errorGoesElsewhere = IsRedirected(Error);
        if (!outputGoesElsewhere || !errorGoesElsewhere)
        {
            IntPtr output = GetStdHandle(Output), error = GetStdHandle(Error);
            if (AttachConsole(-1 /* the program that started this one */))
            {
                if (outputGoesElsewhere) SetStdHandle(Output, output);
                if (errorGoesElsewhere) SetStdHandle(Error, error);
            }
        }
        Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
        Console.SetError(new StreamWriter(Console.OpenStandardError()) { AutoFlush = true });
    }

    private static bool IsRedirected(int stream)
    {
        IntPtr handle = GetStdHandle(stream);
        return handle != IntPtr.Zero && handle != new IntPtr(-1) && GetFileType(handle) is 1 or 3;   // a file or a pipe
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AttachConsole(int process);

    [DllImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr GetStdHandle(int stream);

    [DllImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetStdHandle(int stream, IntPtr handle);

    [DllImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint GetFileType(IntPtr handle);
}
