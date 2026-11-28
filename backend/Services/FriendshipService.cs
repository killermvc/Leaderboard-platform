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

		if (await _repository.GetBlockAsync(actorUserId, targetUserId) is not null)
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
}
