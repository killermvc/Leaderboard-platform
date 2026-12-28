namespace Leaderboard.Models;

public enum GameForumReplyStatus
{
    Active = 0,
    Hidden = 1,
    Removed = 2
}

public class GameForumReply
{
    public int Id { get; set; }
    public int PostId { get; set; }
    public GameForumPost Post { get; set; } = null!;
    public int AuthorUserId { get; set; }
    public User AuthorUser { get; set; } = null!;
    public required string Content { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public GameForumReplyStatus Status { get; set; } = GameForumReplyStatus.Active;
    public int? ModeratedByUserId { get; set; }
    public User? ModeratedByUser { get; set; }
    public DateTime? ModeratedAt { get; set; }
    public string? ModerationReason { get; set; }
}
