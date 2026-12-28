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

        try
        {
            await _reportRepository.CreateAsync(report);
        }
        catch (DbUpdateException exception) when (
            DbUpdateExceptionHelper.IsUniqueConstraintCollision(
                exception,
                "IX_PlayerReports_OpenTargetKey"))
        {
            // A concurrent submission for the same reporter/target won the unique-index race
            // between the pre-check above and this insert. Surface it through the existing
            // "already exists" conflict path instead of a generic 500.
            throw new InvalidOperationException("An open report already exists for this player.");
        }

        return new PlayerReportReceiptDto
        {
            Id = report.Id,
            Status = report.Status,
            SubmittedAt = report.SubmittedAt
        };
    }

    public async Task<List<PlayerReportReporterDto>> GetOwnAsync(int reporterUserId)
    {
        List<PlayerReport> reports = await _reportRepository.GetByReporterAsync(reporterUserId);
        return reports.Select(ToReporterDto).ToList();
    }

    public async Task<PlayerReportReporterDto?> UpdateNoteAsync(
        int reporterUserId,
        int reportId,
        string? note)
    {
        if (note is not null && note.Length > 500)
            throw new ArgumentException("The optional note cannot exceed 500 UTF-16 code units.", nameof(note));

        PlayerReport? report = await _reportRepository.GetOwnedAsync(reportId, reporterUserId);
        if (report is null)
            return null;
        if (report.Status == PlayerReportStatus.InReview)
            throw new InvalidOperationException("A report in review cannot be updated.");
        if (report.Status == PlayerReportStatus.Closed)
            throw new InvalidOperationException("A closed report cannot be updated.");

        report.Note = string.IsNullOrEmpty(note) ? null : note;
        report.UpdatedAt = DateTime.UtcNow;
        await _reportRepository.UpdateAsync(report);
        return ToReporterDto(report);
    }

    public async Task<bool> WithdrawAsync(int reporterUserId, int reportId)
    {
        PlayerReport? report = await _reportRepository.GetOwnedAsync(reportId, reporterUserId);
        if (report is null)
            return false;
        if (report.Status != PlayerReportStatus.New)
            throw new InvalidOperationException("Only New reports can be withdrawn.");

        report.Status = PlayerReportStatus.Closed;
        report.Resolution = PlayerReportResolution.NoAction;
        report.InternalNote = "Reporter withdrew the report while it was New.";
        report.OpenTargetKey = null;
        report.ClosedAt = DateTime.UtcNow;
        report.UpdatedAt = report.ClosedAt;
        await _reportRepository.UpdateAsync(report);
        return true;
    }

    private static PlayerReportReporterDto ToReporterDto(PlayerReport report)
    {
        return new PlayerReportReporterDto
        {
            Id = report.Id,
            TargetUserId = report.TargetUserId,
            Reason = report.Reason,
            Status = report.Status,
            SubmittedAt = report.SubmittedAt,
            UpdatedAt = report.UpdatedAt,
            ClosedAt = report.ClosedAt
        };
    }

    public async Task<List<PlayerReportQueueItemDto>> GetAdminQueueAsync(int adminUserId, int limit, int offset)
    {
        List<PlayerReport> reports =
            await _reportRepository.GetAdminQueueAsync(
                adminUserId, Math.Clamp(limit, 1, 100), Math.Max(0, offset));
        return reports.Select(ToQueueItemDto).ToList();
    }

    private static PlayerReportQueueItemDto ToQueueItemDto(PlayerReport report)
    {
        return new PlayerReportQueueItemDto
        {
            Id = report.Id,
            TargetUserId = report.TargetUserId,
            GameId = report.GameId,
            Reason = report.Reason,
            Note = report.Note,
            Status = report.Status,
            SubmittedAt = report.SubmittedAt,
            ReviewedAt = report.ReviewedAt,
            ClosedAt = report.ClosedAt
        };
    }

    public async Task<PlayerReportReviewerDto?> BeginReviewAsync(int adminUserId, int reportId)
    {
        PlayerReport? report = await _reportRepository.GetByIdAsync(reportId);
        if (report is null)
            return null;
        if (report.TargetUserId == adminUserId)
            throw new InvalidOperationException("An Admin cannot review a report about themselves.");
        if (report.Status == PlayerReportStatus.Closed)
            throw new InvalidOperationException("A closed report cannot be reopened.");
        if (report.Status == PlayerReportStatus.New)
        {
            report.Status = PlayerReportStatus.InReview;
            report.ReviewedByUserId = adminUserId;
            report.ReviewedAt = DateTime.UtcNow;
            report.UpdatedAt = report.ReviewedAt;
            await _reportRepository.UpdateAsync(report);
        }
        return ToReviewerDto(report);
    }

    public async Task<PlayerReportReviewerDto?> CloseAsync(
        int adminUserId,
        int reportId,
        PlayerReportResolution resolution,
        string? internalNote)
    {
        if (!Enum.IsDefined(resolution))
            throw new ArgumentException("A valid close resolution is required.", nameof(resolution));
        if (string.IsNullOrWhiteSpace(internalNote))
            throw new ArgumentException("An internal close note is required.", nameof(internalNote));

        PlayerReport? report = await _reportRepository.GetByIdAsync(reportId);
        if (report is null)
            return null;
        if (report.TargetUserId == adminUserId)
            throw new InvalidOperationException("An Admin cannot review a report about themselves.");
        if (report.Status != PlayerReportStatus.InReview)
            throw new InvalidOperationException("Only reports in review can be closed.");

        report.Status = PlayerReportStatus.Closed;
        report.Resolution = resolution;
        report.InternalNote = internalNote.Trim();
        report.ReviewedByUserId = adminUserId;
        report.OpenTargetKey = null;
        report.ClosedAt = DateTime.UtcNow;
        report.UpdatedAt = report.ClosedAt;
        await _reportRepository.UpdateAsync(report);
        return ToReviewerDto(report);
    }

    public async Task<PlayerReportReviewerDto?> GetAdminDetailAsync(int adminUserId, int reportId)
    {
        PlayerReport? report = await _reportRepository.GetByIdAsync(reportId);
        if (report is null)
            return null;
        if (report.TargetUserId == adminUserId)
            throw new InvalidOperationException("An Admin cannot inspect a report about themselves.");
        return ToReviewerDto(report);
    }

    private static PlayerReportReviewerDto ToReviewerDto(PlayerReport report)
    {
        return new PlayerReportReviewerDto
        {
            Id = report.Id,
            ReporterUserId = report.ReporterUserId,
            TargetUserId = report.TargetUserId,
            GameId = report.GameId,
            Reason = report.Reason,
            Note = report.Note,
            Status = report.Status,
            Resolution = report.Resolution,
            InternalNote = report.InternalNote,
            SubmittedAt = report.SubmittedAt,
            ReviewedAt = report.ReviewedAt,
            ClosedAt = report.ClosedAt
        };
    }
}
