using Leaderboard.Models;
using Leaderboard.Repositories;
using Leaderboard.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Leaderboard.Tests;

public class PlayerReportRepositoryProviderTests
{
    [Fact]
    public async Task MySqlEnforcesOnlyOneOpenReportPerReporterAndTarget()
    {
        string? connectionString = Environment.GetEnvironmentVariable(
            "ConnectionStrings__DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            IConfigurationRoot development = new ConfigurationBuilder()
                .SetBasePath(FindBackendDirectory())
                .AddJsonFile("appsettings.Development.json", optional: false)
                .Build();
            connectionString =
                development.GetConnectionString("DefaultConnection");
        }
        Assert.False(string.IsNullOrWhiteSpace(connectionString),
            "A configured MySQL DefaultConnection is required.");

        await using var setup = CreateContext(connectionString);
        int suffix = Random.Shared.Next(100000, int.MaxValue);
        var reporter = new User { ClerkUserId = $"reporter-{suffix}" };
        var target = new User { ClerkUserId = $"target-{suffix}" };
        setup.Users.AddRange(reporter, target);
        await setup.SaveChangesAsync();

        string openKey = $"{reporter.Id}:{target.Id}";
        try
        {
            await using var first = CreateContext(connectionString);
            await using var second = CreateContext(connectionString);
            first.PlayerReports.Add(NewReport(reporter.Id, target.Id, openKey));
            second.PlayerReports.Add(NewReport(reporter.Id, target.Id, openKey));

            Task firstSave = first.SaveChangesAsync();
            Task secondSave = second.SaveChangesAsync();
            int successes = 0;
            foreach (Task save in new[] { firstSave, secondSave })
            {
                try
                {
                    await save;
                    successes++;
                }
                catch (DbUpdateException)
                {
                }
            }

            Assert.Equal(1, successes);

            await using var closeContext = CreateContext(connectionString);
            var closeRepository = new PlayerReportRepository(closeContext);
            var closeService = new PlayerReportService(closeRepository, closeContext);
            PlayerReport open = await closeContext.PlayerReports
                .FirstAsync(report => report.OpenTargetKey == openKey);
            await closeService.BeginReviewAsync(reporter.Id, open.Id);
            await closeService.CloseAsync(
                reporter.Id,
                open.Id,
                PlayerReportResolution.NoAction,
                "provider test close");

            await using var later = CreateContext(connectionString);
            later.PlayerReports.Add(NewReport(reporter.Id, target.Id, openKey));
            await later.SaveChangesAsync();
        }
        finally
        {
            setup.PlayerReports.RemoveRange(
                setup.PlayerReports.Where(report =>
                    report.ReporterUserId == reporter.Id &&
                    report.TargetUserId == target.Id));
            await setup.SaveChangesAsync();
            setup.Users.RemoveRange(reporter, target);
            await setup.SaveChangesAsync();
        }
    }

    private static PlayerReport NewReport(int reporterId, int targetId, string openKey)
    {
        return new PlayerReport
        {
            ReporterUserId = reporterId,
            TargetUserId = targetId,
            Reason = PlayerReportReason.Other,
            Status = PlayerReportStatus.New,
            OpenTargetKey = openKey,
            SubmittedAt = DateTime.UtcNow
        };
    }

    private static AppDbContext CreateContext(string connectionString)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 40)))
            .Options;
        return new AppDbContext(options);
    }

    private static string FindBackendDirectory()
    {
        DirectoryInfo? current = new DirectoryInfo(
            Directory.GetCurrentDirectory());
        while (current is not null)
        {
            string candidate = Path.Combine(current.FullName, "backend");
            if (Directory.Exists(candidate) &&
                File.Exists(Path.Combine(candidate, "appsettings.Development.json")))
            {
                return candidate;
            }
            current = current.Parent;
        }
        throw new DirectoryNotFoundException(
            "Could not locate backend/appsettings.Development.json.");
    }
}
