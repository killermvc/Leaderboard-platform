using Leaderboard.Repositories;
using Microsoft.Extensions.Options;

namespace Leaderboard.Services;

public class PlayerReportRetentionService(
    IPlayerReportRepository reportRepository,
    IOptions<PlayerReportRetentionOptions> options,
    ILogger<PlayerReportRetentionService> logger) : BackgroundService
{
    private readonly IPlayerReportRepository _reportRepository = reportRepository;
    private readonly PlayerReportRetentionOptions _options = options.Value;
    private readonly ILogger _logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.RetentionDays.HasValue || _options.RetentionDays.Value <= 0)
        {
            throw new InvalidOperationException(
                "PlayerReports:RetentionDays must be a positive policy-supplied value.");
        }

        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            await PurgeExpiredAsync(stoppingToken);
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    internal async Task PurgeExpiredAsync(CancellationToken cancellationToken)
    {
        DateTime cutoff =
            DateTime.UtcNow - TimeSpan.FromDays(_options.RetentionDays!.Value);
        int deleted = await _reportRepository.PurgeClosedBeforeAsync(cutoff);
        if (deleted > 0)
        {
            _logger.LogInformation(
                "Purged {Count} closed player reports before {CutoffUtc}",
                deleted,
                cutoff);
        }
    }
}
