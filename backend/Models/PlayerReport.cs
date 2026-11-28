namespace Leaderboard.Models;

public enum PlayerReportStatus
{
    New = 0,
    InReview = 1,
    Closed = 2
}

public enum PlayerReportReason
{
    Harassment = 0,
    HateOrDiscrimination = 1,
    Threats = 2,
    SpamOrScam = 3,
    Impersonation = 4,
    Other = 5
}

public enum PlayerReportResolution
{
    NoAction = 0,
    ActionTaken = 1
}

public class PlayerReport
{
    public int Id { get; set; }
    public int ReporterUserId { get; set; }
    public User ReporterUser { get; set; } = null!;
    public int TargetUserId { get; set; }
    public User TargetUser { get; set; } = null!;
    public int? GameId { get; set; }
    public Game? Game { get; set; }
    public PlayerReportReason Reason { get; set; }
    public string? Note { get; set; }
    public PlayerReportStatus Status { get; set; } = PlayerReportStatus.New;
    public string? OpenTargetKey { get; set; }
    public PlayerReportResolution? Resolution { get; set; }
    public string? InternalNote { get; set; }
    public int? ReviewedByUserId { get; set; }
    public User? ReviewedByUser { get; set; }
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReviewedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
