using Leaderboard.Dtos;
using Leaderboard.Models;
using Leaderboard.Repositories;
using Leaderboard.Services;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace Leaderboard.Tests;

public class PlayerReportServiceTests
{
    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private static async Task SeedUserAsync(AppDbContext context, int userId)
    {
        context.Users.Add(new User { Id = userId, ClerkUserId = $"clerk-{userId}" });
        await context.SaveChangesAsync();
    }

    private static PlayerReportService CreateService(AppDbContext context, IPlayerReportRepository repository)
    {
        return new PlayerReportService(repository, context);
    }

    [Fact]
    public async Task CloseReport_ReleasesOpenPairKeyForLaterReport()
    {
        await using AppDbContext context = CreateContext();
        await SeedUserAsync(context, 8);
        await SeedUserAsync(context, 9);
        await SeedUserAsync(context, 50);

        var repository = new PlayerReportRepository(context);
        var service = CreateService(context, repository);

        PlayerReportReceiptDto first = await service.SubmitAsync(8, 9, new PlayerReportSubmitDto
        {
            TargetUserId = 9,
            Reason = PlayerReportReason.Harassment,
            Note = "first"
        });

        await service.BeginReviewAsync(50, first.Id);

        PlayerReportReviewerDto? closed = await service.CloseAsync(
            50,
            first.Id,
            PlayerReportResolution.NoAction,
            "Reviewed; no action.");

        Assert.NotNull(closed);
        PlayerReport? stored = await context.PlayerReports.FindAsync(first.Id);
        Assert.NotNull(stored);
        Assert.Null(stored!.OpenTargetKey);
        Assert.NotNull(stored.ClosedAt);
        Assert.Equal(PlayerReportStatus.Closed, stored.Status);

        PlayerReportReceiptDto second = await service.SubmitAsync(8, 9, new PlayerReportSubmitDto
        {
            TargetUserId = 9,
            Reason = PlayerReportReason.Other
        });

        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(PlayerReportStatus.New, second.Status);
    }

    [Fact]
    public async Task DuplicateInsertRace_MapsToAlreadyExistsConflict()
    {
        await using AppDbContext context = CreateContext();
        await SeedUserAsync(context, 9);

        var repository = new Mock<IPlayerReportRepository>();
        repository
            .Setup(item => item.GetOpenPairAsync(8, 9))
            .ReturnsAsync((PlayerReport?)null);
        repository
            .Setup(item => item.CreateAsync(It.IsAny<PlayerReport>()))
            .ThrowsAsync(new DbUpdateException(
                "Unique constraint violation",
                new ProviderUniqueCollisionException(
                    "Duplicate entry for IX_PlayerReports_OpenTargetKey",
                    1062)));

        var service = CreateService(context, repository.Object);

        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.SubmitAsync(8, 9, new PlayerReportSubmitDto
            {
                TargetUserId = 9,
                Reason = PlayerReportReason.Harassment
            }));

        Assert.Contains("already", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UnrelatedDatabaseFailure_RemainsVisibleAsServerError()
    {
        await using AppDbContext context = CreateContext();
        await SeedUserAsync(context, 9);

        var repository = new Mock<IPlayerReportRepository>();
        repository
            .Setup(item => item.GetOpenPairAsync(8, 9))
            .ReturnsAsync((PlayerReport?)null);
        var databaseError = new DbUpdateException(
            "Foreign key constraint failed",
            new ProviderConstraintException("Foreign key violation", 1452));
        repository
            .Setup(item => item.CreateAsync(It.IsAny<PlayerReport>()))
            .ThrowsAsync(databaseError);

        var service = CreateService(context, repository.Object);

        DbUpdateException exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => service.SubmitAsync(8, 9, new PlayerReportSubmitDto
            {
                TargetUserId = 9,
                Reason = PlayerReportReason.Harassment
            }));

        Assert.Same(databaseError, exception);
    }

    [Fact]
    public async Task AdminQueue_ExcludesReportsTargetingRequestingAdmin()
    {
        await using AppDbContext context = CreateContext();
        context.PlayerReports.AddRange(
            new PlayerReport
            {
                ReporterUserId = 4,
                TargetUserId = 9,
                Reason = PlayerReportReason.Harassment,
                Status = PlayerReportStatus.New,
                SubmittedAt = DateTime.UtcNow
            },
            new PlayerReport
            {
                ReporterUserId = 4,
                TargetUserId = 8,
                Reason = PlayerReportReason.Harassment,
                Status = PlayerReportStatus.New,
                SubmittedAt = DateTime.UtcNow
            });
        await context.SaveChangesAsync();
        var repository = new PlayerReportRepository(context);
        var service = CreateService(context, repository);

        List<PlayerReportQueueItemDto> queue = await service.GetAdminQueueAsync(8, 20, 0);

        PlayerReportQueueItemDto queued = Assert.Single(queue);
        Assert.Equal(9, queued.TargetUserId);
    }

    [Fact]
    public async Task SubmitAsync_PersistsNewAndReturnsSafeReceipt()
    {
        await using AppDbContext context = CreateContext();
        await SeedUserAsync(context, 8);
        await SeedUserAsync(context, 9);
        var service = CreateService(context, new PlayerReportRepository(context));

        PlayerReportReceiptDto receipt = await service.SubmitAsync(8, 9, new PlayerReportSubmitDto
        {
            TargetUserId = 9,
            Reason = PlayerReportReason.Harassment,
            Note = "  hello  "
        });

        Assert.Equal(PlayerReportStatus.New, receipt.Status);
        Assert.NotNull(receipt.SubmittedAt);
        Assert.Null(receipt.GetType().GetProperty("Resolution"));
        Assert.Null(receipt.GetType().GetProperty("InternalNote"));
        PlayerReport stored = await context.PlayerReports.SingleAsync();
        Assert.Equal(8, stored.ReporterUserId);
        Assert.Equal("  hello  ", stored.Note);
        Assert.Equal(PlayerReportStatus.New, stored.Status);
    }

    [Fact]
    public async Task BeginReview_FromNew_SetsInReviewAndRejectsClosed()
    {
        await using AppDbContext context = CreateContext();
        await SeedUserAsync(context, 8);
        await SeedUserAsync(context, 9);
        await SeedUserAsync(context, 50);
        var service = CreateService(context, new PlayerReportRepository(context));

        PlayerReportReceiptDto receipt = await service.SubmitAsync(8, 9, new PlayerReportSubmitDto
        {
            TargetUserId = 9,
            Reason = PlayerReportReason.Harassment
        });

        PlayerReportReviewerDto? inReview = await service.BeginReviewAsync(50, receipt.Id);
        Assert.NotNull(inReview);
        Assert.Equal(PlayerReportStatus.InReview, inReview!.Status);
        Assert.Equal(50, inReview.ReviewedAt is null ? 0 : 50);

        await service.CloseAsync(50, receipt.Id, PlayerReportResolution.NoAction, "done");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.BeginReviewAsync(50, receipt.Id));
    }

    [Fact]
    public async Task UpdateNote_ByNonOwner_ReturnsNull_AndClosedReportThrows()
    {
        await using AppDbContext context = CreateContext();
        await SeedUserAsync(context, 8);
        await SeedUserAsync(context, 9);
        await SeedUserAsync(context, 50);
        var service = CreateService(context, new PlayerReportRepository(context));

        PlayerReportReceiptDto receipt = await service.SubmitAsync(8, 9, new PlayerReportSubmitDto
        {
            TargetUserId = 9,
            Reason = PlayerReportReason.Harassment
        });

        PlayerReportReporterDto? foreign = await service.UpdateNoteAsync(77, receipt.Id, "x");
        Assert.Null(foreign);

        PlayerReportReporterDto updated = await service.UpdateNoteAsync(8, receipt.Id, "updated");
        Assert.Equal(receipt.Id, updated.Id);

        await service.BeginReviewAsync(50, receipt.Id);
        await service.CloseAsync(50, receipt.Id, PlayerReportResolution.NoAction, "done");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.UpdateNoteAsync(8, receipt.Id, "after close"));
    }

    [Fact]
    public async Task UpdateNote_ForInReviewReport_ThrowsConflict()
    {
        await using AppDbContext context = CreateContext();
        await SeedUserAsync(context, 8);
        await SeedUserAsync(context, 9);
        await SeedUserAsync(context, 50);
        var service = CreateService(context, new PlayerReportRepository(context));

        PlayerReportReceiptDto receipt = await service.SubmitAsync(8, 9, new PlayerReportSubmitDto
        {
            TargetUserId = 9,
            Reason = PlayerReportReason.Harassment
        });

        await service.BeginReviewAsync(50, receipt.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.UpdateNoteAsync(8, receipt.Id, "updated while reviewed"));
    }

    [Fact]
    public async Task Withdraw_OnlyNewReport_ClosesAsNoActionAndReleasesKey()
    {
        await using AppDbContext context = CreateContext();
        await SeedUserAsync(context, 8);
        await SeedUserAsync(context, 9);
        var service = CreateService(context, new PlayerReportRepository(context));

        PlayerReportReceiptDto receipt = await service.SubmitAsync(8, 9, new PlayerReportSubmitDto
        {
            TargetUserId = 9,
            Reason = PlayerReportReason.Harassment
        });

        bool withdrawn = await service.WithdrawAsync(8, receipt.Id);
        Assert.True(withdrawn);

        PlayerReport stored = await context.PlayerReports.SingleAsync();
        Assert.Equal(PlayerReportStatus.Closed, stored.Status);
        Assert.Equal(PlayerReportResolution.NoAction, stored.Resolution);
        Assert.Null(stored.OpenTargetKey);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.WithdrawAsync(8, receipt.Id));
    }
}

public sealed class ProviderUniqueCollisionException : Exception
{
    public ProviderUniqueCollisionException(string message, int number)
        : base(message)
    {
        Number = number;
    }

    public int Number { get; }
}

public sealed class ProviderConstraintException : Exception
{
    public ProviderConstraintException(string message, int number)
        : base(message)
    {
        Number = number;
    }

    public int Number { get; }
}
