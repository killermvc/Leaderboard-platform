using Leaderboard.Models;

namespace Leaderboard.Repositories;

public interface IPlayerReportRepository
{
    Task<PlayerReport?> GetOpenPairAsync(int reporterUserId, int targetUserId);
    Task<PlayerReport> CreateAsync(PlayerReport report);
    Task<List<PlayerReport>> GetByReporterAsync(int reporterUserId);
    Task<PlayerReport?> GetOwnedAsync(int reportId, int reporterUserId);
    Task<PlayerReport> UpdateAsync(PlayerReport report);
    Task DeleteAsync(PlayerReport report);
    Task<List<PlayerReport>> GetAdminQueueAsync(int adminUserId, int limit, int offset);
    Task<PlayerReport?> GetByIdAsync(int reportId);
    Task<int> PurgeClosedBeforeAsync(DateTime cutoff);
}
