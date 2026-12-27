using System.IO;
using System.Security.Cryptography;
using KillerSetup.Services;

namespace KillerSetup.Features.About
{
    /// <summary>
    /// What the About card says: version, release date and the program's own SHA-256, all read from this file.
    /// The family's controller also reads the signature and looks for updates, and both go online (a signature
    /// check asks whether the certificate was revoked). KillerSetup has no network code yet, so those rows stay hidden.
    /// </summary>
    internal sealed class AboutController(IAboutHost host)
    {
        internal async void Show()
        {
            host.Version = "v" + AppInfo.Version;
            host.ReleaseDate = AppInfo.ReleaseDate;
            host.Sha256 = host.Loc("Str_About_Computing");
            host.ShowCard();
            host.Sha256 = await Task.Run(OwnHash);
        }

        // Shell/About.cs calls these from controls this card keeps hidden.
        internal void OpenReleaseNotes() { }
        internal void Update() { }
        internal void SetStartupCheck(bool enabled) { }

        /// <summary>Two lines of 32, as on every About card.</summary>
        private static string OwnHash()
        {
            try
            {
                using var file = File.OpenRead(typeof(AboutController).Assembly.Location);
                using var sha = SHA256.Create();
                string hash = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
                return hash[..32] + "\n" + hash[32..];
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return "?"; }
        }
    }
}
