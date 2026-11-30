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
	Task<bool> IsBlockedEitherDirectionAsync(int firstUserId, int secondUserId);
	Task<List<FriendshipCardDto>> GetIncomingAsync(int actorUserId);
	Task<List<FriendshipCardDto>> GetSentAsync(int actorUserId);
	Task<List<FriendshipCardDto>> GetFriendsAsync(int actorUserId);
	Task RemoveFriendAsync(int actorUserId, int targetUserId);
}
