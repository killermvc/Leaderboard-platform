namespace Leaderboard.Services;

public class PlayerReportRetentionOptions
{
    public const string SectionName = "PlayerReports";
    public int? RetentionDays { get; set; }
}
