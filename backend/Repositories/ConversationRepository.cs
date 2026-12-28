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
        await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction =
            await _context.Database.BeginTransactionAsync();

        if (_context.Database.IsRelational())
        {
            await _context.Database.ExecuteSqlAsync(
                $"SELECT Id FROM UserBlocks WHERE (BlockerUserId={conversation.ParticipantLowId} AND BlockedUserId={conversation.ParticipantHighId}) OR (BlockerUserId={conversation.ParticipantHighId} AND BlockedUserId={conversation.ParticipantLowId}) FOR UPDATE");
        }

        if (await _context.UserBlocks.AnyAsync(block =>
                (block.BlockerUserId == conversation.ParticipantLowId &&
                 block.BlockedUserId == conversation.ParticipantHighId) ||
                (block.BlockerUserId == conversation.ParticipantHighId &&
                 block.BlockedUserId == conversation.ParticipantLowId)))
        {
            await transaction.RollbackAsync();
            throw new InvalidOperationException("Messaging is unavailable for this player pair.");
        }

        Conversation? pending = await _context.Conversations
            .Where(candidate =>
                candidate.ParticipantLowId == conversation.ParticipantLowId &&
                candidate.ParticipantHighId == conversation.ParticipantHighId &&
                candidate.Status == ConversationStatus.Pending)
            .FirstOrDefaultAsync();
        if (pending is not null)
        {
            await transaction.RollbackAsync();
            throw new PendingConversationConflictException(
                "A pending message request already exists between these players.");
        }

        Conversation? accepted = await _context.Conversations
            .Where(candidate =>
                candidate.ParticipantLowId == conversation.ParticipantLowId &&
                candidate.ParticipantHighId == conversation.ParticipantHighId &&
                candidate.Status == ConversationStatus.Accepted)
            .FirstOrDefaultAsync();
        if (accepted is not null)
        {
            await transaction.RollbackAsync();
            throw new InvalidOperationException(
                "An accepted conversation already exists between these players.");
        }

        try
        {
            _context.Conversations.Add(conversation);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            return conversation;
        }
        catch (DbUpdateException exception) when (IsPendingPairUniqueCollision(exception))
        {
            await transaction.RollbackAsync();
            throw new PendingConversationConflictException(
                "A pending message request already exists between these players.");
        }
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
        await LockConversationRowAsync(conversation.Id);

        Conversation? current = await _context.Conversations
            .FirstOrDefaultAsync(candidate => candidate.Id == conversation.Id);
        if (current is null || current.Status != ConversationStatus.Pending)
        {
            await transaction.RollbackAsync();
            throw new InvalidOperationException("Only a pending message request can be accepted.");
        }
        if (await IsPairBlockedAsync(current.ParticipantLowId, current.ParticipantHighId))
        {
            await transaction.RollbackAsync();
            throw new InvalidOperationException("Messaging is currently unavailable.");
        }

        int updated;
        if (_context.Database.IsRelational())
        {
            updated = await _context.Conversations
                .Where(candidate => candidate.Id == conversation.Id &&
                                   candidate.Status == ConversationStatus.Pending)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(candidate => candidate.Status, ConversationStatus.Accepted)
                    .SetProperty(candidate => candidate.PendingPairKey, (string?)null)
                    .SetProperty(candidate => candidate.AcceptedAt, (DateTime?)now)
                    .SetProperty(candidate => candidate.LastMessageAt, (DateTime?)now));
        }
        else
        {
            current.Status = ConversationStatus.Accepted;
            current.PendingPairKey = null;
            current.AcceptedAt = now;
            current.LastMessageAt = now;
            updated = 1;
        }
        if (updated != 1)
        {
            await transaction.RollbackAsync();
            throw new InvalidOperationException("Only a pending message request can be accepted.");
        }

        _context.ConversationMessages.Add(new ConversationMessage
        {
            ConversationId = conversation.Id,
            SenderId = current.RequesterId,
            Content = current.OpeningMessage,
            CreatedAt = now
        });
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        conversation.Status = ConversationStatus.Accepted;
        conversation.PendingPairKey = null;
        conversation.AcceptedAt = now;
        conversation.LastMessageAt = now;
        return conversation;
    }

    public async Task<Conversation> DeclineAsync(Conversation conversation)
    {
        DateTime now = DateTime.UtcNow;
        await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction =
            await _context.Database.BeginTransactionAsync();
        await LockConversationRowAsync(conversation.Id);

        int updated;
        if (_context.Database.IsRelational())
        {
            updated = await _context.Conversations
                .Where(candidate => candidate.Id == conversation.Id &&
                                   candidate.Status == ConversationStatus.Pending)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(candidate => candidate.Status, ConversationStatus.Declined)
                    .SetProperty(candidate => candidate.PendingPairKey, (string?)null)
                    .SetProperty(candidate => candidate.DeclinedAt, (DateTime?)now));
        }
        else
        {
            Conversation? current = await _context.Conversations
                .FirstOrDefaultAsync(candidate => candidate.Id == conversation.Id &&
                                                 candidate.Status == ConversationStatus.Pending);
            if (current is null)
            {
                updated = 0;
            }
            else
            {
                current.Status = ConversationStatus.Declined;
                current.PendingPairKey = null;
                current.DeclinedAt = now;
                updated = 1;
            }
        }
        if (updated != 1)
        {
            await transaction.RollbackAsync();
            throw new InvalidOperationException("Only a pending message request can be declined.");
        }
        if (!_context.Database.IsRelational())
        {
            await _context.SaveChangesAsync();
        }
        await transaction.CommitAsync();
        conversation.Status = ConversationStatus.Declined;
        conversation.PendingPairKey = null;
        conversation.DeclinedAt = now;
        return conversation;
    }

    public async Task<Conversation> CloseAsync(Conversation conversation)
    {
        DateTime now = DateTime.UtcNow;
        await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction =
            await _context.Database.BeginTransactionAsync();
        await LockConversationRowAsync(conversation.Id);

        int updated;
        if (_context.Database.IsRelational())
        {
            updated = await _context.Conversations
                .Where(candidate => candidate.Id == conversation.Id &&
                                   candidate.Status == ConversationStatus.Accepted)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(candidate => candidate.Status, ConversationStatus.Closed)
                    .SetProperty(candidate => candidate.PendingPairKey, (string?)null)
                    .SetProperty(candidate => candidate.ClosedAt, (DateTime?)now)
                    .SetProperty(candidate => candidate.ClosedByUserId, conversation.ClosedByUserId));
        }
        else
        {
            Conversation? current = await _context.Conversations
                .FirstOrDefaultAsync(candidate => candidate.Id == conversation.Id &&
                                                 candidate.Status == ConversationStatus.Accepted);
            if (current is null)
            {
                updated = 0;
            }
            else
            {
                current.Status = ConversationStatus.Closed;
                current.PendingPairKey = null;
                current.ClosedAt = now;
                current.ClosedByUserId = conversation.ClosedByUserId;
                updated = 1;
            }
        }
        if (updated != 1)
        {
            await transaction.RollbackAsync();
            throw new InvalidOperationException("Only an accepted conversation can be closed.");
        }
        if (!_context.Database.IsRelational())
        {
            await _context.SaveChangesAsync();
        }
        await transaction.CommitAsync();
        conversation.Status = ConversationStatus.Closed;
        conversation.PendingPairKey = null;
        conversation.ClosedAt = now;
        return conversation;
    }

    public async Task DeleteAsync(Conversation conversation)
    {
        _context.Conversations.Remove(conversation);
        await _context.SaveChangesAsync();
    }

    public async Task<ConversationMessage> AddMessageAsync(ConversationMessage message)
    {
        await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction =
            await _context.Database.BeginTransactionAsync();
        await LockConversationRowAsync(message.ConversationId);

        Conversation? conversation = await _context.Conversations
            .FirstOrDefaultAsync(candidate => candidate.Id == message.ConversationId);
        if (conversation is null || conversation.Status != ConversationStatus.Accepted)
        {
            await transaction.RollbackAsync();
            throw new InvalidOperationException("Messages can only be sent in an accepted conversation.");
        }
        if (await IsPairBlockedAsync(conversation.ParticipantLowId, conversation.ParticipantHighId))
        {
            await transaction.RollbackAsync();
            throw new InvalidOperationException("Messaging is currently paused.");
        }

        message.CreatedAt = message.CreatedAt == default ? DateTime.UtcNow : message.CreatedAt;
        _context.ConversationMessages.Add(message);
        conversation.LastMessageAt = message.CreatedAt;
        _context.Conversations.Update(conversation);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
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

    private async Task LockConversationRowAsync(int conversationId)
    {
        if (!_context.Database.IsRelational())
        {
            return;
        }
        await _context.Database.ExecuteSqlAsync(
            $"SELECT Id FROM Conversations WHERE Id={conversationId} FOR UPDATE");
    }

    private Task<bool> IsPairBlockedAsync(int firstUserId, int secondUserId)
    {
        return _context.UserBlocks.AnyAsync(block =>
            (block.BlockerUserId == firstUserId && block.BlockedUserId == secondUserId) ||
            (block.BlockerUserId == secondUserId && block.BlockedUserId == firstUserId));
    }

    private static bool IsPendingPairUniqueCollision(DbUpdateException exception)
    {
        return exception.InnerException is not null &&
               exception.ToString().Contains(
                   "IX_Conversations_PendingPairKey",
                   StringComparison.OrdinalIgnoreCase);
    }
}

public sealed class PendingConversationConflictException : InvalidOperationException
{
    public PendingConversationConflictException(string message)
        : base(message)
    {
    }
}
