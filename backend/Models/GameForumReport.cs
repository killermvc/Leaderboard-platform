namespace Leaderboard.Models;

public enum GameForumReportReason
{
    Spam = 0,
    Harassment = 1,
    InappropriateContent = 2,
    Other = 3
}

public enum GameForumReportStatus
{
    Open = 0,
    InReview = 1,
    Closed = 2
}

public enum GameForumReportResolution
{
    NoAction = 0,
    HidePost = 1,
    RemovePost = 2
}

public class GameForumReport
{
    public int Id { get; set; }
    public string? OpenTargetKey { get; set; }
    public int ReporterUserId { get; set; }
    public User ReporterUser { get; set; } = null!;
    public int GameId { get; set; }
    public Game Game { get; set; } = null!;
    public int PostId { get; set; }
    public GameForumPost Post { get; set; } = null!;
    public GameForumReportReason Reason { get; set; }
    public string? Note { get; set; }
    public GameForumReportStatus Status { get; set; } = GameForumReportStatus.Open;
    public int? ReviewedByUserId { get; set; }
    public User? ReviewedByUser { get; set; }
    public GameForumReportResolution? Resolution { get; set; }
    public string? ResolutionNote { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReviewedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
}
