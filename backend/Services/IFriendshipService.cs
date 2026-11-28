using Leaderboard.Dtos;

namespace Leaderboard.Services;

public interface IFriendshipService
{
	Task<FriendRequestReceiptDto> CreateRequestAsync(int actorUserId, int targetUserId);
}
