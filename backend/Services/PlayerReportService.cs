using Leaderboard.Dtos;
using Leaderboard.Models;
using Leaderboard.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Leaderboard.Services;

public class PlayerReportService(
    IPlayerReportRepository reportRepository,
    AppDbContext context) : IPlayerReportService
{
    private readonly IPlayerReportRepository _reportRepository = reportRepository;
    private readonly AppDbContext _context = context;

    public async Task<PlayerReportReceiptDto> SubmitAsync(
        int reporterUserId,
        int targetUserId,
        PlayerReportSubmitDto request)
    {
        if (reporterUserId == targetUserId)
            throw new InvalidOperationException("A player cannot report themselves.");
        if (!request.Reason.HasValue || !Enum.IsDefined(request.Reason.Value))
            throw new ArgumentException("A valid report category is required.", nameof(request));
        if (request.Note is not null && request.Note.Length > 500)
            throw new ArgumentException("The optional note cannot exceed 500 UTF-16 code units.", nameof(request));
        if (!await _context.Users.AnyAsync(user => user.Id == targetUserId))
            throw new KeyNotFoundException("Target user was not found.");
        if (request.GameId.HasValue &&
            !await _context.Games.AnyAsync(game => game.Id == request.GameId.Value))
            throw new KeyNotFoundException("Game was not found.");
        if (await _reportRepository.GetOpenPairAsync(reporterUserId, targetUserId) is not null)
            throw new InvalidOperationException("An open report already exists for this player.");

        var report = new PlayerReport
        {
            ReporterUserId = reporterUserId,
            TargetUserId = targetUserId,
            GameId = request.GameId,
            Reason = request.Reason.Value,
            Note = string.IsNullOrEmpty(request.Note) ? null : request.Note,
            Status = PlayerReportStatus.New,
            OpenTargetKey = $"{reporterUserId}:{targetUserId}",
            SubmittedAt = DateTime.UtcNow
        };

        await _reportRepository.CreateAsync(report);
        return new PlayerReportReceiptDto
        {
            Id = report.Id,
            Status = report.Status,
            SubmittedAt = report.SubmittedAt
        };
    }
}
