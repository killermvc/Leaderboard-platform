using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Leaderboard.Controllers.V1;
using Leaderboard.Dtos;
using Leaderboard.Middleware;
using Leaderboard.Models;
using Leaderboard.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Leaderboard.Tests;

public class V1ScoreControllerTests
{
	[Fact]
	public async Task SubmitScore_WithSelectedBoard_UsesThatBoard()
	{
		var scoreRepository = new Mock<IScoreRepository>();
		var gameRepository = new Mock<IGameRepository>();
		var leaderboardRepository = new Mock<ILeaderboardRepository>();
		var game = new Game { Id = 7, Name = "Arcade", Description = "Test game" };
		var board = new Leaderboard.Models.Leaderboard { Id = 11, GameId = 7, Name = "Season", IsActive = true };
		var score = new Score
		{
			Id = 42, Game = game, Leaderboard = board, LeaderboardId = board.Id,
			PlayerName = "Ryu", Value = 9000, Status = ScoreStatus.Approved
		};
		gameRepository.Setup(repository => repository.GetGameByIdAsync(7)).ReturnsAsync(game);
		leaderboardRepository.Setup(repository => repository.GetByIdAsync(11))
			.ReturnsAsync(board);
		scoreRepository
			.Setup(repository => repository.SubmitNamedScoreAsync(7, 11, "Ryu", 9000, "submission-1", null, null))
			.ReturnsAsync(score);

		var controller = CreateController(
			scoreRepository, gameRepository, ApiKeyPermissions.SubmitScores, 7, leaderboardRepository,
			leaderboardIds: [11]);
		var result = await controller.SubmitScore(new SubmitScoreRequest
		{
			LeaderboardId = 11, Name = "Ryu", Score = 9000, SubmissionId = "submission-1"
		});

		Assert.Equal(StatusCodes.Status201Created, Assert.IsType<ObjectResult>(result).StatusCode);
		scoreRepository.Verify(
			repository => repository.SubmitNamedScoreAsync(7, 11, "Ryu", 9000, "submission-1", null, null),
			Times.Once);
	}

	[Fact]
	public async Task SubmitScore_WithoutLeaderboardScope_ReturnsForbidden()
	{
		var scoreRepository = new Mock<IScoreRepository>();
		var gameRepository = new Mock<IGameRepository>();
		var controller = CreateController(
			scoreRepository,
			gameRepository,
			ApiKeyPermissions.SubmitScores,
			7,
			leaderboardIds: [12]);

		var result = await controller.SubmitScore(new SubmitScoreRequest
		{
			LeaderboardId = 11,
			Name = "Ryu",
			Score = 100,
			SubmissionId = "submission-1"
		});

		Assert.IsType<ForbidResult>(result);
		gameRepository.Verify(repository => repository.GetGameByIdAsync(It.IsAny<int>()), Times.Never);
		scoreRepository.Verify(
			repository => repository.SubmitNamedScoreAsync(
				It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<int>(),
				It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>()),
			Times.Never);
	}

	[Fact]
	public async Task SubmitScore_WithBoardFromAnotherGame_ReturnsForbidden()
	{
		var leaderboardRepository = new Mock<ILeaderboardRepository>();
		leaderboardRepository.Setup(repository => repository.GetByIdAsync(11))
			.ReturnsAsync(new Leaderboard.Models.Leaderboard { Id = 11, GameId = 8, Name = "Other" });
		var gameRepository = new Mock<IGameRepository>();
		gameRepository.Setup(repository => repository.GetGameByIdAsync(7))
			.ReturnsAsync(new Game { Id = 7, Name = "Arcade", Description = "Test game" });
		var scoreRepository = new Mock<IScoreRepository>();
		var controller = CreateController(
			scoreRepository, gameRepository, ApiKeyPermissions.SubmitScores, 7, leaderboardRepository);

		var result = await controller.SubmitScore(new SubmitScoreRequest
		{
			LeaderboardId = 11, Name = "Ryu", Score = 100, SubmissionId = "submission-1"
		});

		Assert.IsType<ForbidResult>(result);
		scoreRepository.Verify(
			repository => repository.SubmitNamedScoreAsync(
				It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<int>(),
				It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>()),
			Times.Never);
	}

	[Fact]
	public async Task SubmitScore_WithInactiveBoard_ReturnsBadRequest()
	{
		var leaderboardRepository = new Mock<ILeaderboardRepository>();
		leaderboardRepository.Setup(repository => repository.GetByIdAsync(11))
			.ReturnsAsync(new Leaderboard.Models.Leaderboard
			{
				Id = 11, GameId = 7, Name = "Closed", IsActive = false
			});
		var gameRepository = new Mock<IGameRepository>();
		gameRepository.Setup(repository => repository.GetGameByIdAsync(7))
			.ReturnsAsync(new Game { Id = 7, Name = "Arcade", Description = "Test game" });
		var controller = CreateController(
			new Mock<IScoreRepository>(), gameRepository,
			ApiKeyPermissions.SubmitScores, 7, leaderboardRepository, leaderboardIds: [11]);

		var result = await controller.SubmitScore(new SubmitScoreRequest
		{
			LeaderboardId = 11, Name = "Ryu", Score = 100, SubmissionId = "submission-1"
		});

		Assert.IsType<BadRequestObjectResult>(result);
	}

	[Fact]
	public async Task SubmitScore_WithApiKeyAndPermission_CreatesApprovedAnonymousScore()
	{
		var scoreRepository = new Mock<IScoreRepository>();
		var gameRepository = new Mock<IGameRepository>();
		var game = new Game { Id = 7, Name = "Arcade", Description = "Test game" };
		var score = new Score
		{
			Id = 42,
			Game = game,
			PlayerName = "Ryu",
			Value = 9000,
			Status = ScoreStatus.Approved,
			Title = "New record"
		};

		gameRepository.Setup(repository => repository.GetGameByIdAsync(7)).ReturnsAsync(game);
		scoreRepository
			.Setup(repository => repository.SubmitNamedScoreAsync(7, "Ryu", 9000, "submission-1", "New record", null))
			.ReturnsAsync(score);

		var controller = CreateController(scoreRepository, gameRepository, ApiKeyPermissions.SubmitScores, 7);
		var result = await controller.SubmitScore(new SubmitScoreRequest
		{
			Name = "Ryu",
			Score = 9000,
			SubmissionId = "submission-1",
			Title = "New record"
		});

		var created = Assert.IsType<ObjectResult>(result);
		Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
		var response = Assert.IsType<ScoreDto>(created.Value);
		Assert.Equal(ScoreStatus.Approved, response.Status);
		Assert.Null(response.User);
		Assert.Equal("Ryu", response.PlayerName);
		scoreRepository.Verify(repository => repository.SubmitNamedScoreAsync(7, "Ryu", 9000, "submission-1", "New record", null), Times.Once);
	}

	[Fact]
	public async Task DeleteScore_WithPermission_DeletesPlayerScores()
	{
		var scoreRepository = new Mock<IScoreRepository>();
		scoreRepository.Setup(repository => repository.GetDefaultLeaderboardIdAsync(7)).ReturnsAsync(7);
		var controller = CreateController(scoreRepository, new Mock<IGameRepository>(), ApiKeyPermissions.DeleteScores, 7);

		var result = await controller.DeleteScore(7, "Ryu");

		Assert.IsType<NoContentResult>(result);
		scoreRepository.Verify(repository => repository.DeleteNamedScoresAsync(7, 7, "Ryu"), Times.Once);
	}

	[Fact]
	public async Task DeleteScore_WithoutPermission_ReturnsForbidden()
	{
		var scoreRepository = new Mock<IScoreRepository>();
		var controller = CreateController(scoreRepository, new Mock<IGameRepository>(), ApiKeyPermissions.ReadScores, 7);

		var result = await controller.DeleteScore(7, "Ryu");

		Assert.IsType<ForbidResult>(result);
		scoreRepository.Verify(repository => repository.DeleteNamedScoresAsync(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
	}

	[Fact]
	public async Task DeleteScore_ForDifferentGame_ReturnsForbidden()
	{
		var scoreRepository = new Mock<IScoreRepository>();
		var controller = CreateController(scoreRepository, new Mock<IGameRepository>(), ApiKeyPermissions.DeleteScores, 7);

		var result = await controller.DeleteScore(8, "Ryu");

		Assert.IsType<ForbidResult>(result);
		scoreRepository.Verify(repository => repository.DeleteNamedScoresAsync(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
	}

	[Fact]
	public async Task SubmitScore_WithoutApiKey_ReturnsUnauthorized()
	{
		var scoreRepository = new Mock<IScoreRepository>();
		var gameRepository = new Mock<IGameRepository>();
		var controller = CreateController(scoreRepository, gameRepository, ApiKeyPermissions.SubmitScores, 7, authenticated: false);

		var result = await controller.SubmitScore(new SubmitScoreRequest { Name = "Ryu", Score = 100 });

		Assert.IsType<UnauthorizedObjectResult>(result);
		scoreRepository.Verify(repository => repository.SubmitNamedScoreAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>()), Times.Never);
	}

	[Fact]
	public async Task SubmitScore_WithoutSubmitPermission_ReturnsForbidden()
	{
		var scoreRepository = new Mock<IScoreRepository>();
		var gameRepository = new Mock<IGameRepository>();
		var controller = CreateController(scoreRepository, gameRepository, ApiKeyPermissions.ReadScores, 7);

		var result = await controller.SubmitScore(new SubmitScoreRequest { Name = "Ryu", Score = 100 });

		Assert.IsType<ForbidResult>(result);
		gameRepository.Verify(repository => repository.GetGameByIdAsync(It.IsAny<int>()), Times.Never);
	}

	[Fact]
	public async Task SubmitScore_WithDifferentGameId_ReturnsForbidden()
	{
		var scoreRepository = new Mock<IScoreRepository>();
		var gameRepository = new Mock<IGameRepository>();
		var controller = CreateController(scoreRepository, gameRepository, ApiKeyPermissions.SubmitScores, 7);

		var result = await controller.SubmitScore(new SubmitScoreRequest { GameId = 8, Name = "Ryu", Score = 100 });

		Assert.IsType<ForbidResult>(result);
		gameRepository.Verify(repository => repository.GetGameByIdAsync(It.IsAny<int>()), Times.Never);
	}

	[Fact]
	public async Task SubmitScore_WithMatchingGameId_Succeeds()
	{
		var scoreRepository = new Mock<IScoreRepository>();
		var gameRepository = new Mock<IGameRepository>();
		var game = new Game { Id = 7, Name = "Arcade", Description = "Test game" };
		var score = new Score { Id = 42, Game = game, PlayerName = "Ryu", Value = 100, Status = ScoreStatus.Approved };
		gameRepository.Setup(repository => repository.GetGameByIdAsync(7)).ReturnsAsync(game);
		scoreRepository.Setup(repository => repository.SubmitNamedScoreAsync(7, "Ryu", 100, "submission-1", null, null))
			.ReturnsAsync(score);
		var controller = CreateController(scoreRepository, gameRepository, ApiKeyPermissions.SubmitScores, 7);

		var result = await controller.SubmitScore(new SubmitScoreRequest
		{
			GameId = 7,
			Name = "Ryu",
			Score = 100,
			SubmissionId = "submission-1"
		});

		Assert.Equal(StatusCodes.Status201Created, Assert.IsType<ObjectResult>(result).StatusCode);
	}

	[Fact]
	public async Task SubmitScore_WhenGameMissing_ReturnsNotFound()
	{
		var gameRepository = new Mock<IGameRepository>();
		gameRepository.Setup(repository => repository.GetGameByIdAsync(7)).ReturnsAsync((Game?)null);
		var controller = CreateController(new Mock<IScoreRepository>(), gameRepository, ApiKeyPermissions.SubmitScores, 7);

		var result = await controller.SubmitScore(ValidRequest());

		Assert.IsType<NotFoundObjectResult>(result);
	}

	[Fact]
	public async Task SubmitScore_WhenRepositoryCannotFindGame_ReturnsNotFound()
	{
		var gameRepository = new Mock<IGameRepository>();
		gameRepository.Setup(repository => repository.GetGameByIdAsync(7))
			.ReturnsAsync(new Game { Id = 7, Name = "Arcade", Description = "Test game" });
		var scoreRepository = new Mock<IScoreRepository>();
		scoreRepository.Setup(repository => repository.SubmitNamedScoreAsync(7, "Ryu", 100, "submission-1", null, null))
			.ThrowsAsync(new KeyNotFoundException("Game not found"));
		var controller = CreateController(scoreRepository, gameRepository, ApiKeyPermissions.SubmitScores, 7);

		var result = await controller.SubmitScore(ValidRequest());

		Assert.IsType<NotFoundObjectResult>(result);
	}

	[Fact]
	public async Task SubmitScore_WhenRepositoryRejectsSubmission_ReturnsBadRequest()
	{
		var gameRepository = new Mock<IGameRepository>();
		gameRepository.Setup(repository => repository.GetGameByIdAsync(7))
			.ReturnsAsync(new Game { Id = 7, Name = "Arcade", Description = "Test game" });
		var scoreRepository = new Mock<IScoreRepository>();
		scoreRepository.Setup(repository => repository.SubmitNamedScoreAsync(7, "Ryu", 100, "submission-1", null, null))
			.ThrowsAsync(new InvalidOperationException("Duplicate submission"));
		var controller = CreateController(scoreRepository, gameRepository, ApiKeyPermissions.SubmitScores, 7);

		var result = await controller.SubmitScore(ValidRequest());

		Assert.IsType<BadRequestObjectResult>(result);
	}

	[Fact]
	public async Task SubmitScore_WhenSubmissionIdIsRepeated_ReturnsBadRequest()
	{
		var gameRepository = new Mock<IGameRepository>();
		gameRepository.Setup(repository => repository.GetGameByIdAsync(7))
			.ReturnsAsync(new Game { Id = 7, Name = "Arcade", Description = "Test game" });
		var scoreRepository = new Mock<IScoreRepository>();
		scoreRepository.Setup(repository => repository.SubmitNamedScoreAsync(7, "Ryu", 100, "submission-1", null, null))
			.ThrowsAsync(new InvalidOperationException("Submission ID 'submission-1' has already been used for this game."));
		var controller = CreateController(scoreRepository, gameRepository, ApiKeyPermissions.SubmitScores, 7);

		var result = await controller.SubmitScore(ValidRequest());

		var badRequest = Assert.IsType<BadRequestObjectResult>(result);
		Assert.Contains("already been used", badRequest.Value?.ToString());
	}

	[Fact]
	public async Task SubmitScore_WhenRepositoryFailsUnexpectedly_ReturnsInternalServerError()
	{
		var gameRepository = new Mock<IGameRepository>();
		gameRepository.Setup(repository => repository.GetGameByIdAsync(7))
			.ReturnsAsync(new Game { Id = 7, Name = "Arcade", Description = "Test game" });
		var scoreRepository = new Mock<IScoreRepository>();
		scoreRepository.Setup(repository => repository.SubmitNamedScoreAsync(7, "Ryu", 100, "submission-1", null, null))
			.ThrowsAsync(new Exception("database failure"));
		var controller = CreateController(scoreRepository, gameRepository, ApiKeyPermissions.SubmitScores, 7);

		var result = await controller.SubmitScore(ValidRequest());

		Assert.Equal(StatusCodes.Status500InternalServerError, Assert.IsType<ObjectResult>(result).StatusCode);
	}

	[Fact]
	public async Task SubmitScore_WithJwtOnlyClaims_ReturnsUnauthorized()
	{
		var scoreRepository = new Mock<IScoreRepository>();
		var gameRepository = new Mock<IGameRepository>();
		var controller = CreateController(scoreRepository, gameRepository, ApiKeyPermissions.None, 7, authenticated: false);
		controller.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
			[new Claim(ClaimTypes.Name, "8")], "Bearer"));

		var result = await controller.SubmitScore(ValidRequest());

		Assert.IsType<UnauthorizedObjectResult>(result);
	}

	[Fact]
	public async Task GetScoreByPlayerName_WithReadPermission_ReturnsBestScore()
	{
		var scoreRepository = new Mock<IScoreRepository>();
		var gameRepository = new Mock<IGameRepository>();
		var score = new Score
		{
			Id = 42,
			Game = new Game { Id = 7, Name = "Arcade", Description = "Test game" },
			PlayerName = "Ryu",
			Value = 9000,
			Status = ScoreStatus.Approved
		};
		scoreRepository
			.Setup(repository => repository.GetDefaultLeaderboardIdAsync(7))
			.ReturnsAsync(7);
		scoreRepository
			.Setup(repository => repository.GetBestNamedScoreByLeaderboardAsync(7, "Ryu"))
			.ReturnsAsync(score);

		var controller = CreateController(scoreRepository, gameRepository, ApiKeyPermissions.ReadScores, 7);
		var result = await controller.GetScoreByPlayerName(7, "Ryu");

		var response = Assert.IsType<OkObjectResult>(result);
		var scoreDto = Assert.IsType<ScoreDto>(response.Value);
		Assert.Equal("Ryu", scoreDto.PlayerName);
		Assert.Equal(9000, scoreDto.Value);
	}

	[Fact]
	public async Task GetLeaderboard_WithReadPermission_ReturnsEntireGameLeaderboard()
	{
		var scoreRepository = new Mock<IScoreRepository>();
		var gameRepository = new Mock<IGameRepository>();
		var leaderboard = new List<LeaderboardEntry>
		{
			new() { UserName = "Ryu", Score = 9000 }
		};
		scoreRepository
			.Setup(repository => repository.GetLeaderboardAsync(7, int.MaxValue))
			.ReturnsAsync(leaderboard);
		scoreRepository
			.Setup(repository => repository.GetDefaultLeaderboardIdAsync(7))
			.ReturnsAsync(7);

		var controller = CreateController(scoreRepository, gameRepository, ApiKeyPermissions.ReadLeaderboard, 7);
		var result = await controller.GetLeaderboard(7);

		var response = Assert.IsType<OkObjectResult>(result);
		Assert.Same(leaderboard, response.Value);
		scoreRepository.Verify(repository => repository.GetLeaderboardAsync(7, int.MaxValue), Times.Once);
	}

	[Fact]
	public async Task GetScoreByPlayerName_WithoutReadPermission_ReturnsForbidden()
	{
		var scoreRepository = new Mock<IScoreRepository>();
		var gameRepository = new Mock<IGameRepository>();
		var controller = CreateController(scoreRepository, gameRepository, ApiKeyPermissions.ReadLeaderboard, 7);

		var result = await controller.GetScoreByPlayerName(7, "Ryu");

		Assert.IsType<ForbidResult>(result);
		scoreRepository.Verify(repository => repository.GetBestNamedScoreByGameAsync(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
	}

	[Fact]
	public async Task GetLeaderboard_WithDifferentGameId_ReturnsForbidden()
	{
		var scoreRepository = new Mock<IScoreRepository>();
		var gameRepository = new Mock<IGameRepository>();
		var controller = CreateController(scoreRepository, gameRepository, ApiKeyPermissions.ReadLeaderboard, 7);

		var result = await controller.GetLeaderboard(8);

		Assert.IsType<ForbidResult>(result);
		scoreRepository.Verify(repository => repository.GetLeaderboardAsync(It.IsAny<int>(), It.IsAny<int>()), Times.Never);
	}

	[Fact]
	public async Task GetLeaderboard_WithoutLeaderboardScope_ReturnsForbidden()
	{
		var scoreRepository = new Mock<IScoreRepository>();
		var leaderboardRepository = new Mock<ILeaderboardRepository>();
		var controller = CreateController(
			scoreRepository,
			new Mock<IGameRepository>(),
			ApiKeyPermissions.ReadLeaderboard,
			7,
			leaderboardRepository,
			leaderboardIds: [12]);

		var result = await controller.GetLeaderboard(7, 11);

		Assert.IsType<ForbidResult>(result);
		leaderboardRepository.Verify(repository => repository.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
		scoreRepository.Verify(repository => repository.GetLeaderboardAsync(It.IsAny<int>(), It.IsAny<int>()), Times.Never);
	}

	[Theory]
	[InlineData(" ")]
	[InlineData("\t\n")]
	public void SubmitScoreRequest_RejectsWhitespaceOnlyName(string name)
	{
		var request = new SubmitScoreRequest { Name = name, Score = 100 };
		var validationContext = new ValidationContext(request);
		var errors = new List<ValidationResult>();

		Assert.False(Validator.TryValidateObject(request, validationContext, errors, validateAllProperties: true));

		Assert.Contains(errors, error => error.MemberNames.Contains(nameof(SubmitScoreRequest.Name)));
	}

	[Fact]
	public void SubmitScoreRequest_RequiresSubmissionId()
	{
		var request = new SubmitScoreRequest { Name = "Ryu", Score = 100 };
		var validationContext = new ValidationContext(request);
		var errors = new List<ValidationResult>();

		Assert.False(Validator.TryValidateObject(request, validationContext, errors, validateAllProperties: true));

		Assert.Contains(errors, error => error.MemberNames.Contains(nameof(SubmitScoreRequest.SubmissionId)));
	}

	[Fact]
	public void SubmitScoreRequest_RequiresLeaderboardId()
	{
		var request = new SubmitScoreRequest { Name = "Ryu", Score = 100, SubmissionId = "submission-1" };
		var validationContext = new ValidationContext(request);
		var errors = new List<ValidationResult>();

		Assert.False(Validator.TryValidateObject(request, validationContext, errors, validateAllProperties: true));
		Assert.Contains(errors, error => error.MemberNames.Contains(nameof(SubmitScoreRequest.LeaderboardId)));
	}

	[Fact]
	public void SubmitScoreRequest_RejectsOversizedNameAndSubmissionId()
	{
		var request = new SubmitScoreRequest
		{
			Name = new string('n', 65),
			Score = 100,
			SubmissionId = new string('s', 129)
		};
		var validationContext = new ValidationContext(request);
		var errors = new List<ValidationResult>();

		Assert.False(Validator.TryValidateObject(request, validationContext, errors, validateAllProperties: true));
		Assert.Contains(errors, error => error.MemberNames.Contains(nameof(SubmitScoreRequest.Name)));
		Assert.Contains(errors, error => error.MemberNames.Contains(nameof(SubmitScoreRequest.SubmissionId)));
	}

	private static ScoreController CreateController(
		Mock<IScoreRepository> scoreRepository,
		Mock<IGameRepository> gameRepository,
		ApiKeyPermissions permissions,
		int gameId,
		Mock<ILeaderboardRepository>? leaderboardRepository = null,
		bool authenticated = true,
		int[]? leaderboardIds = null)
	{
		var controller = new ScoreController(
			scoreRepository.Object,
			gameRepository.Object,
			Mock.Of<Leaderboard.Services.IClerkDirectoryService>(),
			NullLogger<ScoreController>.Instance,
			leaderboardRepository?.Object);

		var claims = new List<Claim>();
		if (authenticated)
		{
			claims.Add(new Claim(ApiKeyClaims.KeyId, "12"));
			claims.Add(new Claim(ApiKeyClaims.GameId, gameId.ToString()));
			claims.Add(new Claim(ApiKeyClaims.Permissions, ((int)permissions).ToString()));
			claims.AddRange((leaderboardIds ?? [0, gameId, 11])
				.Select(id => new Claim(ApiKeyClaims.LeaderboardId, id.ToString())));
		}

		controller.ControllerContext = new ControllerContext
		{
			HttpContext = new DefaultHttpContext
			{
				User = new ClaimsPrincipal(new ClaimsIdentity(claims, authenticated ? ApiKeyClaims.AuthenticationType : null))
			}
		};

		return controller;
	}

	private static SubmitScoreRequest ValidRequest() => new()
	{
		Name = "Ryu",
		Score = 100,
		SubmissionId = "submission-1"
	};
}
