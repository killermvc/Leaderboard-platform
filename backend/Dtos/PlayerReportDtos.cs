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

public class PlayerReportReviewerDto
{
    public int Id { get; set; }
    public int ReporterUserId { get; set; }
    public int TargetUserId { get; set; }
    public int? GameId { get; set; }
    public PlayerReportReason Reason { get; set; }
    public string? Note { get; set; }
    public PlayerReportStatus Status { get; set; }
    public PlayerReportResolution? Resolution { get; set; }
    public string? InternalNote { get; set; }
    public DateTime SubmittedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
}

/// <summary>
/// Queue-list projection. Deliberately omits reporter identity and internal review
/// notes so a list response cannot leak them; the guarded detail endpoint supplies
/// the full <see cref="PlayerReportReviewerDto"/> for an authorized reviewer.
/// </summary>
public class PlayerReportQueueItemDto
{
    public int Id { get; set; }
    public int TargetUserId { get; set; }
    public int? GameId { get; set; }
    public PlayerReportReason Reason { get; set; }
    public string? Note { get; set; }
    public PlayerReportStatus Status { get; set; }
    public DateTime SubmittedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
}

public class PlayerReportCloseDto
{
    public PlayerReportResolution Resolution { get; set; }
    public string? InternalNote { get; set; }
}
