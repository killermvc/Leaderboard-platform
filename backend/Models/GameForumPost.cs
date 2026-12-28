namespace Leaderboard.Models;

public enum GameForumPostStatus
{
    Active = 0,
    Hidden = 1,
    Removed = 2
}

public class GameForumPost
{
    public int Id { get; set; }
    public int GameId { get; set; }
    public Game Game { get; set; } = null!;
    public int AuthorUserId { get; set; }
    public User AuthorUser { get; set; } = null!;
    public string? Title { get; set; }
    public required string Content { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public GameForumPostStatus Status { get; set; } = GameForumPostStatus.Active;
    public int? ModeratedByUserId { get; set; }
    public User? ModeratedByUser { get; set; }
    public DateTime? ModeratedAt { get; set; }
    public string? ModerationReason { get; set; }
    public List<GameForumReply> Replies { get; set; } = [];
}
