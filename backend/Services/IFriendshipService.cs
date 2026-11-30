using Leaderboard.Dtos;

namespace Leaderboard.Services;

public interface IFriendshipService
{
	Task<FriendRequestReceiptDto> CreateRequestAsync(int actorUserId, int targetUserId);
	Task<FriendRequestReceiptDto> AcceptRequestAsync(int actorUserId, int requestId);
	Task<FriendRequestReceiptDto> DeclineRequestAsync(int actorUserId, int requestId);
	Task<FriendRequestReceiptDto> CancelRequestAsync(int actorUserId, int requestId);
	Task BlockAsync(int actorUserId, int targetUserId);
	Task UnblockAsync(int actorUserId, int targetUserId);
	/// <summary>
	/// Returns true when either user has blocked the other. Phase 3 message-request creation
	/// MUST consult this contract before creating a request, and block cleanup must remove
	/// pending message-request rows when that persistence exists.
	/// </summary>
	Task<bool> IsBlockedEitherDirectionAsync(int firstUserId, int secondUserId);
	Task<List<FriendshipCardDto>> GetIncomingAsync(int actorUserId);
	Task<List<FriendshipCardDto>> GetSentAsync(int actorUserId);
	Task<List<FriendshipCardDto>> GetFriendsAsync(int actorUserId);
	Task RemoveFriendAsync(int actorUserId, int targetUserId);
}
