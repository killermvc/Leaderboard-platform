using Leaderboard.Models;
using Microsoft.EntityFrameworkCore;

namespace Leaderboard.Repositories;

public class PlayerReportRepository(AppDbContext context) : IPlayerReportRepository
{
    private readonly AppDbContext _context = context;

    public Task<PlayerReport?> GetOpenPairAsync(int reporterUserId, int targetUserId)
    {
        return _context.PlayerReports
            .FirstOrDefaultAsync(report =>
                report.ReporterUserId == reporterUserId &&
                report.TargetUserId == targetUserId &&
                report.Status != PlayerReportStatus.Closed &&
                report.OpenTargetKey != null);
    }

    public async Task<PlayerReport> CreateAsync(PlayerReport report)
    {
        _context.PlayerReports.Add(report);
        await _context.SaveChangesAsync();
        return report;
    }

    public Task<List<PlayerReport>> GetByReporterAsync(int reporterUserId)
    {
        return _context.PlayerReports
            .Where(report => report.ReporterUserId == reporterUserId)
            .OrderByDescending(report => report.SubmittedAt)
            .ToListAsync();
    }

    public Task<PlayerReport?> GetOwnedAsync(int reportId, int reporterUserId)
    {
        return _context.PlayerReports
            .FirstOrDefaultAsync(report =>
                report.Id == reportId &&
                report.ReporterUserId == reporterUserId);
    }

    public async Task<PlayerReport> UpdateAsync(PlayerReport report)
    {
        await _context.SaveChangesAsync();
        return report;
    }

    public async Task DeleteAsync(PlayerReport report)
    {
        _context.PlayerReports.Remove(report);
        await _context.SaveChangesAsync();
    }

    public Task<List<PlayerReport>> GetAdminQueueAsync(int adminUserId, int limit, int offset)
    {
        return _context.PlayerReports
            .Where(report =>
                report.Status != PlayerReportStatus.Closed &&
                report.TargetUserId != adminUserId)
            .OrderBy(report => report.Status)
            .ThenByDescending(report => report.SubmittedAt)
            .ThenBy(report => report.Id)
            .Skip(offset)
            .Take(limit)
            .ToListAsync();
    }

    public Task<PlayerReport?> GetByIdAsync(int reportId)
    {
        return _context.PlayerReports.FirstOrDefaultAsync(report => report.Id == reportId);
    }

    public async Task<int> PurgeClosedBeforeAsync(DateTime cutoff)
    {
        List<PlayerReport> expired = await _context.PlayerReports
        .Where(report =>
            report.Status == PlayerReportStatus.Closed &&
            report.ClosedAt != null &&
            report.ClosedAt < cutoff)
        .ToListAsync();
        if (expired.Count == 0)
        return 0;
        _context.PlayerReports.RemoveRange(expired);
        await _context.SaveChangesAsync();
        return expired.Count;
    }
}
