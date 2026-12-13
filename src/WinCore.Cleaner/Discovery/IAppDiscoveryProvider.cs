using WinCore.Cleaner.Models;

namespace WinCore.Cleaner.Discovery;

public interface IAppDiscoveryProvider
{
    AppSource Source { get; }
    Task<IReadOnlyList<InstalledApp>> DiscoverAsync(CancellationToken cancellationToken = default);
}
