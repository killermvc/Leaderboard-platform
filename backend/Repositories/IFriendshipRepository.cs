using Leaderboard.Models;

namespace Leaderboard.Repositories;

public interface IFriendshipRepository
{
	Task<User?> GetActiveUserAsync(int userId);
	Task<FriendRequest?> GetPendingRequestAsync(int senderUserId, int recipientUserId);
	Task<Friendship?> GetFriendshipAsync(int firstUserId, int secondUserId);
	Task<UserBlock?> GetBlockAsync(int firstUserId, int secondUserId);
	Task<FriendRequest> CreateRequestAsync(int senderUserId, int recipientUserId);
}
