using Leaderboard.Dtos;
using Leaderboard.Models;
using Leaderboard.Repositories;
using Leaderboard.Services;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace Leaderboard.Tests;

public class GameForumTests
{
    private static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private static async Task<(AppDbContext Context, GameForumService Service, User User, Game Game)> CreateServiceAsync()
    {
        AppDbContext context = CreateContext();
        var user = new User { Id = 8, ClerkUserId = "clerk-8", IsActive = true };
        var game = new Game { Id = 3, Name = "Forum Game", Description = "Test" };
        context.Users.Add(user);
        context.Games.Add(game);
        await context.SaveChangesAsync();

        var directory = new Mock<IClerkDirectoryService>();
        directory.Setup(item => item.GetDisplayNameAsync(
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Player");

        var service = new GameForumService(
            new GameForumRepository(context),
            new UserRepository(context),
            new GameRepository(context),
            new GameModeratorRepository(context),
            directory.Object);
        return (context, service, user, game);
    }

    [Fact]
    public async Task Feed_IsScopedToSelectedGameAndExcludesHiddenPosts()
    {
        var (context, service, user, game) = await CreateServiceAsync();
        context.GameForumPosts.AddRange(
            new GameForumPost { GameId = game.Id, AuthorUserId = user.Id, Content = "visible" },
            new GameForumPost { GameId = game.Id, AuthorUserId = user.Id, Content = "hidden", Status = GameForumPostStatus.Hidden },
            new GameForumPost
            {
                GameId = 99,
                AuthorUserId = user.Id,
                Content = "other game",
                Game = new Game { Id = 99, Name = "Other", Description = "Other" }
            });
        await context.SaveChangesAsync();

        List<GameForumPostDto> feed = await service.GetFeedAsync(game.Id, 20, 0);

        GameForumPostDto post = Assert.Single(feed);
        Assert.Equal(game.Id, post.GameId);
        Assert.Equal("visible", post.Content);
    }

    [Fact]
    public async Task CreateReply_IsFlatAndChronological()
    {
        var (context, service, user, game) = await CreateServiceAsync();
        GameForumPostDto post = await service.CreatePostAsync(
            user.Id,
            game.Id,
            new GameForumCreatePostDto { Title = "Title", Content = "Post body" });

        GameForumReplyDto first = await service.CreateReplyAsync(
            user.Id,
            game.Id,
            post.Id,
            new GameForumCreateReplyDto { Content = "First reply" });
        GameForumReplyDto second = await service.CreateReplyAsync(
            user.Id,
            game.Id,
            post.Id,
            new GameForumCreateReplyDto { Content = "Second reply" });

        Assert.Equal(post.Id, first.PostId);
        Assert.Equal(game.Id, first.GameId);
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal("First reply", first.Content);
    }

    [Fact]
    public async Task ReportPost_DuplicateOpenReportIsRejected()
    {
        var (context, service, user, game) = await CreateServiceAsync();
        GameForumPostDto post = await service.CreatePostAsync(
            user.Id,
            game.Id,
            new GameForumCreatePostDto { Content = "Report me" });

        await service.ReportPostAsync(
            user.Id,
            game.Id,
            post.Id,
            new GameForumSubmitReportDto { Reason = GameForumReportReason.Spam, Note = "spam" });

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.ReportPostAsync(
                user.Id,
                game.Id,
                post.Id,
                new GameForumSubmitReportDto { Reason = GameForumReportReason.Other }));
    }

    [Fact]
    public async Task ReportQueueIncludesSafePostPreviewAndCategory()
    {
        var (context, service, user, game) = await CreateServiceAsync();
        GameForumPostDto post = await service.CreatePostAsync(
            user.Id,
            game.Id,
            new GameForumCreatePostDto
            {
                Title = "Review this title",
                Content = "Review this content"
            });
        await service.ReportPostAsync(
            user.Id,
            game.Id,
            post.Id,
            new GameForumSubmitReportDto
            {
                Reason = GameForumReportReason.Harassment,
                Note = "The post contains harassment"
            });

        List<GameForumReportDto> queue =
            await service.GetReportQueueAsync(user.Id, game.Id, true, 20, 0);

        GameForumReportDto report = Assert.Single(queue);
        Assert.Equal(GameForumReportReason.Harassment, report.Reason);
        Assert.Equal("The post contains harassment", report.Note);
        Assert.Equal("Review this title", report.PostTitle);
        Assert.Equal("Review this content", report.PostContent);
        Assert.Equal(GameForumPostStatus.Active, report.PostStatus);
    }

    [Fact]
    public async Task ReportPost_ProviderUniqueCollisionMapsToConflict()
    {
        var (context, service, user, game) = await CreateServiceAsync();
        GameForumPostDto post = await service.CreatePostAsync(
            user.Id,
            game.Id,
            new GameForumCreatePostDto { Content = "Report me" });

        var repository = new Mock<IGameForumRepository>();
        repository
            .Setup(item => item.GetPostAsync(post.Id))
            .ReturnsAsync(await context.GameForumPosts.FindAsync(post.Id));
        repository
            .Setup(item => item.GetOpenReportAsync(user.Id, post.Id))
            .ReturnsAsync((GameForumReport?)null);
        repository
            .Setup(item => item.CreateReportAsync(It.IsAny<GameForumReport>()))
            .ThrowsAsync(new DbUpdateException(
                "Unique constraint violation",
                new ProviderUniqueCollisionException(
                    "Duplicate entry for IX_GameForumReports_OpenTargetKey",
                    1062)));

        var directory = new Mock<IClerkDirectoryService>();
        var collisionService = new GameForumService(
            repository.Object,
            new UserRepository(context),
            new GameRepository(context),
            new GameModeratorRepository(context),
            directory.Object);

        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => collisionService.ReportPostAsync(
                user.Id,
                game.Id,
                post.Id,
                new GameForumSubmitReportDto { Reason = GameForumReportReason.Spam }));

        Assert.Contains("already", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ReportPost_UnrelatedDatabaseFailureRemainsVisible()
    {
        var (context, service, user, game) = await CreateServiceAsync();
        GameForumPostDto post = await service.CreatePostAsync(
            user.Id,
            game.Id,
            new GameForumCreatePostDto { Content = "Report me" });

        var repository = new Mock<IGameForumRepository>();
        repository
            .Setup(item => item.GetPostAsync(post.Id))
            .ReturnsAsync(await context.GameForumPosts.FindAsync(post.Id));
        repository
            .Setup(item => item.GetOpenReportAsync(user.Id, post.Id))
            .ReturnsAsync((GameForumReport?)null);
        var databaseError = new DbUpdateException(
            "Foreign key constraint failed",
            new ProviderConstraintException("Foreign key violation", 1452));
        repository
            .Setup(item => item.CreateReportAsync(It.IsAny<GameForumReport>()))
            .ThrowsAsync(databaseError);

        var directory = new Mock<IClerkDirectoryService>();
        var collisionService = new GameForumService(
            repository.Object,
            new UserRepository(context),
            new GameRepository(context),
            new GameModeratorRepository(context),
            directory.Object);

        DbUpdateException exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => collisionService.ReportPostAsync(
                user.Id,
                game.Id,
                post.Id,
                new GameForumSubmitReportDto { Reason = GameForumReportReason.Spam }));

        Assert.Same(databaseError, exception);
    }

    [Fact]
    public async Task CrossGameReplyAndReportRoutesAreRejected()
    {
        var (context, service, user, game) = await CreateServiceAsync();
        GameForumPostDto post = await service.CreatePostAsync(
            user.Id,
            game.Id,
            new GameForumCreatePostDto { Content = "Scoped post" });

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => service.CreateReplyAsync(
                user.Id,
                999,
                post.Id,
                new GameForumCreateReplyDto { Content = "Wrong route" }));
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => service.ReportPostAsync(
                user.Id,
                999,
                post.Id,
                new GameForumSubmitReportDto { Reason = GameForumReportReason.Spam }));
    }

    [Fact]
    public async Task ResolvingHideReportHidesPostAndClosesLinkedReports()
    {
        var (context, service, user, game) = await CreateServiceAsync();
        GameForumPostDto post = await service.CreatePostAsync(
            user.Id,
            game.Id,
            new GameForumCreatePostDto { Content = "Moderate me" });
        GameForumReportDto report = await service.ReportPostAsync(
            user.Id,
            game.Id,
            post.Id,
            new GameForumSubmitReportDto { Reason = GameForumReportReason.Harassment });

        var secondReporter = new User { Id = 9, ClerkUserId = "clerk-9", IsActive = true };
        context.Users.Add(secondReporter);
        await context.SaveChangesAsync();
        GameForumReportDto secondReport = await service.ReportPostAsync(
            secondReporter.Id,
            game.Id,
            post.Id,
            new GameForumSubmitReportDto { Reason = GameForumReportReason.Spam });

        await service.ReviewReportAsync(
            user.Id,
            game.Id,
            report.Id,
            true,
            GameForumReportResolution.HidePost,
            "Hide for review");

        GameForumPost? hiddenPost = await context.GameForumPosts.FindAsync(post.Id);
        Assert.Equal(GameForumPostStatus.Hidden, hiddenPost!.Status);
        Assert.All(
            await context.GameForumReports
                .Where(item => item.PostId == post.Id)
                .ToListAsync(),
            item =>
            {
                Assert.Equal(GameForumReportStatus.Closed, item.Status);
                Assert.Null(item.OpenTargetKey);
            });

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.ReviewReportAsync(
                user.Id,
                game.Id,
                report.Id,
                true,
                GameForumReportResolution.RemovePost,
                "Repeated review"));
    }

    [Fact]
    public async Task DirectPostModerationClosesLinkedReports()
    {
        var (context, service, user, game) = await CreateServiceAsync();
        GameForumPostDto post = await service.CreatePostAsync(
            user.Id,
            game.Id,
            new GameForumCreatePostDto { Content = "Remove directly" });
        await service.ReportPostAsync(
            user.Id,
            game.Id,
            post.Id,
            new GameForumSubmitReportDto { Reason = GameForumReportReason.Other });

        await service.RemovePostAsync(
            user.Id,
            game.Id,
            post.Id,
            true,
            "Policy violation");

        GameForumPost? removedPost = await context.GameForumPosts.FindAsync(post.Id);
        Assert.Equal(GameForumPostStatus.Removed, removedPost!.Status);
        GameForumReport linkedReport = await context.GameForumReports.SingleAsync();
        Assert.Equal(GameForumReportStatus.Closed, linkedReport.Status);
        Assert.Equal(GameForumReportResolution.RemovePost, linkedReport.Resolution);
        Assert.Equal(user.Id, linkedReport.ReviewedByUserId);
    }

    [Fact]
    public async Task ReportCreationAfterPostModerationCannotRemainOpen()
    {
        var (context, service, user, game) = await CreateServiceAsync();
        GameForumPostDto post = await service.CreatePostAsync(
            user.Id,
            game.Id,
            new GameForumCreatePostDto { Content = "Moderated before report" });

        await service.RemovePostAsync(
            user.Id,
            game.Id,
            post.Id,
            true,
            "Removed");

        var repository = new GameForumRepository(context);
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => repository.CreateReportAsync(new GameForumReport
            {
                ReporterUserId = user.Id,
                GameId = game.Id,
                PostId = post.Id,
                Reason = GameForumReportReason.Other,
                OpenTargetKey = $"{user.Id}:{post.Id}"
            }));
    }

    [Fact]
    public async Task ReplyFeedIsPagedAndStable()
    {
        var (context, service, user, game) = await CreateServiceAsync();
        GameForumPostDto post = await service.CreatePostAsync(
            user.Id,
            game.Id,
            new GameForumCreatePostDto { Content = "Paged replies" });

        for (int i = 1; i <= 25; i++)
        {
            await service.CreateReplyAsync(
                user.Id,
                game.Id,
                post.Id,
                new GameForumCreateReplyDto { Content = $"Reply {i}" });
        }

        var firstPage = await service.GetRepliesAsync(game.Id, post.Id, 20, 0);
        var secondPage = await service.GetRepliesAsync(game.Id, post.Id, 20, 20);

        Assert.Equal(20, firstPage.Count);
        Assert.Equal(5, secondPage.Count);
        Assert.DoesNotContain(firstPage, item => secondPage.Any(other => other.Id == item.Id));
    }

    [Fact]
    public void EfMappingHasUniqueOpenForumReportKey()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseMySql(
                "Server=localhost;Database=leaderboard_test;User=root;",
                new MySqlServerVersion(new Version(8, 0, 40)))
            .Options;
        using var context = new AppDbContext(options);

        var index = context.Model.FindEntityType(typeof(GameForumReport))!
            .GetIndexes()
            .Single(item =>
                item.Properties.Count == 1 &&
                item.Properties[0].Name == nameof(GameForumReport.OpenTargetKey));

        Assert.True(index.IsUnique);
    }
}
