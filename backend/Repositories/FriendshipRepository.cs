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

	public Task<FriendRequest?> GetRequestByIdAsync(int requestId)
	{
		return _context.FriendRequests.FirstOrDefaultAsync(request => request.Id == requestId);
	}

	public async Task AcceptRequestAsync(FriendRequest request)
	{
		int lower = Math.Min(request.SenderUserId, request.RecipientUserId);
		int upper = Math.Max(request.SenderUserId, request.RecipientUserId);
		_context.Friendships.Add(new Friendship
		{
			UserId1 = lower,
			UserId2 = upper,
			AcceptedAt = DateTime.UtcNow
		});
		_context.FriendRequests.Remove(request);
		await _context.SaveChangesAsync();
	}

	public async Task DeleteRequestAsync(FriendRequest request)
	{
		_context.FriendRequests.Remove(request);
		await _context.SaveChangesAsync();
	}

	public async Task CreateBlockAsync(int blockerUserId, int blockedUserId)
	{
		await using var transaction = await _context.Database.BeginTransactionAsync();
		if (_context.Database.IsRelational())
		{
			int lower = Math.Min(blockerUserId, blockedUserId);
			int upper = Math.Max(blockerUserId, blockedUserId);
			await _context.Database.ExecuteSqlAsync(
				$"SELECT Id FROM UserBlocks WHERE (BlockerUserId={lower} AND BlockedUserId={upper}) OR (BlockerUserId={upper} AND BlockedUserId={lower}) FOR UPDATE");
			await _context.Database.ExecuteSqlAsync(
				$"SELECT Id FROM Conversations WHERE ParticipantLowId={lower} AND ParticipantHighId={upper} FOR UPDATE");
		}
		_context.UserBlocks.Add(new UserBlock
		{
			BlockerUserId = blockerUserId,
			BlockedUserId = blockedUserId,
			CreatedAt = DateTime.UtcNow
		});
		await DeletePairFriendStateAsync(blockerUserId, blockedUserId);
		await DeletePendingConversationsAsync(blockerUserId, blockedUserId);
		await _context.SaveChangesAsync();
		await transaction.CommitAsync();
	}

	public async Task DeleteBlockAsync(UserBlock block)
	{
		_context.UserBlocks.Remove(block);
		await _context.SaveChangesAsync();
	}

	public async Task DeletePairFriendStateAsync(int firstUserId, int secondUserId)
	{
		var requests = await _context.FriendRequests
			.Where(request =>
				(request.SenderUserId == firstUserId && request.RecipientUserId == secondUserId) ||
				(request.SenderUserId == secondUserId && request.RecipientUserId == firstUserId))
			.ToListAsync();
		_context.FriendRequests.RemoveRange(requests);

		var friendships = await _context.Friendships
			.Where(friendship =>
				(friendship.UserId1 == firstUserId && friendship.UserId2 == secondUserId) ||
				(friendship.UserId1 == secondUserId && friendship.UserId2 == firstUserId))
			.ToListAsync();
		_context.Friendships.RemoveRange(friendships);

	}

	public async Task DeletePendingConversationsAsync(int firstUserId, int secondUserId)
	{
		int lower = Math.Min(firstUserId, secondUserId);
		int upper = Math.Max(firstUserId, secondUserId);
		List<Conversation> pendingConversations = await _context.Conversations
			.Where(conversation =>
				conversation.ParticipantLowId == lower &&
				conversation.ParticipantHighId == upper &&
				conversation.Status == ConversationStatus.Pending)
			.ToListAsync();
		_context.Conversations.RemoveRange(pendingConversations);
	}

	public Task<List<FriendRequest>> GetIncomingRequestsAsync(int userId)
	{
		return _context.FriendRequests
			.Include(request => request.SenderUser)
			.Where(request => request.RecipientUserId == userId)
			.OrderByDescending(request => request.SentAt)
			.ToListAsync();
	}

	public Task<List<FriendRequest>> GetSentRequestsAsync(int userId)
	{
		return _context.FriendRequests
			.Include(request => request.RecipientUser)
			.Where(request => request.SenderUserId == userId)
			.OrderByDescending(request => request.SentAt)
			.ToListAsync();
	}

	public Task<List<Friendship>> GetAcceptedFriendshipsAsync(int userId)
	{
		return _context.Friendships
			.Include(friendship => friendship.User1)
			.Include(friendship => friendship.User2)
			.Where(friendship => friendship.UserId1 == userId || friendship.UserId2 == userId)
			.OrderByDescending(friendship => friendship.AcceptedAt)
			.ToListAsync();
	}

	public async Task RemoveFriendshipAsync(int firstUserId, int secondUserId)
	{
		await DeletePairFriendStateAsync(firstUserId, secondUserId);
		await _context.SaveChangesAsync();
	}
}
