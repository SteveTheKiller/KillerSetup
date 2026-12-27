namespace KillerSetup.Features.Catalog;

/// <summary>What decides which apps can go on this computer.</summary>
/// <param name="HasNet10">The .NET 10 Desktop Runtime is there.</param>
/// <param name="CanElevate">This account is an administrator's, so Windows can ask it for permission.</param>
/// <param name="AlwaysAdministrator">Every program here has administrator rights and Windows never asks: UAC is off, or the
/// account is the built-in Administrator. The apps' installers then install for everyone.</param>
/// <param name="IsElevated">This KillerSetup has administrator rights, always or because it was started with them and
/// couldn't put them down. It can't install for one account then.</param>
public sealed record Computer(bool HasNet10, bool CanElevate, bool AlwaysAdministrator = false, bool IsElevated = false);
