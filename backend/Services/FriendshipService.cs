using Leaderboard.Dtos;
using Leaderboard.Models;
using Leaderboard.Repositories;

namespace Leaderboard.Services;

public class FriendshipService(IFriendshipRepository repository) : IFriendshipService
{
	private readonly IFriendshipRepository _repository = repository;

	public async Task<FriendRequestReceiptDto> CreateRequestAsync(int actorUserId, int targetUserId)
	{
		if (actorUserId == targetUserId)
		{
			throw new ArgumentException("A player cannot send a friend request to themselves.");
		}

		User? actor = await _repository.GetActiveUserAsync(actorUserId);
		if (actor is null)
		{
			throw new InvalidOperationException("The authenticated local user is not active.");
		}

		User? target = await _repository.GetActiveUserAsync(targetUserId);
		if (target is null)
		{
			throw new KeyNotFoundException("The target player was not found or is inactive.");
		}

		if (await IsBlockedEitherDirectionAsync(actorUserId, targetUserId))
		{
			throw new InvalidOperationException("Friend requests are blocked for this player pair.");
		}

		if (await _repository.GetFriendshipAsync(actorUserId, targetUserId) is not null)
		{
			throw new InvalidOperationException("The players are already friends.");
		}

		if (await _repository.GetPendingRequestAsync(actorUserId, targetUserId) is not null ||
			await _repository.GetPendingRequestAsync(targetUserId, actorUserId) is not null)
		{
			throw new InvalidOperationException("A pending friend request already exists between these players.");
		}

		FriendRequest request = await _repository.CreateRequestAsync(actorUserId, targetUserId);
		return new FriendRequestReceiptDto
		{
			Id = request.Id,
			SenderUserId = request.SenderUserId,
			RecipientUserId = request.RecipientUserId,
			Status = "Pending",
			SentAt = request.SentAt
		};
	}

	private async Task<FriendRequest> GetOwnedRequestAsync(int actorUserId, int requestId)
	{
		FriendRequest? request = await _repository.GetRequestByIdAsync(requestId);
		if (request is null)
		{
			throw new KeyNotFoundException("The friend request was not found.");
		}
		return request;
	}

	public async Task<FriendRequestReceiptDto> AcceptRequestAsync(int actorUserId, int requestId)
	{
		FriendRequest request = await GetOwnedRequestAsync(actorUserId, requestId);
		if (request.RecipientUserId != actorUserId)
		{
			throw new UnauthorizedAccessException("Only the recipient can accept a friend request.");
		}
		await _repository.AcceptRequestAsync(request);
		return ToReceipt(request);
	}

	public async Task<FriendRequestReceiptDto> DeclineRequestAsync(int actorUserId, int requestId)
	{
		FriendRequest request = await GetOwnedRequestAsync(actorUserId, requestId);
		if (request.RecipientUserId != actorUserId)
		{
			throw new UnauthorizedAccessException("Only the recipient can decline a friend request.");
		}
		await _repository.DeleteRequestAsync(request);
		return ToReceipt(request);
	}

	public async Task<FriendRequestReceiptDto> CancelRequestAsync(int actorUserId, int requestId)
	{
		FriendRequest request = await GetOwnedRequestAsync(actorUserId, requestId);
		if (request.SenderUserId != actorUserId)
		{
			throw new UnauthorizedAccessException("Only the sender can cancel a friend request.");
		}
		await _repository.DeleteRequestAsync(request);
		return ToReceipt(request);
	}

	private static FriendRequestReceiptDto ToReceipt(FriendRequest request)
	{
		return new FriendRequestReceiptDto
		{
			Id = request.Id,
			SenderUserId = request.SenderUserId,
			RecipientUserId = request.RecipientUserId,
			Status = "Pending",
			SentAt = request.SentAt
		};
	}

	public async Task BlockAsync(int actorUserId, int targetUserId)
	{
		if (actorUserId == targetUserId)
		{
			throw new ArgumentException("A player cannot block themselves.");
		}

		User? actor = await _repository.GetActiveUserAsync(actorUserId);
		if (actor is null)
		{
			throw new InvalidOperationException("The authenticated local user is not active.");
		}

		if (await _repository.GetActiveUserAsync(targetUserId) is null)
		{
			throw new KeyNotFoundException("The target player was not found or is inactive.");
		}

		if (await IsBlockedEitherDirectionAsync(actorUserId, targetUserId))
		{
			throw new InvalidOperationException("This player is already blocked.");
		}

		// CreateBlockAsync persists the block and, in the same SaveChanges transaction,
		// removes the accepted friendship and pending requests in both directions (D-09/D-10).
		await _repository.CreateBlockAsync(actorUserId, targetUserId);
	}

	public async Task UnblockAsync(int actorUserId, int targetUserId)
	{
		UserBlock? block = await _repository.GetBlockAsync(actorUserId, targetUserId);
		if (block is null)
		{
			throw new KeyNotFoundException("No block exists for this player pair.");
		}
		if (block.BlockerUserId != actorUserId)
		{
			throw new UnauthorizedAccessException("Only the player who created the block can unblock it.");
		}

		// Remove only the block row. Deleted requests/friendship are NOT restored (D-12).
		await _repository.DeleteBlockAsync(block);
	}

	/// <summary>
	/// Contact-eligibility contract for Phase 3: a message-request service MUST call this
	/// before creating any request, because a block in either direction blocks contact.
	/// When Phase 3 introduces message-request persistence, block cleanup must also delete
	/// pending message-request rows for the pair in both directions (D-10).
	/// </summary>
	public async Task<bool> IsBlockedEitherDirectionAsync(int firstUserId, int secondUserId)
	{
		return await _repository.GetBlockAsync(firstUserId, secondUserId) is not null;
	}

	public async Task<List<FriendshipCardDto>> GetIncomingAsync(int actorUserId)
	{
		var requests = await _repository.GetIncomingRequestsAsync(actorUserId);
		return requests.Select(request => new FriendshipCardDto
		{
			Id = request.Id,
			UserId = request.SenderUserId,
			Username = request.SenderUser.ClerkUserId,
			ProfileImageUrl = request.SenderUser.ProfileImageUrl,
			ActivityAt = request.SentAt,
			State = "Incoming"
		}).ToList();
	}

	public async Task<List<FriendshipCardDto>> GetSentAsync(int actorUserId)
	{
		var requests = await _repository.GetSentRequestsAsync(actorUserId);
		return requests.Select(request => new FriendshipCardDto
		{
			Id = request.Id,
			UserId = request.RecipientUserId,
			Username = request.RecipientUser.ClerkUserId,
			ProfileImageUrl = request.RecipientUser.ProfileImageUrl,
			ActivityAt = request.SentAt,
			State = "Sent"
		}).ToList();
	}

	public async Task<List<FriendshipCardDto>> GetFriendsAsync(int actorUserId)
	{
		var friendships = await _repository.GetAcceptedFriendshipsAsync(actorUserId);
		return friendships.Select(friendship =>
		{
			bool actorIsFirst = friendship.UserId1 == actorUserId;
			User other = actorIsFirst ? friendship.User2 : friendship.User1;
			int otherId = actorIsFirst ? friendship.UserId2 : friendship.UserId1;
			return new FriendshipCardDto
			{
				Id = friendship.Id,
				UserId = otherId,
				Username = other.ClerkUserId,
				ProfileImageUrl = other.ProfileImageUrl,
				ActivityAt = friendship.AcceptedAt,
				State = "Friends"
			};
		}).ToList();
	}

	public async Task RemoveFriendAsync(int actorUserId, int targetUserId)
	{
		if (actorUserId == targetUserId)
		{
			throw new ArgumentException("A player cannot remove themselves.");
		}
		Friendship? friendship = await _repository.GetFriendshipAsync(actorUserId, targetUserId);
		if (friendship is null)
		{
			throw new KeyNotFoundException("An accepted friendship was not found.");
		}
		await _repository.RemoveFriendshipAsync(actorUserId, targetUserId);
	}
}
