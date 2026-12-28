using System.Security.Claims;
using Leaderboard.Controllers;
using Leaderboard.Dtos;
using Leaderboard.Models;
using Leaderboard.Repositories;
using Leaderboard.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace Leaderboard.Tests;

public class FriendshipTests
{
	[Fact]
	public async Task CreateRequest_PersistsForValidActivePair()
	{
		var repository = new Mock<IFriendshipRepository>();
		repository.Setup(r => r.GetActiveUserAsync(1)).ReturnsAsync(new User { Id = 1, IsActive = true });
		repository.Setup(r => r.GetActiveUserAsync(2)).ReturnsAsync(new User { Id = 2, IsActive = true });
		repository.Setup(r => r.GetBlockAsync(1, 2)).ReturnsAsync((UserBlock?)null);
		repository.Setup(r => r.GetFriendshipAsync(1, 2)).ReturnsAsync((Friendship?)null);
		repository.Setup(r => r.GetPendingRequestAsync(1, 2)).ReturnsAsync((FriendRequest?)null);
		repository.Setup(r => r.GetPendingRequestAsync(2, 1)).ReturnsAsync((FriendRequest?)null);
		repository.Setup(r => r.CreateRequestAsync(1, 2)).ReturnsAsync(new FriendRequest
		{
			Id = 10,
			SenderUserId = 1,
			RecipientUserId = 2,
			SentAt = DateTime.UtcNow
		});

		var service = new FriendshipService(repository.Object);

		FriendRequestReceiptDto receipt = await service.CreateRequestAsync(1, 2);

		Assert.Equal(10, receipt.Id);
		Assert.Equal("Pending", receipt.Status);
		repository.Verify(r => r.CreateRequestAsync(1, 2), Times.Once);
	}

	[Fact]
	public async Task CreateRequestRejectsSelfInactiveDuplicateFriendAndBlock()
	{
		var repository = new Mock<IFriendshipRepository>();
		repository.Setup(r => r.GetActiveUserAsync(1)).ReturnsAsync(new User { Id = 1, IsActive = true });
		repository.Setup(r => r.GetActiveUserAsync(2)).ReturnsAsync((User?)null);
		var service = new FriendshipService(repository.Object);

		await Assert.ThrowsAsync<ArgumentException>(() => service.CreateRequestAsync(1, 1));
		await Assert.ThrowsAsync<KeyNotFoundException>(() => service.CreateRequestAsync(1, 2));

		repository.Setup(r => r.GetActiveUserAsync(2)).ReturnsAsync(new User { Id = 2, IsActive = true });
		repository.Setup(r => r.GetBlockAsync(1, 2)).ReturnsAsync(new UserBlock { BlockerUserId = 2, BlockedUserId = 1 });
		await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateRequestAsync(1, 2));
	}

	[Fact]
	public async Task ControllerRejectsApiKeyAndDerivesActorFromNameClaim()
	{
		var service = new Mock<IFriendshipService>();
		var controller = new FriendshipsController(service.Object)
		{
			ControllerContext = new ControllerContext
			{
				HttpContext = new DefaultHttpContext
				{
					User = new ClaimsPrincipal(new ClaimsIdentity(
						new[]
						{
							new Claim("apikey:id", "7"),
							new Claim(ClaimTypes.Name, "1")
						},
						"ApiKey"))
				}
			}
		};

		IActionResult apiKeyResult = await controller.CreateRequest(new FriendRequestCreateDto { TargetUserId = 2 });
		Assert.IsType<UnauthorizedObjectResult>(apiKeyResult);

		controller.ControllerContext.HttpContext.User =
			new ClaimsPrincipal(new ClaimsIdentity(
				new[] { new Claim(ClaimTypes.Name, "1") },
				"Bearer"));
		service.Setup(s => s.CreateRequestAsync(1, 2)).ReturnsAsync(new FriendRequestReceiptDto
		{
			Id = 10,
			SenderUserId = 1,
			RecipientUserId = 2
		});

		IActionResult jwtResult = await controller.CreateRequest(new FriendRequestCreateDto { TargetUserId = 2 });

		Assert.IsType<CreatedAtActionResult>(jwtResult);
		service.Verify(s => s.CreateRequestAsync(1, 2), Times.Once);
	}

	[Fact]
	public void EfMappingsContainRelationshipEntitiesAndUniquePairs()
	{
		var options = new DbContextOptionsBuilder<AppDbContext>()
			.UseMySql("Server=localhost;Database=leaderboard_test;User=root;", new MySqlServerVersion(new Version(8, 0, 40)))
			.Options;
		using var context = new AppDbContext(options);

		Assert.NotNull(context.Model.FindEntityType(typeof(FriendRequest)));
		Assert.NotNull(context.Model.FindEntityType(typeof(Friendship)));
		Assert.NotNull(context.Model.FindEntityType(typeof(UserBlock)));

		var friendRequestType = context.Model.FindEntityType(typeof(FriendRequest))!;
		var friendshipType = context.Model.FindEntityType(typeof(Friendship))!;
		var blockType = context.Model.FindEntityType(typeof(UserBlock))!;
		var friendRequestIndex = friendRequestType.GetIndexes().Single(index =>
			index.Properties.Select(property => property.Name).SequenceEqual(
				new[] { "SenderUserId", "RecipientUserId" }));
		var friendshipIndex = friendshipType.GetIndexes().Single(index =>
			index.Properties.Select(property => property.Name).SequenceEqual(
				new[] { "UserId1", "UserId2" }));
		var blockIndex = blockType.GetIndexes().Single(index =>
			index.Properties.Select(property => property.Name).SequenceEqual(
				new[] { "BlockerUserId", "BlockedUserId" }));

		Assert.True(friendRequestIndex?.IsUnique);
		Assert.True(friendshipIndex?.IsUnique);
		Assert.True(blockIndex?.IsUnique);
	}

	[Fact]
	public async Task AcceptDeclineAndCancelEnforceOwnerScope()
	{
		var request = new FriendRequest
		{
			Id = 10,
			SenderUserId = 1,
			RecipientUserId = 2
		};
		var repository = new Mock<IFriendshipRepository>();
		repository.Setup(r => r.GetRequestByIdAsync(10)).ReturnsAsync(request);
		var service = new FriendshipService(repository.Object);

		await service.AcceptRequestAsync(2, 10);
		repository.Verify(r => r.AcceptRequestAsync(request), Times.Once);

		await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AcceptRequestAsync(1, 10));
		await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.DeclineRequestAsync(1, 10));
		await service.DeclineRequestAsync(2, 10);
		repository.Verify(r => r.DeleteRequestAsync(request), Times.Once);

		await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CancelRequestAsync(2, 10));
		await service.CancelRequestAsync(1, 10);
		repository.Verify(r => r.DeleteRequestAsync(request), Times.Exactly(2));
	}

	[Fact]
	public async Task RemovingFriendshipKeepsPendingConversationRequest()
	{
		var options = new DbContextOptionsBuilder<AppDbContext>()
			.UseInMemoryDatabase(Guid.NewGuid().ToString())
			.Options;
		using var context = new AppDbContext(options);
		context.Users.AddRange(
			new User { Id = 1, ClerkUserId = "clerk-1", IsActive = true },
			new User { Id = 2, ClerkUserId = "clerk-2", IsActive = true });
		context.Friendships.Add(new Friendship
		{
			UserId1 = 1,
			UserId2 = 2,
			AcceptedAt = DateTime.UtcNow
		});
		context.Conversations.Add(new Conversation
		{
			ParticipantLowId = 1,
			ParticipantHighId = 2,
			RequesterId = 1,
			Status = ConversationStatus.Pending,
			PendingPairKey = "pending:1:2",
			OpeningMessage = "Hello"
		});
		await context.SaveChangesAsync();

		var repository = new FriendshipRepository(context);
		await repository.RemoveFriendshipAsync(1, 2);

		Assert.Null(await context.Friendships.SingleOrDefaultAsync());
		Assert.NotNull(await context.Conversations.SingleOrDefaultAsync(
			conversation => conversation.Status == ConversationStatus.Pending));
	}
}
