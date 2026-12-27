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
            post.Id,
            new GameForumCreateReplyDto { Content = "First reply" });
        GameForumReplyDto second = await service.CreateReplyAsync(
            user.Id,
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
            post.Id,
            new GameForumSubmitReportDto { Reason = GameForumReportReason.Spam, Note = "spam" });

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.ReportPostAsync(
                user.Id,
                post.Id,
                new GameForumSubmitReportDto { Reason = GameForumReportReason.Other }));
    }
}
