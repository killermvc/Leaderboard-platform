using Leaderboard.Models;

namespace Leaderboard.Repositories;

public interface IFriendshipRepository
{
	Task<User?> GetActiveUserAsync(int userId);
	Task<FriendRequest?> GetPendingRequestAsync(int senderUserId, int recipientUserId);
	Task<Friendship?> GetFriendshipAsync(int firstUserId, int secondUserId);
	Task<UserBlock?> GetBlockAsync(int firstUserId, int secondUserId);
	Task<FriendRequest> CreateRequestAsync(int senderUserId, int recipientUserId);
	Task<FriendRequest?> GetRequestByIdAsync(int requestId);
	Task AcceptRequestAsync(FriendRequest request);
	Task DeleteRequestAsync(FriendRequest request);
	Task CreateBlockAsync(int blockerUserId, int blockedUserId);
	Task DeleteBlockAsync(UserBlock block);
	Task DeletePairFriendStateAsync(int firstUserId, int secondUserId);
	Task DeletePendingConversationsAsync(int firstUserId, int secondUserId);
	Task<List<FriendRequest>> GetIncomingRequestsAsync(int userId);
	Task<List<FriendRequest>> GetSentRequestsAsync(int userId);
	Task<List<Friendship>> GetAcceptedFriendshipsAsync(int userId);
	Task RemoveFriendshipAsync(int firstUserId, int secondUserId);
}
