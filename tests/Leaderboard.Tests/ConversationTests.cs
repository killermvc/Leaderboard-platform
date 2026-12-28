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

public class ConversationTests
{
    [Fact]
    public async Task CreateRequest_PromotesOpeningOnlyOnAcceptance()
    {
        var conversationRepository = new Mock<IConversationRepository>();
        var userRepository = new Mock<IUserRepository>();
        var friendshipService = new Mock<IFriendshipService>();

        userRepository.Setup(r => r.GetUserByIdAsync(1)).ReturnsAsync(new User { Id = 1, IsActive = true });
        userRepository.Setup(r => r.GetUserByIdAsync(2)).ReturnsAsync(new User { Id = 2, IsActive = true });
        conversationRepository.Setup(r => r.GetPendingForPairAsync(1, 2))
            .ReturnsAsync((Conversation?)null);
        conversationRepository.Setup(r => r.GetLatestForPairAsync(1, 2))
            .ReturnsAsync((Conversation?)null);
        conversationRepository.Setup(r => r.CreateAsync(It.IsAny<Conversation>()))
            .ReturnsAsync((Conversation conversation) => conversation);

        friendshipService.Setup(s => s.IsBlockedEitherDirectionAsync(1, 2))
            .ReturnsAsync(false);

        var service = new MessageService(
            conversationRepository.Object,
            userRepository.Object,
            friendshipService.Object);

        ConversationDto request = await service.CreateRequestAsync(1, 2, "  Hello  ");

        Assert.Equal(ConversationStatus.Pending, request.Status);
        Assert.Equal("Hello", request.OpeningMessage);
        conversationRepository.Verify(r => r.AddMessageAsync(It.IsAny<ConversationMessage>()), Times.Never);
    }

    [Fact]
    public async Task AcceptDeclineAndCloseEnforceParticipantAndRecipientRules()
    {
        var conversation = new Conversation
        {
            Id = 10,
            ParticipantLowId = 1,
            ParticipantHighId = 2,
            RequesterId = 1,
            Status = ConversationStatus.Pending,
            OpeningMessage = "Hello",
            ParticipantLow = new User { Id = 1, ClerkUserId = "user-1" },
            ParticipantHigh = new User { Id = 2, ClerkUserId = "user-2" }
        };
        var repository = new Mock<IConversationRepository>();
        repository.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(conversation);
        repository.Setup(r => r.AcceptAsync(conversation))
            .Callback(() => conversation.Status = ConversationStatus.Accepted)
            .ReturnsAsync(conversation);
        var userRepository = new Mock<IUserRepository>();
        var friendshipService = new Mock<IFriendshipService>();
        friendshipService.Setup(s => s.IsBlockedEitherDirectionAsync(1, 2)).ReturnsAsync(false);
        userRepository.Setup(r => r.GetUserByIdAsync(It.IsAny<int>()))
            .ReturnsAsync((int id) => new User { Id = id, IsActive = true, ClerkUserId = $"user-{id}" });

        var service = new MessageService(repository.Object, userRepository.Object, friendshipService.Object);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AcceptAsync(1, 10));
        await service.AcceptAsync(2, 10);
        repository.Verify(r => r.AcceptAsync(conversation), Times.Once);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeclineAsync(2, 10));
    }

    [Fact]
    public async Task ControllerRejectsApiKeyAndDerivesActorFromNameClaim()
    {
        var service = new Mock<IMessageService>();
        var controller = new ConversationsController(service.Object)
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

        IActionResult apiKeyResult = await controller.CreateRequest(
            new MessageRequestCreateDto { TargetUserId = 2, OpeningMessage = "Hello" });
        Assert.IsType<UnauthorizedObjectResult>(apiKeyResult);

        controller.ControllerContext.HttpContext.User =
            new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.Name, "1") },
                "Bearer"));
        service.Setup(s => s.CreateRequestAsync(1, 2, "Hello")).ReturnsAsync(
            new ConversationDto { Id = 10, Status = ConversationStatus.Pending });

        IActionResult jwtResult = await controller.CreateRequest(
            new MessageRequestCreateDto { TargetUserId = 2, OpeningMessage = "Hello" });

        Assert.IsType<CreatedAtActionResult>(jwtResult);
        service.Verify(s => s.CreateRequestAsync(1, 2, "Hello"), Times.Once);
    }

    [Fact]
    public void EfMappingsContainConversationEntitiesAndPendingUniquePairKey()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseMySql("Server=localhost;Database=leaderboard_test;User=root;", new MySqlServerVersion(new Version(8, 0, 40)))
            .Options;
        using var context = new AppDbContext(options);

        Assert.NotNull(context.Model.FindEntityType(typeof(Conversation)));
        Assert.NotNull(context.Model.FindEntityType(typeof(ConversationMessage)));

        var conversationType = context.Model.FindEntityType(typeof(Conversation))!;
        var pendingKeyIndex = conversationType.GetIndexes().Single(index =>
            index.Properties.Select(property => property.Name).SequenceEqual(
                new[] { "PendingPairKey" }));
        Assert.True(pendingKeyIndex.IsUnique);
    }

    [Fact]
    public async Task DeclinedConversationAllowsLaterRequest()
    {
        var conversationRepository = new Mock<IConversationRepository>();
        var userRepository = new Mock<IUserRepository>();
        var friendshipService = new Mock<IFriendshipService>();

        userRepository.Setup(r => r.GetUserByIdAsync(1))
            .ReturnsAsync(new User { Id = 1, IsActive = true });
        userRepository.Setup(r => r.GetUserByIdAsync(2))
            .ReturnsAsync(new User { Id = 2, IsActive = true });
        conversationRepository.Setup(r => r.GetPendingForPairAsync(1, 2))
            .ReturnsAsync((Conversation?)null);
        conversationRepository.Setup(r => r.GetLatestForPairAsync(1, 2))
            .ReturnsAsync(new Conversation
            {
                Status = ConversationStatus.Declined
            });
        conversationRepository.Setup(r => r.CreateAsync(It.IsAny<Conversation>()))
            .ReturnsAsync((Conversation conversation) => conversation);
        friendshipService.Setup(s => s.IsBlockedEitherDirectionAsync(1, 2))
            .ReturnsAsync(false);

        var service = new MessageService(
            conversationRepository.Object,
            userRepository.Object,
            friendshipService.Object);

        ConversationDto request = await service.CreateRequestAsync(1, 2, "Try again");

        Assert.Equal(ConversationStatus.Pending, request.Status);
        conversationRepository.Verify(r => r.CreateAsync(It.IsAny<Conversation>()), Times.Once);
    }
}
