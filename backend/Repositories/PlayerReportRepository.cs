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
}
