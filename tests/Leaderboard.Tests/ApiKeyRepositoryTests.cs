using Leaderboard.Models;
using Leaderboard.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Leaderboard.Tests;

public class ApiKeyRepositoryTests
{
	[Fact]
	public async Task AddAndGetByHash_PersistsLeaderboardScopes()
	{
		var options = new DbContextOptionsBuilder<AppDbContext>()
			.UseInMemoryDatabase(Guid.NewGuid().ToString())
			.Options;
		await using var context = new AppDbContext(options);
		var game = new Game { Id = 1, Name = "Arcade", Description = "Test game" };
		var allowed = new Leaderboard.Models.Leaderboard { Id = 10, GameId = 1, Name = "Season" };
		var unselected = new Leaderboard.Models.Leaderboard { Id = 11, GameId = 1, Name = "All time" };
		context.AddRange(game, new User { Id = 5, ClerkUserId = "user-5" }, allowed, unselected);
		await context.SaveChangesAsync();

		var repository = new ApiKeyRepository(context);
		await repository.AddAsync(new ApiKey
		{
			Name = "Production",
			KeyHash = "hash",
			GameId = game.Id,
			UserId = 5,
			Leaderboards = [allowed]
		});

		ApiKey? loaded = await repository.GetByHashAsync("hash");

		Assert.NotNull(loaded);
		Assert.Equal([allowed.Id], loaded!.Leaderboards.Select(board => board.Id));
	}
}
