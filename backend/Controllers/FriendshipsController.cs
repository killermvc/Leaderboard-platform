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

	[HttpPost("requests/{requestId:int}/accept")]
	[Authorize]
	public async Task<IActionResult> AcceptRequest(int requestId)
	{
		return await TransitionRequest(requestId, "accept");
	}

	[HttpPost("requests/{requestId:int}/decline")]
	[Authorize]
	public async Task<IActionResult> DeclineRequest(int requestId)
	{
		return await TransitionRequest(requestId, "decline");
	}

	[HttpPost("requests/{requestId:int}/cancel")]
	[Authorize]
	public async Task<IActionResult> CancelRequest(int requestId)
	{
		return await TransitionRequest(requestId, "cancel");
	}

	private async Task<IActionResult> TransitionRequest(int requestId, string action)
	{
		if (HttpContext?.User.GetApiKeyId().HasValue == true)
		{
			return Unauthorized(new { message = "API-key principals cannot manage friend requests." });
		}
		if (!TryGetLocalUserId(out int actorUserId))
		{
			return Unauthorized(new { message = "A valid platform user identity is required." });
		}

		try
		{
			FriendRequestReceiptDto receipt = action switch
			{
				"accept" => await _friendshipService.AcceptRequestAsync(actorUserId, requestId),
				"decline" => await _friendshipService.DeclineRequestAsync(actorUserId, requestId),
				"cancel" => await _friendshipService.CancelRequestAsync(actorUserId, requestId),
				_ => throw new InvalidOperationException("Unknown friend-request transition.")
			};
			return Ok(receipt);
		}
		catch (KeyNotFoundException ex)
		{
			return NotFound(new { message = ex.Message });
		}
		catch (UnauthorizedAccessException ex)
		{
			return Forbid();
		}
		catch (InvalidOperationException ex)
		{
			return Conflict(new { message = ex.Message });
		}
	}

	[HttpPost("blocks/{targetUserId:int}")]
	[Authorize]
	public async Task<IActionResult> Block(int targetUserId)
	{
		return await MutateBlock(targetUserId, true);
	}

	[HttpDelete("blocks/{targetUserId:int}")]
	[Authorize]
	public async Task<IActionResult> Unblock(int targetUserId)
	{
		return await MutateBlock(targetUserId, false);
	}

	private async Task<IActionResult> MutateBlock(int targetUserId, bool block)
	{
		if (HttpContext?.User.GetApiKeyId().HasValue == true)
		{
			return Unauthorized(new { message = "API-key principals cannot manage blocks." });
		}
		if (!TryGetLocalUserId(out int actorUserId))
		{
			return Unauthorized(new { message = "A valid platform user identity is required." });
		}
		try
		{
			if (block)
				await _friendshipService.BlockAsync(actorUserId, targetUserId);
			else
				await _friendshipService.UnblockAsync(actorUserId, targetUserId);
			return Ok(new { blocked = block });
		}
		catch (ArgumentException ex)
		{
			return BadRequest(new { message = ex.Message });
		}
		catch (KeyNotFoundException ex)
		{
			return NotFound(new { message = ex.Message });
		}
		catch (UnauthorizedAccessException)
		{
			return Forbid();
		}
		catch (InvalidOperationException ex)
		{
			return Conflict(new { message = ex.Message });
		}
	}

	[HttpGet("incoming")]
	[Authorize]
	public async Task<IActionResult> GetIncoming()
	{
		if (HttpContext?.User.GetApiKeyId().HasValue == true)
			return Unauthorized(new { message = "API-key principals cannot view friendships." });
		if (!TryGetLocalUserId(out int actorUserId))
			return Unauthorized(new { message = "A valid platform user identity is required." });
		List<FriendshipCardDto> cards = await _friendshipService.GetIncomingAsync(actorUserId);
		return Ok(cards);
	}

	[HttpGet("sent")]
	[Authorize]
	public async Task<IActionResult> GetSent()
	{
		if (HttpContext?.User.GetApiKeyId().HasValue == true)
			return Unauthorized(new { message = "API-key principals cannot view friendships." });
		if (!TryGetLocalUserId(out int actorUserId))
			return Unauthorized(new { message = "A valid platform user identity is required." });
		List<FriendshipCardDto> cards = await _friendshipService.GetSentAsync(actorUserId);
		return Ok(cards);
	}

	[HttpGet("accepted")]
	[Authorize]
	public async Task<IActionResult> GetFriends()
	{
		if (HttpContext?.User.GetApiKeyId().HasValue == true)
			return Unauthorized(new { message = "API-key principals cannot view friendships." });
		if (!TryGetLocalUserId(out int actorUserId))
			return Unauthorized(new { message = "A valid platform user identity is required." });
		List<FriendshipCardDto> cards = await _friendshipService.GetFriendsAsync(actorUserId);
		return Ok(cards);
	}

	[HttpGet]
	[Authorize]
	public async Task<IActionResult> GetByView([FromQuery] string? view)
	{
		if (HttpContext?.User.GetApiKeyId().HasValue == true)
			return Unauthorized(new { message = "API-key principals cannot view friendships." });
		if (!TryGetLocalUserId(out int actorUserId))
			return Unauthorized(new { message = "A valid platform user identity is required." });

		string normalized = (view ?? "friends").ToLowerInvariant();
		List<FriendshipCardDto> cards = normalized switch
		{
			"incoming" => await _friendshipService.GetIncomingAsync(actorUserId),
			"sent" => await _friendshipService.GetSentAsync(actorUserId),
			"friends" or "accepted" => await _friendshipService.GetFriendsAsync(actorUserId),
			_ => throw new ArgumentException("Unknown friendship view.")
		};
		return Ok(cards);
	}

	[HttpDelete("{targetUserId:int}")]
	[Authorize]
	public async Task<IActionResult> RemoveFriend(int targetUserId)
	{
		if (HttpContext?.User.GetApiKeyId().HasValue == true)
			return Unauthorized(new { message = "API-key principals cannot remove friendships." });
		if (!TryGetLocalUserId(out int actorUserId))
			return Unauthorized(new { message = "A valid platform user identity is required." });
		try
		{
			await _friendshipService.RemoveFriendAsync(actorUserId, targetUserId);
			return Ok(new { removed = true });
		}
		catch (ArgumentException ex)
		{
			return BadRequest(new { message = ex.Message });
		}
		catch (KeyNotFoundException ex)
		{
			return NotFound(new { message = ex.Message });
		}
	}

	private bool TryGetLocalUserId(out int userId)
	{
		return int.TryParse(HttpContext?.User.FindFirstValue(ClaimTypes.Name), out userId);
	}
}
