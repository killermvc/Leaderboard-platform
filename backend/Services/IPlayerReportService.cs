using Leaderboard.Dtos;

namespace Leaderboard.Services;

public interface IPlayerReportService
{
    Task<PlayerReportReceiptDto> SubmitAsync(int reporterUserId, int targetUserId, PlayerReportSubmitDto request);
}
