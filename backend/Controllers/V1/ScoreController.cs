using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Leaderboard.Dtos;
using Leaderboard.Middleware;
using Leaderboard.Models;
using Leaderboard.Repositories;
using Leaderboard.Services;

namespace Leaderboard.Controllers.V1;

/// <summary>
/// Score submission for game clients, authenticated with a per game api key instead of a jwt.
/// Scores submitted here are not tied to a user account, the game client sends the name of the
/// player, and they are approved on submission so they reach the leaderboard without moderation.
/// </summary>
[ApiController]
[Route("api/v1/scores")]
public class ScoreController(
		IScoreRepository scoreRepository,
		IGameRepository gameRepository,
		IClerkDirectoryService clerkDirectoryService,
		ILogger<ScoreController> logger,
		ILeaderboardRepository? leaderboardRepository = null
	) : ControllerBase
{
	private readonly IScoreRepository _scoreRepository = scoreRepository;
	private readonly IGameRepository _gameRepository = gameRepository;
	private readonly ILeaderboardRepository? _leaderboardRepository = leaderboardRepository;
	private readonly IClerkDirectoryService _clerkDirectory = clerkDirectoryService;
	private readonly ILogger _logger = logger;

	/// <summary>
	/// Submits a score for a named player on behalf of a game client.
	/// The score belongs to the game the api key is scoped to and is approved immediately.
	/// </summary>
	/// <response code="201">The score was created and is on the leaderboard.</response>
	/// <response code="400">The payload is missing, malformed, the game does not accept submissions, or the submission ID was already used.</response>
	/// <response code="401">The request was not authenticated with an api key.</response>
	/// <response code="403">The api key lacks the submit permission or is scoped to another game.</response>
	/// <response code="404">The game of the api key does not exist.</response>
	/// <response code="429">The score-submission rate limit was exceeded. The response includes a Retry-After header in seconds.</response>
	/// <response code="503">API-key validation is temporarily unavailable.</response>
	/// <response code="500">An unexpected server error occurred.</response>
	[ProducesResponseType(typeof(ScoreDto), StatusCodes.Status201Created)]
	[ProducesResponseType(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status401Unauthorized)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	[ProducesResponseType(StatusCodes.Status429TooManyRequests)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	[ProducesResponseType(StatusCodes.Status500InternalServerError)]
	[HttpPost("submit")]
	[Authorize]
	public async Task<IActionResult> SubmitScore([FromBody] SubmitScoreRequest request)
	{
		// A jwt cannot submit here, the player behind the score is identified by name only
		if (User.GetApiKeyId() is null)
		{
			return Unauthorized(new { Message = "An api key is required to submit scores." });
		}

		if (!User.HasApiKeyPermission(ApiKeyPermissions.SubmitScores))
		{
			return Forbid();
		}
		if (!User.HasApiKeyLeaderboardAccess(request.LeaderboardId))
		{
			return Forbid();
		}

		int keyGameId = User.GetApiKeyGameId()
			?? throw new InvalidOperationException("The api key is missing its game scope.");

		// The game id is optional in the payload, the key already knows the game it may submit to
		if (request.GameId.HasValue && request.GameId.Value != keyGameId)
		{
			return Forbid();
		}

		Game? game = await _gameRepository.GetGameByIdAsync(keyGameId);
		if (game is null)
		{
			return NotFound(new { Message = "Game not found." });
		}

		try
		{
			if (_leaderboardRepository is not null)
			{
				Leaderboard.Models.Leaderboard? leaderboard =
					await _leaderboardRepository.GetByIdAsync(request.LeaderboardId);
				if (leaderboard is null)
				{
					return NotFound(new { Message = "Leaderboard not found." });
				}
				if (leaderboard.GameId != keyGameId)
				{
					return Forbid();
				}
				if (!leaderboard.IsActive)
				{
					return BadRequest(new { Message = "Leaderboard is inactive." });
				}
			}

			Score score = _leaderboardRepository is null
				? await _scoreRepository.SubmitNamedScoreAsync(
					keyGameId, request.Name!, request.Score, request.SubmissionId!, request.Title, request.Description)
				: await _scoreRepository.SubmitNamedScoreAsync(
					keyGameId, request.LeaderboardId, request.Name!, request.Score,
					request.SubmissionId!, request.Title, request.Description);

			_logger.LogInformation(
				"Api key {ApiKeyId} submitted score {ScoreValue} of player {PlayerName} for game {GameId}, leaderboard {LeaderboardId}, score {ScoreId}.",
				User.GetApiKeyId(), score.Value, score.PlayerName, keyGameId, request.LeaderboardId, score.Id);

			return StatusCode(StatusCodes.Status201Created, await ToScoreDtoAsync(score));
		}
		catch (KeyNotFoundException ex)
		{
			return NotFound(new { Message = ex.Message });
		}
		catch (InvalidOperationException ex)
		{
			return BadRequest(new { Message = ex.Message });
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Error submitting score for game {GameId}.", keyGameId);
			return StatusCode(500, new { Message = "An error occurred while submitting the score." });
		}
	}

	/// <summary>
	/// Deletes all scores submitted by a named player for the game.
	/// </summary>
	/// <response code="204">The score was deleted.</response>
	/// <response code="401">The request was not authenticated with an api key.</response>
	/// <response code="403">The api key lacks the delete permission or is scoped to another game.</response>
	/// <response code="404">No score exists for the player in the requested game.</response>
	/// <response code="500">An unexpected server error occurred.</response>
	[ProducesResponseType(StatusCodes.Status204NoContent)]
	[ProducesResponseType(StatusCodes.Status401Unauthorized)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	[ProducesResponseType(StatusCodes.Status500InternalServerError)]
	[HttpDelete("game/{gameId}/leaderboard/{leaderboardId}/player/{playerName}")]
	[Authorize]
	public async Task<IActionResult> DeleteScore(int gameId, int leaderboardId, string playerName)
	{
		if (!TryAuthorizeGameRead(gameId, leaderboardId, ApiKeyPermissions.DeleteScores, out IActionResult? authorizationResult))
		{
			return authorizationResult!;
		}

		try
		{
			IActionResult? boardError = await ValidateLeaderboardAsync(gameId, leaderboardId);
			if (boardError is not null)
			{
				return boardError;
			}

			await _scoreRepository.DeleteNamedScoresAsync(gameId, leaderboardId, playerName);
			return NoContent();
		}
		catch (KeyNotFoundException ex)
		{
			return NotFound(new { Message = ex.Message });
		}
		catch (InvalidOperationException ex)
		{
			return BadRequest(new { Message = ex.Message });
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Error deleting scores for player {PlayerName} in game {GameId}.", playerName, gameId);
			return StatusCode(500, new { Message = "An error occurred while deleting the score." });
		}
	}

	/// <summary>
	/// Gets the latest approved score submitted by a named player for the game's api key.
	/// </summary>
	/// <remarks>
	/// Send the key in the X-API-Key header. Clients that cannot set headers may use the apiKey
	/// or api_key query parameter instead. The key must have ReadScores permission and be scoped
	/// to the gameId in the route.
	/// </remarks>
	/// <response code="200">The player's latest approved score.</response>
	/// <response code="401">The API key is missing, invalid, revoked, or expired.</response>
	/// <response code="403">The key lacks ReadScores permission or is scoped to another game.</response>
	/// <response code="404">No approved score exists for the player, or the game does not exist.</response>
	/// <response code="503">API-key validation is temporarily unavailable.</response>
	/// <response code="500">An unexpected server error occurred.</response>
	[ProducesResponseType(typeof(ScoreDto), StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status401Unauthorized)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	[ProducesResponseType(StatusCodes.Status500InternalServerError)]
	[HttpGet("game/{gameId}/leaderboard/{leaderboardId}/player/{playerName}")]
	[Authorize]
	public async Task<IActionResult> GetScoreByPlayerName(int gameId, int leaderboardId, string playerName)
	{
		if (!TryAuthorizeGameRead(gameId, leaderboardId, ApiKeyPermissions.ReadScores, out IActionResult? authorizationResult))
		{
			return authorizationResult!;
		}

		IActionResult? boardError = await ValidateLeaderboardAsync(gameId, leaderboardId);
		if (boardError is not null)
		{
			return boardError;
		}

		Score? score = await _scoreRepository.GetBestNamedScoreByLeaderboardAsync(leaderboardId, playerName);
		return score is null
			? NotFound(new { Message = "Score not found." })
			: Ok(await ToScoreDtoAsync(score));
	}

	/// <summary>
	/// Gets the complete approved leaderboard for the game's api key.
	/// </summary>
	/// <remarks>
	/// Send the key in the X-API-Key header. Clients that cannot set headers may use the apiKey
	/// or api_key query parameter instead. The key must have ReadLeaderboard permission and be
	/// scoped to the gameId in the route.
	/// </remarks>
	/// <response code="200">The approved leaderboard, ordered from highest to lowest score.</response>
	/// <response code="401">The API key is missing, invalid, revoked, or expired.</response>
	/// <response code="403">The key lacks ReadLeaderboard permission or is scoped to another game.</response>
	/// <response code="404">The game does not exist.</response>
	/// <response code="503">API-key validation is temporarily unavailable.</response>
	/// <response code="500">An unexpected server error occurred.</response>
	[ProducesResponseType(typeof(List<LeaderboardEntry>), StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status401Unauthorized)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	[ProducesResponseType(StatusCodes.Status500InternalServerError)]
	[HttpGet("game/{gameId}/leaderboard/{leaderboardId}")]
	[Authorize]
	public async Task<IActionResult> GetLeaderboard(int gameId, int leaderboardId)
	{
		if (!TryAuthorizeGameRead(gameId, leaderboardId, ApiKeyPermissions.ReadLeaderboard, out IActionResult? authorizationResult))
		{
			return authorizationResult!;
		}

		try
		{
			IActionResult? boardError = await ValidateLeaderboardAsync(gameId, leaderboardId);
			if (boardError is not null)
			{
				return boardError;
			}

			List<LeaderboardEntry> leaderboard = await _scoreRepository.GetLeaderboardAsync(leaderboardId, int.MaxValue);
			await EnrichLeaderboardAsync(leaderboard);
			return Ok(leaderboard);
		}
		catch (KeyNotFoundException ex)
		{
			return NotFound(new { Message = ex.Message });
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Error retrieving leaderboard for game {GameId}.", gameId);
			return StatusCode(500, new { Message = "An error occurred while retrieving the leaderboard." });
		}
	}

	private async Task<IActionResult?> ValidateLeaderboardAsync(int gameId, int leaderboardId)
	{
		if (_leaderboardRepository is null)
		{
			return null;
		}

		Leaderboard.Models.Leaderboard? leaderboard =
			await _leaderboardRepository.GetByIdAsync(leaderboardId);
		if (leaderboard is null)
		{
			return NotFound(new { Message = "Leaderboard not found." });
		}

		return leaderboard.GameId == gameId
			? null
			: Forbid();
	}

	/// <summary>Compatibility helper for callers that still use the migrated default board.</summary>
	public Task<IActionResult> DeleteScore(int gameId, string playerName) =>
		DeleteLegacyScoreAsync(gameId, playerName);

	private async Task<IActionResult> DeleteLegacyScoreAsync(int gameId, string playerName)
	{
		if (!TryAuthorizeGameRead(gameId, ApiKeyPermissions.DeleteScores, out IActionResult? authorizationResult))
		{
			return authorizationResult!;
		}

		int leaderboardId = await _scoreRepository.GetDefaultLeaderboardIdAsync(gameId);
		if (!User.HasApiKeyLeaderboardAccess(leaderboardId))
		{
			return Forbid();
		}

		await _scoreRepository.DeleteNamedScoresAsync(gameId, leaderboardId, playerName);
		return NoContent();
	}

	/// <summary>Compatibility helper for callers that still use the migrated default board.</summary>
	public async Task<IActionResult> GetScoreByPlayerName(int gameId, string playerName)
	{
		if (!TryAuthorizeGameRead(gameId, ApiKeyPermissions.ReadScores, out IActionResult? authorizationResult))
		{
			return authorizationResult!;
		}

		int leaderboardId = await _scoreRepository.GetDefaultLeaderboardIdAsync(gameId);
		if (!User.HasApiKeyLeaderboardAccess(leaderboardId))
		{
			return Forbid();
		}

		Score? score = await _scoreRepository.GetBestNamedScoreByLeaderboardAsync(leaderboardId, playerName);
		return score is null
			? NotFound(new { Message = "Score not found." })
			: Ok(await ToScoreDtoAsync(score));
	}

	/// <summary>Compatibility helper for callers that still use the migrated default board.</summary>
	public async Task<IActionResult> GetLeaderboard(int gameId)
	{
		if (!TryAuthorizeGameRead(gameId, ApiKeyPermissions.ReadLeaderboard, out IActionResult? authorizationResult))
		{
			return authorizationResult!;
		}

		int leaderboardId = await _scoreRepository.GetDefaultLeaderboardIdAsync(gameId);
		if (!User.HasApiKeyLeaderboardAccess(leaderboardId))
		{
			return Forbid();
		}

		List<LeaderboardEntry> leaderboard = await _scoreRepository.GetLeaderboardAsync(leaderboardId, int.MaxValue);
		await EnrichLeaderboardAsync(leaderboard);
		return Ok(leaderboard);
	}

	private bool TryAuthorizeGameRead(int gameId, ApiKeyPermissions permission, out IActionResult? result)
	{
		return TryAuthorizeGameRead(gameId, null, permission, out result);
	}

	private bool TryAuthorizeGameRead(int gameId, int? leaderboardId, ApiKeyPermissions permission, out IActionResult? result)
	{
		if (User.GetApiKeyId() is null)
		{
			result = Unauthorized(new { Message = "An api key is required to read scores." });
			return false;
		}

		if (!User.HasApiKeyPermission(permission))
		{
			result = Forbid();
			return false;
		}

		if (User.GetApiKeyGameId() != gameId)
		{
			result = Forbid();
			return false;
		}
		if (leaderboardId.HasValue && !User.HasApiKeyLeaderboardAccess(leaderboardId.Value))
		{
			result = Forbid();
			return false;
		}

		result = null;
		return true;
	}

	private async Task<ScoreDto> ToScoreDtoAsync(Score s, CancellationToken cancellationToken = default)
	{
		var ids = new[] { s.User?.ClerkUserId, s.ReviewedBy?.ClerkUserId }
			.Where(id => !string.IsNullOrWhiteSpace(id))
			.Select(id => id!)
			.Distinct(StringComparer.Ordinal)
			.ToArray();
		IReadOnlyDictionary<string, string> displayNames = ids.Length == 0
			? new Dictionary<string, string>(StringComparer.Ordinal)
			: await _clerkDirectory.GetDisplayNamesAsync(ids, cancellationToken);

		string DisplayOrId(string? clerkUserId) =>
			string.IsNullOrWhiteSpace(clerkUserId)
				? string.Empty
				: displayNames.TryGetValue(clerkUserId, out string? displayName) ? displayName : clerkUserId;

		return new ScoreDto
		{
			Id = s.Id,
			User = s.User == null ? null : new UserDto { Id = s.User.Id, Username = DisplayOrId(s.User.ClerkUserId) },
		PlayerName = s.PlayerName,
		Game = s.Game == null ? null : new GameDto { Id = s.Game.Id, Name = s.Game.Name, IsSubmitAllowed = s.Game.SubmitsAllowed},
		LeaderboardId = s.LeaderboardId,
		LeaderboardName = s.Leaderboard?.Name ?? string.Empty,
		Value = s.Value,
		DateAchieved = s.DateAchieved,
		Title = s.Title,
		Description = s.Description,
		Status = s.Status,
		ReviewedBy = s.ReviewedBy == null ? null : new UserDto { Id = s.ReviewedBy.Id, Username = DisplayOrId(s.ReviewedBy.ClerkUserId) },
		ReviewedAt = s.ReviewedAt,
		RejectionReason = s.RejectionReason
	};
	}

	private async Task EnrichLeaderboardAsync(List<LeaderboardEntry> leaderboard, CancellationToken cancellationToken = default)
	{
		var ids = leaderboard
			.Where(entry => entry.UserId.HasValue && !string.IsNullOrWhiteSpace(entry.UserName))
			.Select(entry => entry.UserName!)
			.Distinct(StringComparer.Ordinal)
			.ToArray();
		if (ids.Length == 0)
		{
			return;
		}

		var displayNames = await _clerkDirectory.GetDisplayNamesAsync(ids, cancellationToken);
		foreach (LeaderboardEntry entry in leaderboard)
		{
			if (entry.UserId.HasValue && !string.IsNullOrWhiteSpace(entry.UserName) &&
				displayNames.TryGetValue(entry.UserName!, out string? displayName))
			{
				entry.UserName = displayName;
			}
		}
	}
}

/// <summary>
/// Payload of a score submitted by a game client.
/// </summary>
public class SubmitScoreRequest
{
	/// <summary>
	/// The game the score belongs to. Optional, it defaults to the game the api key is scoped to
	/// and must match it when given.
	/// </summary>
	public int? GameId { get; set; }

	/// <summary>
	/// The leaderboard the score belongs to. It must belong to the game scoped to the api key.
	/// </summary>
	[Required]
	[Range(1, int.MaxValue)]
	public int LeaderboardId { get; set; }

	/// <summary>
	/// The score value reported by the game.
	/// </summary>
	/// <example>12500</example>
	public int Score { get; set; }

	/// <summary>
	/// Client-generated unique identifier for this submission. It must not have been used previously
	/// for this game.
	/// </summary>
	[Required]
	[StringLength(128, MinimumLength = 1)]
	public string? SubmissionId { get; set; }

	/// <summary>
	/// The name of the player. The score is not tied to a user account, so this name is how the
	/// player shows up on the leaderboard. Same name, same leaderboard entry, latest score counts.
	/// </summary>
	[Required]
	[RegularExpression(@".*\S.*", ErrorMessage = "Name cannot be empty or whitespace.")]
	[StringLength(64, MinimumLength = 1)]
	public string? Name { get; set; }

	/// <summary>
	/// Optional title of the score post. Defaults to "GameName - ScoreValue".
	/// </summary>
	/// <example>Level 7 completed</example>
	public string? Title { get; set; }

	/// <summary>
	/// Optional description of the score post.
	/// </summary>
	/// <example>Finished the bonus route without taking damage.</example>
	public string? Description { get; set; }
}
