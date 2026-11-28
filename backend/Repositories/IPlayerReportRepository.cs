using Leaderboard.Models;

namespace Leaderboard.Repositories;

public interface IPlayerReportRepository
{
    Task<PlayerReport?> GetOpenPairAsync(int reporterUserId, int targetUserId);
    Task<PlayerReport> CreateAsync(PlayerReport report);
}
