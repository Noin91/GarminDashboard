namespace GarminDashboard.Services;

public interface IGarminClient
{
    Task<GarminSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default);
}
