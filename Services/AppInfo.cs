using System.Reflection;

namespace KillerSetup.Services
{
    /// <summary>The app's name and the build stamps baked into the assembly. Release links and update names join
    /// it once there is a release to point at.</summary>
    internal static class AppInfo
    {
        internal const string DisplayName = "KillerSetup";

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
