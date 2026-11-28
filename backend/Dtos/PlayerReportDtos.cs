using Leaderboard.Models;

namespace Leaderboard.Dtos;

public class PlayerReportSubmitDto
{
    public int TargetUserId { get; set; }
    public PlayerReportReason? Reason { get; set; }
    public string? Note { get; set; }
    public int? GameId { get; set; }
}

public class PlayerReportReceiptDto
{
    public int Id { get; set; }
    public PlayerReportStatus Status { get; set; }
    public DateTime SubmittedAt { get; set; }
}

public class PlayerReportReporterDto
{
    public int Id { get; set; }
    public int TargetUserId { get; set; }
    public PlayerReportReason Reason { get; set; }
    public PlayerReportStatus Status { get; set; }
    public DateTime SubmittedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
}

public class PlayerReportNoteUpdateDto
{
    public string? Note { get; set; }
}
