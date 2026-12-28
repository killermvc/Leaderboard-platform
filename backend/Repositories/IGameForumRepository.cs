using Leaderboard.Models;

namespace Leaderboard.Repositories;

public interface IGameForumRepository
{
    Task<List<GameForumPost>> GetPostsAsync(int gameId, int limit, int offset);
    Task<List<GameForumReply>> GetRepliesAsync(int postId, int limit, int offset);
    Task<GameForumPost?> GetPostAsync(int postId);
    Task<GameForumPost> CreatePostAsync(GameForumPost post);
    Task<GameForumReply> CreateReplyAsync(GameForumReply reply);
    Task<GameForumReply?> GetReplyAsync(int replyId);
    Task<GameForumPost> UpdatePostAsync(GameForumPost post);
    Task<GameForumPost> ModeratePostAsync(
        GameForumPost post,
        GameForumPostStatus status,
        int actorUserId,
        string? reason);
    Task<GameForumReply> UpdateReplyAsync(GameForumReply reply);
    Task<GameForumReport> CreateReportAsync(GameForumReport report);
    Task<GameForumReport?> GetOpenReportAsync(int reporterUserId, int postId);
    Task<GameForumReport?> GetReportAsync(int reportId);
    Task<List<GameForumReport>> GetReportsAsync(int gameId, int limit, int offset);
    Task<GameForumReport> UpdateReportAsync(GameForumReport report);
    Task<GameForumReport> ResolveReportAsync(
        GameForumReport report,
        GameForumReportResolution resolution,
        int actorUserId,
        string? note);
    Task<List<GameForumReport>> GetOpenReportsForPostAsync(int postId);
}
