using Leaderboard.Models;

namespace Leaderboard.Repositories;

/// <summary>
/// Persistence operations for one-to-one conversations and their messages.
/// </summary>
public interface IConversationRepository
{
    Task<Conversation?> GetByIdAsync(int conversationId);

    /// <summary>Returns the most recent conversation for an unordered participant pair.</summary>
    Task<Conversation?> GetLatestForPairAsync(int firstUserId, int secondUserId);

    /// <summary>Returns the pending conversation for an unordered participant pair, if any.</summary>
    Task<Conversation?> GetPendingForPairAsync(int firstUserId, int secondUserId);

    Task<List<Conversation>> GetPendingForUserAsync(int userId);

    Task<List<Conversation>> GetDeclinedForUserAsync(int userId);

    Task<List<Conversation>> GetAcceptedForUserAsync(int userId);

    Task<Conversation> CreateAsync(Conversation conversation);

    Task<Conversation> UpdateAsync(Conversation conversation);

    Task<Conversation> AcceptAsync(Conversation conversation);

    Task<Conversation> DeclineAsync(Conversation conversation);

    Task<Conversation> CloseAsync(Conversation conversation);

    Task DeleteAsync(Conversation conversation);

    Task<ConversationMessage> AddMessageAsync(ConversationMessage message);

    /// <summary>
    /// Returns up to <paramref name="limit"/> messages older than the cursor in ascending
    /// chronological order. A null cursor returns the most recent page.
    /// </summary>
    Task<List<ConversationMessage>> GetMessagesAsync(
        int conversationId,
        DateTime? beforeCreatedAt,
        int? beforeId,
        int limit);

    /// <summary>Deletes all pending conversations for an unordered participant pair.</summary>
    Task DeletePendingForPairAsync(int firstUserId, int secondUserId);
}
