using Leaderboard.Models;
using Microsoft.EntityFrameworkCore;

namespace Leaderboard.Repositories;

public class ConversationRepository(AppDbContext context) : IConversationRepository
{
    private readonly AppDbContext _context = context;

    public Task<Conversation?> GetByIdAsync(int conversationId)
    {
        return _context.Conversations
            .Include(conversation => conversation.ParticipantLow)
            .Include(conversation => conversation.ParticipantHigh)
            .FirstOrDefaultAsync(conversation => conversation.Id == conversationId);
    }

    public Task<Conversation?> GetLatestForPairAsync(int firstUserId, int secondUserId)
    {
        int low = Math.Min(firstUserId, secondUserId);
        int high = Math.Max(firstUserId, secondUserId);
        return _context.Conversations
            .Include(conversation => conversation.ParticipantLow)
            .Include(conversation => conversation.ParticipantHigh)
            .Where(conversation =>
                conversation.ParticipantLowId == low &&
                conversation.ParticipantHighId == high)
            .OrderByDescending(conversation => conversation.CreatedAt)
            .ThenByDescending(conversation => conversation.Id)
            .FirstOrDefaultAsync();
    }

    public Task<Conversation?> GetPendingForPairAsync(int firstUserId, int secondUserId)
    {
        int low = Math.Min(firstUserId, secondUserId);
        int high = Math.Max(firstUserId, secondUserId);
        return _context.Conversations
            .Include(conversation => conversation.ParticipantLow)
            .Include(conversation => conversation.ParticipantHigh)
            .Where(conversation =>
                conversation.ParticipantLowId == low &&
                conversation.ParticipantHighId == high &&
                conversation.Status == ConversationStatus.Pending)
            .OrderByDescending(conversation => conversation.CreatedAt)
            .FirstOrDefaultAsync();
    }

    public Task<List<Conversation>> GetPendingForUserAsync(int userId)
    {
        return _context.Conversations
            .Include(conversation => conversation.ParticipantLow)
            .Include(conversation => conversation.ParticipantHigh)
            .Where(conversation =>
                conversation.Status == ConversationStatus.Pending &&
                (conversation.ParticipantLowId == userId || conversation.ParticipantHighId == userId))
            .OrderByDescending(conversation => conversation.CreatedAt)
            .ToListAsync();
    }

    public Task<List<Conversation>> GetDeclinedForUserAsync(int userId)
    {
        return _context.Conversations
            .Include(conversation => conversation.ParticipantLow)
            .Include(conversation => conversation.ParticipantHigh)
            .Where(conversation =>
                conversation.Status == ConversationStatus.Declined &&
                (conversation.ParticipantLowId == userId || conversation.ParticipantHighId == userId))
            .OrderByDescending(conversation => conversation.DeclinedAt ?? conversation.CreatedAt)
            .ThenByDescending(conversation => conversation.Id)
            .ToListAsync();
    }

    public Task<List<Conversation>> GetAcceptedForUserAsync(int userId)
    {
        return _context.Conversations
            .Include(conversation => conversation.ParticipantLow)
            .Include(conversation => conversation.ParticipantHigh)
            .Where(conversation =>
                (conversation.Status == ConversationStatus.Accepted ||
                 conversation.Status == ConversationStatus.Closed) &&
                (conversation.ParticipantLowId == userId || conversation.ParticipantHighId == userId))
            .OrderByDescending(conversation => conversation.LastMessageAt ?? conversation.CreatedAt)
            .ThenByDescending(conversation => conversation.Id)
            .ToListAsync();
    }

    public async Task<Conversation> CreateAsync(Conversation conversation)
    {
        _context.Conversations.Add(conversation);
        await _context.SaveChangesAsync();
        return conversation;
    }

    public async Task<Conversation> UpdateAsync(Conversation conversation)
    {
        _context.Conversations.Update(conversation);
        await _context.SaveChangesAsync();
        return conversation;
    }

    public async Task<Conversation> AcceptAsync(Conversation conversation)
    {
        DateTime now = DateTime.UtcNow;
        await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction =
            await _context.Database.BeginTransactionAsync();
        conversation.Status = ConversationStatus.Accepted;
        conversation.PendingPairKey = null;
        conversation.AcceptedAt = now;
        conversation.LastMessageAt = now;
        _context.Conversations.Update(conversation);
        _context.ConversationMessages.Add(new ConversationMessage
        {
            ConversationId = conversation.Id,
            SenderId = conversation.RequesterId,
            Content = conversation.OpeningMessage,
            CreatedAt = now
        });
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return conversation;
    }

    public async Task<Conversation> DeclineAsync(Conversation conversation)
    {
        conversation.Status = ConversationStatus.Declined;
        conversation.PendingPairKey = null;
        conversation.DeclinedAt = DateTime.UtcNow;
        _context.Conversations.Update(conversation);
        await _context.SaveChangesAsync();
        return conversation;
    }

    public async Task<Conversation> CloseAsync(Conversation conversation)
    {
        conversation.Status = ConversationStatus.Closed;
        conversation.PendingPairKey = null;
        conversation.ClosedAt = DateTime.UtcNow;
        conversation.ClosedByUserId = conversation.ClosedByUserId;
        _context.Conversations.Update(conversation);
        await _context.SaveChangesAsync();
        return conversation;
    }

    public async Task DeleteAsync(Conversation conversation)
    {
        _context.Conversations.Remove(conversation);
        await _context.SaveChangesAsync();
    }

    public async Task<ConversationMessage> AddMessageAsync(ConversationMessage message)
    {
        _context.ConversationMessages.Add(message);
        await _context.SaveChangesAsync();
        return message;
    }

    public async Task<List<ConversationMessage>> GetMessagesAsync(
        int conversationId,
        DateTime? beforeCreatedAt,
        int? beforeId,
        int limit)
    {
        int pageSize = Math.Clamp(limit, 1, 100);
        IQueryable<ConversationMessage> query = _context.ConversationMessages
            .Where(message => message.ConversationId == conversationId);

        if (beforeCreatedAt.HasValue)
        {
            DateTime cursorTime = beforeCreatedAt.Value;
            int cursorId = beforeId ?? int.MaxValue;
            query = query.Where(message =>
                message.CreatedAt < cursorTime ||
                (message.CreatedAt == cursorTime && message.Id < cursorId));
        }

        List<ConversationMessage> page = await query
            .OrderByDescending(message => message.CreatedAt)
            .ThenByDescending(message => message.Id)
            .Take(pageSize)
            .ToListAsync();

        page.Reverse();
        return page;
    }

    public async Task DeletePendingForPairAsync(int firstUserId, int secondUserId)
    {
        int low = Math.Min(firstUserId, secondUserId);
        int high = Math.Max(firstUserId, secondUserId);
        List<Conversation> pending = await _context.Conversations
            .Where(conversation =>
                conversation.ParticipantLowId == low &&
                conversation.ParticipantHighId == high &&
                conversation.Status == ConversationStatus.Pending)
            .ToListAsync();
        if (pending.Count == 0)
        {
            return;
        }
        _context.Conversations.RemoveRange(pending);
        await _context.SaveChangesAsync();
    }
}
