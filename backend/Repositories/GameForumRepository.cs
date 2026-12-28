using Leaderboard.Models;
using Microsoft.EntityFrameworkCore;

namespace Leaderboard.Repositories;

public class GameForumRepository(AppDbContext context) : IGameForumRepository
{
    private readonly AppDbContext _context = context;

    public async Task<List<GameForumPost>> GetPostsAsync(int gameId, int limit, int offset)
    {
        int pageSize = Math.Clamp(limit, 1, 100);
        int pageOffset = Math.Max(offset, 0);
        return await _context.GameForumPosts
            .Include(post => post.AuthorUser)
            .Where(post =>
                post.GameId == gameId &&
                post.Status == GameForumPostStatus.Active)
            .OrderByDescending(post => post.CreatedAt)
            .ThenByDescending(post => post.Id)
            .Skip(pageOffset)
            .Take(pageSize)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<List<GameForumReply>> GetRepliesAsync(int postId, int limit, int offset)
    {
        int pageSize = Math.Clamp(limit, 1, 50);
        int pageOffset = Math.Max(offset, 0);
        return await _context.GameForumReplies
            .Include(reply => reply.AuthorUser)
            .Include(reply => reply.Post)
            .Where(reply =>
                reply.PostId == postId &&
                reply.Status == GameForumReplyStatus.Active)
            .OrderByDescending(reply => reply.CreatedAt)
            .ThenByDescending(reply => reply.Id)
            .Skip(pageOffset)
            .Take(pageSize)
            .AsNoTracking()
            .ToListAsync();
    }

    public Task<GameForumPost?> GetPostAsync(int postId)
    {
        return _context.GameForumPosts
            .Include(post => post.AuthorUser)
            .Include(post => post.Replies.Where(reply => reply.Status == GameForumReplyStatus.Active))
                .ThenInclude(reply => reply.AuthorUser)
            .FirstOrDefaultAsync(post => post.Id == postId);
    }

    public async Task<GameForumPost> CreatePostAsync(GameForumPost post)
    {
        _context.GameForumPosts.Add(post);
        await _context.SaveChangesAsync();
        return post;
    }

    public async Task<GameForumReply> CreateReplyAsync(GameForumReply reply)
    {
        _context.GameForumReplies.Add(reply);
        await _context.SaveChangesAsync();
        return reply;
    }

    public Task<GameForumReply?> GetReplyAsync(int replyId)
    {
        return _context.GameForumReplies
            .Include(reply => reply.AuthorUser)
            .Include(reply => reply.Post)
            .FirstOrDefaultAsync(reply => reply.Id == replyId);
    }

    public async Task<GameForumPost> UpdatePostAsync(GameForumPost post)
    {
        _context.GameForumPosts.Update(post);
        await _context.SaveChangesAsync();
        return post;
    }

    public async Task<GameForumPost> ModeratePostAsync(
        GameForumPost post,
        GameForumPostStatus status,
        int actorUserId,
        string? reason)
    {
        await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? transaction =
            _context.Database.IsRelational()
                ? await _context.Database.BeginTransactionAsync()
                : null;
        if (_context.Database.IsRelational())
            await LockPostRowAsync(post.Id);

        post.Status = status;
        post.UpdatedAt = DateTime.UtcNow;
        post.ModeratedByUserId = actorUserId;
        post.ModeratedAt = DateTime.UtcNow;
        post.ModerationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();

        var linkedReports = await _context.GameForumReports
            .Where(report => report.PostId == post.Id && report.Status != GameForumReportStatus.Closed)
            .ToListAsync();
        DateTime now = DateTime.UtcNow;
        GameForumReportResolution resolution =
            status == GameForumPostStatus.Hidden
                ? GameForumReportResolution.HidePost
                : GameForumReportResolution.RemovePost;
        foreach (GameForumReport report in linkedReports)
            CloseReport(report, resolution, actorUserId, post.ModerationReason, now);

        await _context.SaveChangesAsync();
        if (transaction is not null)
            await transaction.CommitAsync();
        return post;
    }

    public async Task<GameForumReply> UpdateReplyAsync(GameForumReply reply)
    {
        _context.GameForumReplies.Update(reply);
        await _context.SaveChangesAsync();
        return reply;
    }

    public async Task<GameForumReport> CreateReportAsync(GameForumReport report)
    {
        await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? transaction =
            _context.Database.IsRelational()
                ? await _context.Database.BeginTransactionAsync()
                : null;
        if (_context.Database.IsRelational())
            await LockPostRowAsync(report.PostId);

        GameForumPost? post = await _context.GameForumPosts
            .FirstOrDefaultAsync(item => item.Id == report.PostId);
        if (post is null ||
            post.GameId != report.GameId ||
            post.Status != GameForumPostStatus.Active)
            throw new KeyNotFoundException("The forum post was not found.");

        _context.GameForumReports.Add(report);
        await _context.SaveChangesAsync();
        if (transaction is not null)
            await transaction.CommitAsync();
        return report;
    }

    public Task<GameForumReport?> GetOpenReportAsync(int reporterUserId, int postId)
    {
        return _context.GameForumReports
            .Where(report =>
                report.ReporterUserId == reporterUserId &&
                report.PostId == postId &&
                report.Status != GameForumReportStatus.Closed)
            .OrderByDescending(report => report.CreatedAt)
            .FirstOrDefaultAsync();
    }

    public Task<GameForumReport?> GetReportAsync(int reportId)
    {
        return _context.GameForumReports
            .Include(report => report.ReporterUser)
            .Include(report => report.Post)
            .Include(report => report.Game)
            .FirstOrDefaultAsync(report => report.Id == reportId);
    }

    public async Task<List<GameForumReport>> GetReportsAsync(int gameId, int limit, int offset)
    {
        int pageSize = Math.Clamp(limit, 1, 100);
        int pageOffset = Math.Max(offset, 0);
        return await _context.GameForumReports
            .Include(report => report.ReporterUser)
            .Include(report => report.Post)
            .Where(report =>
                report.GameId == gameId &&
                report.Status != GameForumReportStatus.Closed)
            .OrderByDescending(report => report.CreatedAt)
            .ThenByDescending(report => report.Id)
            .Skip(pageOffset)
            .Take(pageSize)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<GameForumReport> UpdateReportAsync(GameForumReport report)
    {
        _context.GameForumReports.Update(report);
        await _context.SaveChangesAsync();
        return report;
    }

    public async Task<GameForumReport> ResolveReportAsync(
        GameForumReport report,
        GameForumReportResolution resolution,
        int actorUserId,
        string? note)
    {
        await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? transaction =
            _context.Database.IsRelational()
                ? await _context.Database.BeginTransactionAsync()
                : null;
        if (_context.Database.IsRelational())
        {
            await LockPostRowAsync(report.PostId);
            await LockReportRowAsync(report.Id);
        }

        DateTime now = DateTime.UtcNow;
        CloseReport(report, resolution, actorUserId, note, now);

        if (resolution == GameForumReportResolution.HidePost ||
            resolution == GameForumReportResolution.RemovePost)
        {
            GameForumPostStatus postStatus =
                resolution == GameForumReportResolution.HidePost
                    ? GameForumPostStatus.Hidden
                    : GameForumPostStatus.Removed;
            GameForumPost post = await _context.GameForumPosts
                .FirstAsync(item => item.Id == report.PostId);
            post.Status = postStatus;
            post.UpdatedAt = now;
            post.ModeratedByUserId = actorUserId;
            post.ModeratedAt = now;
            post.ModerationReason = string.IsNullOrWhiteSpace(note) ? null : note.Trim();

            var linkedReports = await _context.GameForumReports
                .Where(item =>
                    item.PostId == report.PostId &&
                    item.Status != GameForumReportStatus.Closed)
                .ToListAsync();
            foreach (GameForumReport linkedReport in linkedReports)
                CloseReport(linkedReport, resolution, actorUserId, note, now);
        }

        await _context.SaveChangesAsync();
        if (transaction is not null)
            await transaction.CommitAsync();
        return report;
    }

    private async Task LockPostRowAsync(int postId)
    {
        await _context.Database.ExecuteSqlAsync(
            $"SELECT Id FROM GameForumPosts WHERE Id={postId} FOR UPDATE");
    }

    private async Task LockReportRowAsync(int reportId)
    {
        await _context.Database.ExecuteSqlAsync(
            $"SELECT Id FROM GameForumReports WHERE Id={reportId} FOR UPDATE");
    }

    public Task<List<GameForumReport>> GetOpenReportsForPostAsync(int postId)
    {
        return _context.GameForumReports
            .Where(report =>
                report.PostId == postId &&
                report.Status != GameForumReportStatus.Closed)
            .ToListAsync();
    }

    private static void CloseReport(
        GameForumReport report,
        GameForumReportResolution resolution,
        int actorUserId,
        string? note,
        DateTime now)
    {
        report.Status = GameForumReportStatus.Closed;
        report.Resolution = resolution;
        report.ResolutionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        report.ReviewedByUserId = actorUserId;
        report.ReviewedAt ??= now;
        report.ClosedAt = now;
        report.OpenTargetKey = null;
    }
}
