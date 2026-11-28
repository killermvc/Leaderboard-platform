using System.Security.Claims;
using Leaderboard.Dtos;
using Leaderboard.Middleware;
using Leaderboard.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leaderboard.Controllers;

[ApiController]
[Route("api/friends")]
public class FriendshipsController(IFriendshipService friendshipService) : ControllerBase
{
	private readonly IFriendshipService _friendshipService = friendshipService;

	[HttpPost("requests")]
	[Authorize]
	public async Task<IActionResult> CreateRequest([FromBody] FriendRequestCreateDto? request)
	{
		if (HttpContext?.User.GetApiKeyId().HasValue == true)
		{
			return Unauthorized(new { message = "API-key principals cannot create friend requests." });
		}

		if (request is null)
		{
			return BadRequest(new { message = "A target user id is required." });
		}

		if (!TryGetLocalUserId(out int actorUserId))
		{
			return Unauthorized(new { message = "A valid platform user identity is required." });
		}

		try
		{
			FriendRequestReceiptDto receipt =
				await _friendshipService.CreateRequestAsync(actorUserId, request.TargetUserId);
			return CreatedAtAction(nameof(CreateRequest), new { id = receipt.Id }, receipt);
		}
		catch (ArgumentException ex)
		{
			return BadRequest(new { message = ex.Message });
		}
		catch (KeyNotFoundException ex)
		{
			return NotFound(new { message = ex.Message });
		}
		catch (InvalidOperationException ex)
		{
			return Conflict(new { message = ex.Message });
		}
	}

	private bool TryGetLocalUserId(out int userId)
	{
		return int.TryParse(HttpContext?.User.FindFirstValue(ClaimTypes.Name), out userId);
	}
}
