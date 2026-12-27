using Leaderboard.Dtos;
using Leaderboard.Models;

namespace Leaderboard.Services;

public interface IGameForumService
{
    Task<List<GameForumPostDto>> GetFeedAsync(int gameId, int limit, int offset);
    Task<GameForumPostDto?> GetPostAsync(int postId);
    Task<GameForumPostDto> CreatePostAsync(int actorUserId, int gameId, GameForumCreatePostDto request);
    Task<GameForumReplyDto> CreateReplyAsync(int actorUserId, int postId, GameForumCreateReplyDto request);
    Task<GameForumReportDto> ReportPostAsync(int actorUserId, int postId, GameForumSubmitReportDto request);
    Task<List<GameForumReportDto>> GetReportQueueAsync(int actorUserId, int gameId, bool isAdmin, int limit, int offset);
    Task<GameForumReportDto?> GetReportDetailAsync(int actorUserId, int reportId, bool isAdmin);
    Task<GameForumReportDto> ReviewReportAsync(
        int actorUserId,
        int reportId,
        bool isAdmin,
        GameForumReportResolution resolution,
        string? note);
    Task<GameForumPostDto> HidePostAsync(int actorUserId, int postId, bool isAdmin, string? reason);
    Task<GameForumPostDto> RemovePostAsync(int actorUserId, int postId, bool isAdmin, string? reason);
    Task<GameForumReplyDto> HideReplyAsync(int actorUserId, int replyId, bool isAdmin, string? reason);
    Task<GameForumReplyDto> RemoveReplyAsync(int actorUserId, int replyId, bool isAdmin, string? reason);
}
