using System.Reflection;

namespace KillerSetup.Services
{
    /// <summary>The app's name, its repository and the build stamps baked into the assembly.</summary>
    internal static class AppInfo
    {
        internal const string DisplayName = "KillerSetup";
        internal const string GitHubRepo = "SteveTheKiller/KillerSetup";
        internal const string ExeName = "KillerSetup.exe";

        /// <summary>A second program the shared update code renews with this one. There is none.</summary>
        internal static string UpdateCompanionPath => string.Empty;
        internal static string UpdateCompanionArguments => string.Empty;
        internal static string UpdateCompanionName => string.Empty;

        internal static string Version =>
            Assembly.GetExecutingAssembly()
                    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? "0.1.0";

        /// <summary>Baked in from the csproj's ReleaseDate.</summary>
        internal static string ReleaseDate =>
            Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>()
                    .FirstOrDefault(a => a.Key == "ReleaseDate")?.Value ?? string.Empty;
    }
}
