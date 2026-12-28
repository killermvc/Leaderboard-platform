using Leaderboard.Models;

namespace Leaderboard.Dtos;

public class GameForumCreatePostDto
{
    public string? Title { get; set; }
    public string? Content { get; set; }
}

public class GameForumCreateReplyDto
{
    public string? Content { get; set; }
}

public class GameForumSubmitReportDto
{
    public GameForumReportReason? Reason { get; set; }
    public string? Note { get; set; }
}

public class GameForumAuthorDto
{
    public int Id { get; set; }
    public string? Username { get; set; }
}

public class GameForumReplyDto
{
    public int Id { get; set; }
    public int GameId { get; set; }
    public int PostId { get; set; }
    public GameForumAuthorDto Author { get; set; } = new();
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public GameForumReplyStatus Status { get; set; }
}

public class GameForumPostDto
{
    public int Id { get; set; }
    public int GameId { get; set; }
    public GameForumAuthorDto Author { get; set; } = new();
    public string? Title { get; set; }
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public GameForumPostStatus Status { get; set; }
    public List<GameForumReplyDto> Replies { get; set; } = [];
}

public class GameForumReportDto
{
    public int Id { get; set; }
    public int ReporterUserId { get; set; }
    public int GameId { get; set; }
    public int PostId { get; set; }
    public string? PostTitle { get; set; }
    public string PostContent { get; set; } = string.Empty;
    public GameForumPostStatus PostStatus { get; set; }
    public GameForumReportReason Reason { get; set; }
    public string? Note { get; set; }
    public GameForumReportStatus Status { get; set; }
    public int? ReviewedByUserId { get; set; }
    public GameForumReportResolution? Resolution { get; set; }
    public string? ResolutionNote { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
}

public class GameForumReportReviewDto
{
    public GameForumReportResolution Resolution { get; set; }
    public string? Note { get; set; }
}
