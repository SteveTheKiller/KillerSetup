using System.IO;
using System.Security.Cryptography;
using KillerSetup.Features.Install;

namespace KillerSetup.Services;

/// <summary>
/// The file that Windows is asked to start with administrator rights: this program again, alone in a folder of its own.
/// .NET Framework reads settings from a file beside a program before any of its code runs, and those can name a library to
/// load. In the Downloads folder anything could have put such a file there. Here the program and its settings file are held
/// open, so neither can be replaced until this is disposed.
/// </summary>
internal sealed class OwnCopy : IDisposable
{
    private const string Settings = """
        <?xml version="1.0" encoding="utf-8"?>
        <configuration><startup><supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8"/></startup></configuration>
        """;

    private readonly string _folder;
    private readonly List<FileStream> _held = [];

    internal string Program { get; }

    internal OwnCopy(string program, string folder)
    {
        (_folder, Program) = (folder, Path.Combine(folder, "KillerSetup.exe"));
        try
        {
            using var original = new FileStream(program, FileMode.Open, FileAccess.Read, FileShare.Read);
            Directory.CreateDirectory(folder);
            using (var to = new FileStream(Program, FileMode.CreateNew, FileAccess.Write, FileShare.None)) original.CopyTo(to);
            File.WriteAllText(Program + ".config", Settings);
            _held.Add(new(Program, FileMode.Open, FileAccess.Read, FileShare.Read));
            _held.Add(new(Program + ".config", FileMode.Open, FileAccess.Read, FileShare.Read));
            // Both were free for a moment between the writing and the holding.
            original.Position = 0;
            if (!Hash(original).SequenceEqual(Hash(_held[0])) || new StreamReader(_held[1]).ReadToEnd() != Settings) throw new InstallException(Problem.NotVerified);
        }
        catch { Dispose(); throw; }
    }

    private static byte[] Hash(Stream file) { using var hash = SHA256.Create(); return hash.ComputeHash(file); }

    /// <summary>The program may still be ending, so this tries for a few seconds.</summary>
    public void Dispose()
    {
        foreach (var file in _held) file.Dispose();
        for (int tries = 0; tries < 20 && Directory.Exists(_folder); tries++)
        {
            try { Directory.Delete(_folder, recursive: true); return; }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { Thread.Sleep(100); }
        }
    }
}
