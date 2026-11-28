using Leaderboard.Dtos;

namespace Leaderboard.Services;

public interface IPlayerReportService
{
    Task<PlayerReportReceiptDto> SubmitAsync(int reporterUserId, int targetUserId, PlayerReportSubmitDto request);
    Task<List<PlayerReportReporterDto>> GetOwnAsync(int reporterUserId);
    Task<PlayerReportReporterDto?> UpdateNoteAsync(int reporterUserId, int reportId, string? note);
    Task<bool> WithdrawAsync(int reporterUserId, int reportId);
}
