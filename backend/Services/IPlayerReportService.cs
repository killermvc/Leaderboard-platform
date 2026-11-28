using Leaderboard.Dtos;
using Leaderboard.Models;

namespace Leaderboard.Services;

public interface IPlayerReportService
{
    Task<PlayerReportReceiptDto> SubmitAsync(int reporterUserId, int targetUserId, PlayerReportSubmitDto request);
    Task<List<PlayerReportReporterDto>> GetOwnAsync(int reporterUserId);
    Task<PlayerReportReporterDto?> UpdateNoteAsync(int reporterUserId, int reportId, string? note);
    Task<bool> WithdrawAsync(int reporterUserId, int reportId);
    Task<List<PlayerReportReviewerDto>> GetAdminQueueAsync(int limit, int offset);
    Task<PlayerReportReviewerDto?> BeginReviewAsync(int adminUserId, int reportId);
    Task<PlayerReportReviewerDto?> CloseAsync(
        int adminUserId,
        int reportId,
        PlayerReportResolution resolution,
        string? internalNote);
    Task<PlayerReportReviewerDto?> GetAdminDetailAsync(int adminUserId, int reportId);
}
