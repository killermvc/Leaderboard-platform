using Leaderboard.Dtos;
using Leaderboard.Models;
using Leaderboard.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Leaderboard.Services;

public class GameForumService(
    IGameForumRepository forumRepository,
    IUserRepository userRepository,
    IGameRepository gameRepository,
    IGameModeratorRepository gameModeratorRepository,
    IClerkDirectoryService clerkDirectory) : IGameForumService
{
    private readonly IGameForumRepository _forumRepository = forumRepository;
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IGameRepository _gameRepository = gameRepository;
    private readonly IGameModeratorRepository _gameModeratorRepository = gameModeratorRepository;
    private readonly IClerkDirectoryService _clerkDirectory = clerkDirectory;

    public async Task<List<GameForumPostDto>> GetFeedAsync(int gameId, int limit, int offset)
    {
        if (await _gameRepository.GetGameByIdAsync(gameId) is null)
            throw new KeyNotFoundException("The game was not found.");

        var posts = await _forumRepository.GetPostsAsync(gameId, limit, offset);
        return await MapPostsAsync(posts);
    }

    public async Task<GameForumPostDto?> GetPostAsync(int postId)
    {
        GameForumPost? post = await _forumRepository.GetPostAsync(postId);
        if (post is null || post.Status != GameForumPostStatus.Active)
            return null;
        return await MapPostAsync(post);
    }

    public async Task<List<GameForumReplyDto>> GetRepliesAsync(
        int gameId,
        int postId,
        int limit,
        int offset)
    {
        if (await _gameRepository.GetGameByIdAsync(gameId) is null)
            throw new KeyNotFoundException("The game was not found.");

        GameForumPost? post = await _forumRepository.GetPostAsync(postId);
        if (post is null || post.GameId != gameId || post.Status != GameForumPostStatus.Active)
            throw new KeyNotFoundException("The forum post was not found.");

        var replies = await _forumRepository.GetRepliesAsync(postId, limit, offset);
        var mapped = new List<GameForumReplyDto>(replies.Count);
        var usernames = await GetUsernamesAsync(replies.Select(item => item.AuthorUser));
        foreach (GameForumReply reply in replies)
            mapped.Add(await MapReplyAsync(reply, usernames));
        return mapped;
    }

    public async Task<GameForumPostDto> CreatePostAsync(
        int actorUserId,
        int gameId,
        GameForumCreatePostDto request)
    {
        await EnsureActiveUserAsync(actorUserId);
        if (await _gameRepository.GetGameByIdAsync(gameId) is null)
            throw new KeyNotFoundException("The game was not found.");

        string? title = string.IsNullOrWhiteSpace(request.Title) ? null : request.Title.Trim();
        if (title?.Length > 200)
            throw new ArgumentException("The title cannot exceed 200 UTF-16 code units.");
        string content = NormalizeText(request.Content, "Post");

        var post = await _forumRepository.CreatePostAsync(new GameForumPost
        {
            GameId = gameId,
            AuthorUserId = actorUserId,
            Title = title,
            Content = content
        });
        post.AuthorUser = await _userRepository.GetUserByIdAsync(actorUserId) ?? throw new KeyNotFoundException();
        return await MapPostAsync(post);
    }

    public async Task<GameForumReplyDto> CreateReplyAsync(
        int actorUserId,
        int gameId,
        int postId,
        GameForumCreateReplyDto request)
    {
        await EnsureActiveUserAsync(actorUserId);
        GameForumPost? post = await _forumRepository.GetPostAsync(postId);
        if (post is null || post.GameId != gameId || post.Status != GameForumPostStatus.Active)
            throw new KeyNotFoundException("The forum post was not found.");

        string content = NormalizeText(request.Content, "Reply");
        var reply = await _forumRepository.CreateReplyAsync(new GameForumReply
        {
            PostId = postId,
            AuthorUserId = actorUserId,
            Content = content
        });
        reply.Post = post;
        reply.AuthorUser = await _userRepository.GetUserByIdAsync(actorUserId) ?? throw new KeyNotFoundException();
        return await MapReplyAsync(reply);
    }

    public async Task<GameForumReportDto> ReportPostAsync(
        int actorUserId,
        int gameId,
        int postId,
        GameForumSubmitReportDto request)
    {
        await EnsureActiveUserAsync(actorUserId);
        GameForumPost? post = await _forumRepository.GetPostAsync(postId);
        if (post is null || post.GameId != gameId || post.Status != GameForumPostStatus.Active)
            throw new KeyNotFoundException("The forum post was not found.");
        if (!request.Reason.HasValue || !Enum.IsDefined(request.Reason.Value))
            throw new ArgumentException("A report category is required.");
        if (request.Note?.Length > 500)
            throw new ArgumentException("The optional note cannot exceed 500 UTF-16 code units.");
        if (await _forumRepository.GetOpenReportAsync(actorUserId, postId) is not null)
            throw new InvalidOperationException("An open report for this post already exists.");

        var report = new GameForumReport
        {
            ReporterUserId = actorUserId,
            GameId = post.GameId,
            PostId = postId,
            Reason = request.Reason.Value,
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
            OpenTargetKey = $"{actorUserId}:{postId}"
        };
        try
        {
            await _forumRepository.CreateReportAsync(report);
        }
        catch (DbUpdateException exception) when (
            DbUpdateExceptionHelper.IsUniqueConstraintCollision(
                exception,
                "IX_GameForumReports_OpenTargetKey"))
        {
            throw new InvalidOperationException("An open report for this post already exists.");
        }
        return MapReport(report);
    }

    public async Task<List<GameForumReportDto>> GetReportQueueAsync(
        int actorUserId,
        int gameId,
        bool isAdmin,
        int limit,
        int offset)
    {
        await EnsureCanReviewAsync(actorUserId, gameId, isAdmin);
        var reports = await _forumRepository.GetReportsAsync(gameId, limit, offset);
        return reports.Select(MapReport).ToList();
    }

    public async Task<GameForumReportDto?> GetReportDetailAsync(int actorUserId, int reportId, bool isAdmin)
    {
        GameForumReport? report = await _forumRepository.GetReportAsync(reportId);
        if (report is null)
            return null;
        await EnsureCanReviewAsync(actorUserId, report.GameId, isAdmin);
        return MapReport(report);
    }

    public async Task<GameForumReportDto> ReviewReportAsync(
        int actorUserId,
        int gameId,
        int reportId,
        bool isAdmin,
        GameForumReportResolution resolution,
        string? note)
    {
        GameForumReport? report = await _forumRepository.GetReportAsync(reportId);
        if (report is null || report.GameId != gameId)
            throw new KeyNotFoundException("The report was not found.");
        await EnsureCanReviewAsync(actorUserId, report.GameId, isAdmin);
        if (report.Status == GameForumReportStatus.Closed)
            throw new InvalidOperationException("A closed report cannot be reviewed.");
        if (note?.Length > 500)
            throw new ArgumentException("The resolution note cannot exceed 500 UTF-16 code units.");
        if (!Enum.IsDefined(resolution))
            throw new ArgumentException("A valid resolution is required.");

        await _forumRepository.ResolveReportAsync(report, resolution, actorUserId, note);
        return MapReport(report);
    }

    public Task<GameForumPostDto> HidePostAsync(int actorUserId, int gameId, int postId, bool isAdmin, string? reason) =>
        ModeratePostAsync(actorUserId, gameId, postId, isAdmin, GameForumPostStatus.Hidden, reason);

    public Task<GameForumPostDto> RemovePostAsync(int actorUserId, int gameId, int postId, bool isAdmin, string? reason) =>
        ModeratePostAsync(actorUserId, gameId, postId, isAdmin, GameForumPostStatus.Removed, reason);

    private async Task<GameForumPostDto> ModeratePostAsync(
        int actorUserId,
        int gameId,
        int postId,
        bool isAdmin,
        GameForumPostStatus status,
        string? reason)
    {
        GameForumPost? post = await _forumRepository.GetPostAsync(postId);
        if (post is null || post.GameId != gameId)
            throw new KeyNotFoundException("The forum post was not found.");
        await EnsureCanReviewAsync(actorUserId, post.GameId, isAdmin);
        await _forumRepository.ModeratePostAsync(post, status, actorUserId, reason);
        return await MapPostAsync(post);
    }

    public Task<GameForumReplyDto> HideReplyAsync(int actorUserId, int gameId, int replyId, bool isAdmin, string? reason) =>
        ModerateReplyAsync(actorUserId, gameId, replyId, isAdmin, GameForumReplyStatus.Hidden, reason);

    public Task<GameForumReplyDto> RemoveReplyAsync(int actorUserId, int gameId, int replyId, bool isAdmin, string? reason) =>
        ModerateReplyAsync(actorUserId, gameId, replyId, isAdmin, GameForumReplyStatus.Removed, reason);

    private async Task<GameForumReplyDto> ModerateReplyAsync(
        int actorUserId,
        int gameId,
        int replyId,
        bool isAdmin,
        GameForumReplyStatus status,
        string? reason)
    {
        GameForumReply? reply = await _forumRepository.GetReplyAsync(replyId);
        if (reply is null || reply.Post.GameId != gameId)
            throw new KeyNotFoundException("The forum reply was not found.");
        await EnsureCanReviewAsync(actorUserId, reply.Post.GameId, isAdmin);
        reply.Status = status;
        reply.UpdatedAt = DateTime.UtcNow;
        reply.ModeratedByUserId = actorUserId;
        reply.ModeratedAt = DateTime.UtcNow;
        reply.ModerationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        await _forumRepository.UpdateReplyAsync(reply);
        return await MapReplyAsync(reply);
    }

    private async Task EnsureActiveUserAsync(int actorUserId)
    {
        User? user = await _userRepository.GetUserByIdAsync(actorUserId);
        if (user is null)
            throw new KeyNotFoundException("The user was not found.");
        if (!user.IsActive)
            throw new InvalidOperationException("This account is inactive.");
    }

    private async Task EnsureCanReviewAsync(int actorUserId, int gameId, bool isAdmin)
    {
        if (isAdmin)
            return;
        if (!await _gameModeratorRepository.CanModerateGameAsync(gameId, actorUserId) &&
            !await _gameModeratorRepository.CanManageGameAsync(gameId, actorUserId))
            throw new UnauthorizedAccessException("Forum moderation is not available for this game.");
    }

    private static string NormalizeText(string? value, string label)
    {
        string text = value?.Trim() ?? string.Empty;
        if (text.Length == 0)
            throw new ArgumentException($"The {label.ToLowerInvariant()} content is required.");
        if (text.Length > 5000)
            throw new ArgumentException($"The {label.ToLowerInvariant()} content cannot exceed 5000 UTF-16 code units.");
        return text;
    }

    private async Task<List<GameForumPostDto>> MapPostsAsync(IReadOnlyCollection<GameForumPost> posts)
    {
        var mapped = new List<GameForumPostDto>(posts.Count);
        var usernames = await GetUsernamesAsync(posts.Select(item => item.AuthorUser));
        foreach (GameForumPost post in posts)
            mapped.Add(await MapPostAsync(post, usernames));
        return mapped;
    }

    private async Task<GameForumPostDto> MapPostAsync(
        GameForumPost post,
        IReadOnlyDictionary<int, string?>? usernames = null)
    {
        string? username = usernames is not null
            ? usernames.GetValueOrDefault(post.AuthorUserId)
            : await GetUsernameAsync(post.AuthorUser);
        var dto = new GameForumPostDto
        {
            Id = post.Id,
            GameId = post.GameId,
            Author = new GameForumAuthorDto { Id = post.AuthorUserId, Username = username },
            Title = post.Title,
            Content = post.Content,
            CreatedAt = post.CreatedAt,
            UpdatedAt = post.UpdatedAt,
            Status = post.Status
        };
        dto.Replies = new List<GameForumReplyDto>();
        foreach (GameForumReply reply in post.Replies
                     .Where(item => item.Status == GameForumReplyStatus.Active)
                     .OrderBy(item => item.CreatedAt)
                     .ThenBy(item => item.Id))
        {
            dto.Replies.Add(await MapReplyAsync(reply, usernames));
        }
        return dto;
    }

    private async Task<GameForumReplyDto> MapReplyAsync(
        GameForumReply reply,
        IReadOnlyDictionary<int, string?>? usernames = null)
    {
        string? username = usernames is not null
            ? usernames.GetValueOrDefault(reply.AuthorUserId)
            : await GetUsernameAsync(reply.AuthorUser);
        return new GameForumReplyDto
        {
            Id = reply.Id,
            GameId = reply.Post?.GameId ?? 0,
            PostId = reply.PostId,
            Author = new GameForumAuthorDto { Id = reply.AuthorUserId, Username = username },
            Content = reply.Content,
            CreatedAt = reply.CreatedAt,
            UpdatedAt = reply.UpdatedAt,
            Status = reply.Status
        };
    }

    private async Task<Dictionary<int, string?>> GetUsernamesAsync(
        IEnumerable<User> authors)
    {
        var usernames = new Dictionary<int, string?>();
        foreach (User author in authors.DistinctBy(item => item.Id))
        {
            usernames[author.Id] = await GetUsernameAsync(author);
        }
        return usernames;
    }

    private async Task<string?> GetUsernameAsync(User author)
    {
        if (string.IsNullOrWhiteSpace(author.ClerkUserId))
            return null;
        return await _clerkDirectory.GetDisplayNameAsync(author.ClerkUserId);
    }

    private static GameForumReportDto MapReport(GameForumReport report)
    {
        return new GameForumReportDto
        {
            Id = report.Id,
            ReporterUserId = report.ReporterUserId,
            GameId = report.GameId,
            PostId = report.PostId,
            PostTitle = report.Post?.Title,
            PostContent = report.Post?.Content ?? string.Empty,
            PostStatus = report.Post?.Status ?? GameForumPostStatus.Active,
            Reason = report.Reason,
            Note = report.Note,
            Status = report.Status,
            ReviewedByUserId = report.ReviewedByUserId,
            Resolution = report.Resolution,
            ResolutionNote = report.ResolutionNote,
            CreatedAt = report.CreatedAt,
            ReviewedAt = report.ReviewedAt,
            ClosedAt = report.ClosedAt
        };
    }
}
