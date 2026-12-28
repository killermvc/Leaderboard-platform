using Leaderboard.Dtos;

namespace Leaderboard.Services;

/// <summary>
/// Participant-scoped messaging operations. Every method derives the actor from the
/// authenticated local user and returns generic not-found for non-participants.
/// </summary>
public interface IMessageService
{
    Task<ConversationDto> CreateRequestAsync(int actorUserId, int targetUserId, string? openingMessage);
    Task<ConversationDto> AcceptAsync(int actorUserId, int conversationId);
    Task<ConversationDto> DeclineAsync(int actorUserId, int conversationId);
    Task<ConversationDto> CloseAsync(int actorUserId, int conversationId);
    Task<MessageDto> SendMessageAsync(int actorUserId, int conversationId, string? content);
    Task<List<ConversationDto>> GetPendingAsync(int actorUserId);
    Task<List<ConversationDto>> GetDeclinedAsync(int actorUserId);
    Task<List<ConversationDto>> GetConversationsAsync(int actorUserId);
    Task<MessagePageDto> GetMessagesAsync(
        int actorUserId,
        int conversationId,
        string? before,
        int limit);
}
