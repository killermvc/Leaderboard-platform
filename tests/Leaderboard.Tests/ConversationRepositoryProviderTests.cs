using Leaderboard.Models;
using Leaderboard.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Leaderboard.Tests;

public class ConversationRepositoryProviderTests
{
    [Fact]
    public async Task MySqlConcurrentDuplicateRequestsReturnKnownConflict()
    {
        string? connectionString = GetConnectionString();
        await using var setup = CreateContext(connectionString);
        await setup.Database.MigrateAsync();
        int suffix = Random.Shared.Next(100000, int.MaxValue);
        var requester = new User { ClerkUserId = $"duplicate-requester-{suffix}", IsActive = true };
        var recipient = new User { ClerkUserId = $"duplicate-recipient-{suffix}", IsActive = true };
        setup.Users.AddRange(requester, recipient);
        await setup.SaveChangesAsync();

        try
        {
            await using var first = CreateContext(connectionString);
            await using var second = CreateContext(connectionString);
            var firstRequest = NewPendingRequest(requester.Id, recipient.Id);
            var secondRequest = NewPendingRequest(requester.Id, recipient.Id);

            Task<Conversation> firstCreate =
                new ConversationRepository(first).CreateAsync(firstRequest);
            Task<Conversation> secondCreate =
                new ConversationRepository(second).CreateAsync(secondRequest);

            int successes = 0;
            int knownConflicts = 0;
            foreach (Task<Conversation> create in new[] { firstCreate, secondCreate })
            {
                try
                {
                    await create;
                    successes++;
                }
                catch (PendingConversationConflictException)
                {
                    knownConflicts++;
                }
                catch (DbUpdateException)
                {
                }
            }

            Assert.Equal(1, successes);
            Assert.Equal(1, knownConflicts);
        }
        finally
        {
            int low = Math.Min(requester.Id, recipient.Id);
            int high = Math.Max(requester.Id, recipient.Id);
            setup.Conversations.RemoveRange(
                setup.Conversations.Where(candidate =>
                    candidate.ParticipantLowId == low &&
                    candidate.ParticipantHighId == high));
            await setup.SaveChangesAsync();
            setup.Users.RemoveRange(requester, recipient);
            await setup.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task MySqlConcurrentPendingRequestsHaveOneWinnerAndOneOpeningMessage()
    {
        string? connectionString = Environment.GetEnvironmentVariable(
            "ConnectionStrings__DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            IConfigurationRoot development = new ConfigurationBuilder()
                .SetBasePath(FindBackendDirectory())
                .AddJsonFile("appsettings.Development.json", optional: false)
                .Build();
            connectionString = development.GetConnectionString("DefaultConnection");
        }
        Assert.False(string.IsNullOrWhiteSpace(connectionString),
            "A configured MySQL DefaultConnection is required.");

        await using var setup = CreateContext(connectionString);
        await setup.Database.MigrateAsync();
        int suffix = Random.Shared.Next(100000, int.MaxValue);
        var requester = new User { ClerkUserId = $"message-requester-{suffix}", IsActive = true };
        var recipient = new User { ClerkUserId = $"message-recipient-{suffix}", IsActive = true };
        setup.Users.AddRange(requester, recipient);
        await setup.SaveChangesAsync();

        try
        {
            await using var first = CreateContext(connectionString);
            await using var second = CreateContext(connectionString);
            Conversation conversation = NewPendingRequest(requester.Id, recipient.Id);
            first.Conversations.Add(conversation);
            await first.SaveChangesAsync();

            Conversation? firstCopy = await first.Conversations
                .FirstAsync(candidate => candidate.Id == conversation.Id);
            Conversation? secondCopy = await second.Conversations
                .FirstAsync(candidate => candidate.Id == conversation.Id);

            Task acceptFirst = new ConversationRepository(first).AcceptAsync(firstCopy);
            Task acceptSecond = new ConversationRepository(second).AcceptAsync(secondCopy);

            int successes = 0;
            foreach (Task accept in new[] { acceptFirst, acceptSecond })
            {
                try
                {
                    await accept;
                    successes++;
                }
                catch (InvalidOperationException)
                {
                }
            }

            Assert.Equal(1, successes);

            await using var verify = CreateContext(connectionString);
            Assert.Equal(1, await verify.ConversationMessages.CountAsync(message =>
                message.ConversationId == conversation.Id));
        }
        finally
        {
            setup.Conversations.RemoveRange(
                setup.Conversations.Where(candidate =>
                    candidate.ParticipantLowId == Math.Min(requester.Id, recipient.Id) &&
                    candidate.ParticipantHighId == Math.Max(requester.Id, recipient.Id)));
            await setup.SaveChangesAsync();
            setup.Users.RemoveRange(requester, recipient);
            await setup.SaveChangesAsync();
        }
    }

    private static AppDbContext CreateContext(string connectionString)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 40)))
            .Options;
        return new AppDbContext(options);
    }

    private static string GetConnectionString()
    {
        string? connectionString = Environment.GetEnvironmentVariable(
            "ConnectionStrings__DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            IConfigurationRoot development = new ConfigurationBuilder()
                .SetBasePath(FindBackendDirectory())
                .AddJsonFile("appsettings.Development.json", optional: false)
                .Build();
            connectionString = development.GetConnectionString("DefaultConnection");
        }
        Assert.False(string.IsNullOrWhiteSpace(connectionString),
            "A configured MySQL DefaultConnection is required.");
        return connectionString;
    }

    private static Conversation NewPendingRequest(int requesterId, int recipientId)
    {
        int low = Math.Min(requesterId, recipientId);
        int high = Math.Max(requesterId, recipientId);
        return new Conversation
        {
            ParticipantLowId = low,
            ParticipantHighId = high,
            RequesterId = requesterId,
            Status = ConversationStatus.Pending,
            OpeningMessage = "Hello",
            PendingPairKey = $"{low}:{high}",
            CreatedAt = DateTime.UtcNow
        };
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
