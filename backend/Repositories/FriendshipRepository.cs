using Leaderboard.Models;
using Microsoft.EntityFrameworkCore;

namespace Leaderboard.Repositories;

public class FriendshipRepository(AppDbContext context) : IFriendshipRepository
{
	private readonly AppDbContext _context = context;

	public Task<User?> GetActiveUserAsync(int userId)
	{
		return _context.Users.FirstOrDefaultAsync(user => user.Id == userId && user.IsActive);
	}

	public Task<FriendRequest?> GetPendingRequestAsync(int senderUserId, int recipientUserId)
	{
		return _context.FriendRequests
			.FirstOrDefaultAsync(request =>
				request.SenderUserId == senderUserId &&
				request.RecipientUserId == recipientUserId);
	}

	public Task<Friendship?> GetFriendshipAsync(int firstUserId, int secondUserId)
	{
		int lower = Math.Min(firstUserId, secondUserId);
		int upper = Math.Max(firstUserId, secondUserId);
		return _context.Friendships
			.FirstOrDefaultAsync(friendship =>
				friendship.UserId1 == lower &&
				friendship.UserId2 == upper);
	}

	public Task<UserBlock?> GetBlockAsync(int firstUserId, int secondUserId)
	{
		return _context.UserBlocks
			.FirstOrDefaultAsync(block =>
				(block.BlockerUserId == firstUserId && block.BlockedUserId == secondUserId) ||
				(block.BlockerUserId == secondUserId && block.BlockedUserId == firstUserId));
	}

	public async Task<FriendRequest> CreateRequestAsync(int senderUserId, int recipientUserId)
	{
		var request = new FriendRequest
		{
			SenderUserId = senderUserId,
			RecipientUserId = recipientUserId,
			SentAt = DateTime.UtcNow
		};
		_context.FriendRequests.Add(request);
		await _context.SaveChangesAsync();
		return request;
	}
}
