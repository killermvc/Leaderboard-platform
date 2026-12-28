using Leaderboard.Models;
using Leaderboard.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Leaderboard.Tests;

public class PlayerReportRepositoryTests
{
    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task PurgeClosedBefore_DeletesOnlyExpiredClosedReports()
    {
        await using AppDbContext context = CreateContext();
        DateTime now = DateTime.UtcNow;
        context.PlayerReports.AddRange(
            new PlayerReport
            {
                ReporterUserId = 1, TargetUserId = 2, Reason = PlayerReportReason.Other,
                Status = PlayerReportStatus.New, SubmittedAt = now.AddDays(-90)
            },
            new PlayerReport
            {
                ReporterUserId = 1, TargetUserId = 3, Reason = PlayerReportReason.Other,
                Status = PlayerReportStatus.InReview, SubmittedAt = now.AddDays(-90)
            },
            new PlayerReport
            {
                ReporterUserId = 1, TargetUserId = 4, Reason = PlayerReportReason.Other,
                Status = PlayerReportStatus.Closed, SubmittedAt = now.AddDays(-90),
                ClosedAt = now.AddDays(-40)
            },
            new PlayerReport
            {
                ReporterUserId = 1, TargetUserId = 5, Reason = PlayerReportReason.Other,
                Status = PlayerReportStatus.Closed, SubmittedAt = now.AddDays(-10),
                ClosedAt = now.AddDays(-2)
            });
        await context.SaveChangesAsync();
        var repository = new PlayerReportRepository(context);

        int deleted = await repository.PurgeClosedBeforeAsync(now.AddDays(-30));

        Assert.Equal(1, deleted);
        List<PlayerReport> remaining = await context.PlayerReports.ToListAsync();
        Assert.Equal(3, remaining.Count);
        Assert.DoesNotContain(remaining, report => report.TargetUserId == 4);
        Assert.Contains(remaining, report => report.TargetUserId == 2 && report.Status == PlayerReportStatus.New);
        Assert.Contains(remaining, report => report.TargetUserId == 3 && report.Status == PlayerReportStatus.InReview);
        Assert.Contains(remaining, report => report.TargetUserId == 5 && report.Status == PlayerReportStatus.Closed);
    }

    [Fact]
    public async Task GetAdminQueueAsync_OrdersByStatusThenSubmittedDescendingThenId()
    {
        await using AppDbContext context = CreateContext();
        DateTime now = DateTime.UtcNow;
        context.PlayerReports.AddRange(
            new PlayerReport
            {
                ReporterUserId = 1, TargetUserId = 3, Reason = PlayerReportReason.Other,
                Status = PlayerReportStatus.InReview, SubmittedAt = now.AddHours(-2)
            },
            new PlayerReport
            {
                ReporterUserId = 1, TargetUserId = 4, Reason = PlayerReportReason.Other,
                Status = PlayerReportStatus.New, SubmittedAt = now.AddHours(-3)
            },
            new PlayerReport
            {
                ReporterUserId = 1, TargetUserId = 5, Reason = PlayerReportReason.Other,
                Status = PlayerReportStatus.New, SubmittedAt = now.AddHours(-4)
            },
            new PlayerReport
            {
                ReporterUserId = 1, TargetUserId = 6, Reason = PlayerReportReason.Other,
                Status = PlayerReportStatus.Closed, SubmittedAt = now.AddHours(-1)
            });
        await context.SaveChangesAsync();
        var repository = new PlayerReportRepository(context);

        List<PlayerReport> queue = await repository.GetAdminQueueAsync(999, 20, 0);

        Assert.Equal(3, queue.Count);
        Assert.Equal(PlayerReportStatus.New, queue[0].Status);
        Assert.Equal(PlayerReportStatus.New, queue[1].Status);
        // Newest New first.
        Assert.True(queue[0].SubmittedAt > queue[1].SubmittedAt);
        Assert.Equal(PlayerReportStatus.InReview, queue[2].Status);
    }

    [Fact]
    public async Task GetAdminQueueAsync_ExcludesReportsTargetingTheRequestingAdmin()
    {
        await using AppDbContext context = CreateContext();
        DateTime now = DateTime.UtcNow;
        context.PlayerReports.AddRange(
            new PlayerReport
            {
                ReporterUserId = 1, TargetUserId = 2, Reason = PlayerReportReason.Other,
                Status = PlayerReportStatus.New, SubmittedAt = now
            },
            new PlayerReport
            {
                ReporterUserId = 1, TargetUserId = 8, Reason = PlayerReportReason.Other,
                Status = PlayerReportStatus.New, SubmittedAt = now
            });
        await context.SaveChangesAsync();
        var repository = new PlayerReportRepository(context);

        List<PlayerReport> queue = await repository.GetAdminQueueAsync(8, 20, 0);

        PlayerReport only = Assert.Single(queue);
        Assert.Equal(2, only.TargetUserId);
    }
}
