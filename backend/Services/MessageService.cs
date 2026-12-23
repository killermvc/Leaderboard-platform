using Leaderboard.Dtos;
using Leaderboard.Models;
using Leaderboard.Repositories;

namespace Leaderboard.Services;

public class MessageService(
    IConversationRepository conversationRepository,
    IUserRepository userRepository,
    IFriendshipService friendshipService) : IMessageService
{
    private const int MaxMessageLength = 2000;
    private const int DefaultPageSize = 50;

    private readonly IConversationRepository _conversationRepository = conversationRepository;
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IFriendshipService _friendshipService = friendshipService;

    public async Task<ConversationDto> CreateRequestAsync(
        int actorUserId,
        int targetUserId,
        string? openingMessage)
    {
        if (actorUserId == targetUserId)
        {
            throw new ArgumentException("A player cannot send a message request to themselves.");
        }

        string message = ValidateContent(openingMessage, "opening message");

        User? actor = await _userRepository.GetUserByIdAsync(actorUserId);
        if (actor is null || !actor.IsActive)
        {
            throw new InvalidOperationException("The authenticated local user is not active.");
        }

        User? target = await _userRepository.GetUserByIdAsync(targetUserId);
        if (target is null || !target.IsActive)
        {
            throw new KeyNotFoundException("The target player was not found or is inactive.");
        }

        if (await _friendshipService.IsBlockedEitherDirectionAsync(actorUserId, targetUserId))
        {
            throw new InvalidOperationException("Messaging is unavailable for this player pair.");
        }

        Conversation? pending =
            await _conversationRepository.GetPendingForPairAsync(actorUserId, targetUserId);
        if (pending is not null)
        {
            throw new InvalidOperationException(
                "A pending message request already exists between these players.");
        }
        Conversation? latest =
            await _conversationRepository.GetLatestForPairAsync(actorUserId, targetUserId);
        if (latest is { Status: ConversationStatus.Accepted })
        {
            throw new InvalidOperationException(
                "An accepted conversation already exists between these players.");
        }

        var conversation = new Conversation
        {
            ParticipantLowId = Math.Min(actorUserId, targetUserId),
            ParticipantHighId = Math.Max(actorUserId, targetUserId),
            ParticipantLow = actorUserId < targetUserId ? actor : target,
            ParticipantHigh = actorUserId < targetUserId ? target : actor,
            RequesterId = actorUserId,
            Status = ConversationStatus.Pending,
            OpeningMessage = message,
            PendingPairKey = $"{Math.Min(actorUserId, targetUserId)}:{Math.Max(actorUserId, targetUserId)}",
            CreatedAt = DateTime.UtcNow
        };
        await _conversationRepository.CreateAsync(conversation);

        return ToConversationDto(conversation, actorUserId, frozen: false);
    }

    public async Task<ConversationDto> AcceptAsync(int actorUserId, int conversationId)
    {
        Conversation conversation = await LoadParticipantConversationAsync(actorUserId, conversationId);

        if (conversation.RequesterId == actorUserId)
        {
            throw new UnauthorizedAccessException("Only the recipient can accept a message request.");
        }
        if (conversation.Status != ConversationStatus.Pending)
        {
            throw new InvalidOperationException("Only a pending message request can be accepted.");
        }
        if (await _friendshipService.IsBlockedEitherDirectionAsync(
                conversation.ParticipantLowId, conversation.ParticipantHighId))
        {
            throw new InvalidOperationException("Messaging is currently unavailable.");
        }

        await _conversationRepository.AcceptAsync(conversation);

        bool frozen = await _friendshipService.IsBlockedEitherDirectionAsync(
            conversation.ParticipantLowId, conversation.ParticipantHighId);
        return ToConversationDto(conversation, actorUserId, frozen);
    }

    public async Task<ConversationDto> DeclineAsync(int actorUserId, int conversationId)
    {
        Conversation conversation = await LoadParticipantConversationAsync(actorUserId, conversationId);
        if (conversation.RequesterId == actorUserId)
        {
            throw new UnauthorizedAccessException("Only the recipient can decline a message request.");
        }
        if (conversation.Status != ConversationStatus.Pending)
        {
            throw new InvalidOperationException("Only a pending message request can be declined.");
        }
        await _conversationRepository.DeclineAsync(conversation);
        bool frozen = await _friendshipService.IsBlockedEitherDirectionAsync(
            conversation.ParticipantLowId, conversation.ParticipantHighId);
        return ToConversationDto(conversation, actorUserId, frozen);
    }

    public async Task<ConversationDto> CloseAsync(int actorUserId, int conversationId)
    {
        Conversation conversation = await LoadParticipantConversationAsync(actorUserId, conversationId);
        if (conversation.Status != ConversationStatus.Accepted)
        {
            throw new InvalidOperationException("Only an accepted conversation can be closed.");
        }
        conversation.ClosedByUserId = actorUserId;
        await _conversationRepository.CloseAsync(conversation);
        bool frozen = await _friendshipService.IsBlockedEitherDirectionAsync(
            conversation.ParticipantLowId, conversation.ParticipantHighId);
        return ToConversationDto(conversation, actorUserId, frozen);
    }

    public async Task<MessageDto> SendMessageAsync(
        int actorUserId,
        int conversationId,
        string? content)
    {
        Conversation conversation = await LoadParticipantConversationAsync(actorUserId, conversationId);

        if (conversation.Status != ConversationStatus.Accepted)
        {
            throw new InvalidOperationException("Messages can only be sent in an accepted conversation.");
        }

        if (await _friendshipService.IsBlockedEitherDirectionAsync(
                conversation.ParticipantLowId, conversation.ParticipantHighId))
        {
            throw new InvalidOperationException("Messaging is currently paused.");
        }

        string text = ValidateContent(content, "message");
        DateTime now = DateTime.UtcNow;
        ConversationMessage message = await _conversationRepository.AddMessageAsync(new ConversationMessage
        {
            ConversationId = conversation.Id,
            SenderId = actorUserId,
            Content = text,
            CreatedAt = now
        });

        conversation.LastMessageAt = now;
        await _conversationRepository.UpdateAsync(conversation);

        return ToMessageDto(message);
    }

    public async Task<List<ConversationDto>> GetPendingAsync(int actorUserId)
    {
        List<Conversation> conversations =
            await _conversationRepository.GetPendingForUserAsync(actorUserId);
        return await ToConversationDtosAsync(conversations, actorUserId);
    }

    public async Task<List<ConversationDto>> GetDeclinedAsync(int actorUserId)
    {
        List<Conversation> conversations =
            await _conversationRepository.GetDeclinedForUserAsync(actorUserId);
        return await ToConversationDtosAsync(conversations, actorUserId);
    }

    public async Task<List<ConversationDto>> GetConversationsAsync(int actorUserId)
    {
        List<Conversation> conversations =
            await _conversationRepository.GetAcceptedForUserAsync(actorUserId);
        return await ToConversationDtosAsync(conversations, actorUserId);
    }

    public async Task<MessagePageDto> GetMessagesAsync(
        int actorUserId,
        int conversationId,
        string? before,
        int limit)
    {
        Conversation conversation = await LoadParticipantConversationAsync(actorUserId, conversationId);
        if (conversation.Status == ConversationStatus.Pending)
        {
            return new MessagePageDto();
        }
        if (await _friendshipService.IsBlockedEitherDirectionAsync(
                conversation.ParticipantLowId, conversation.ParticipantHighId))
        {
            return new MessagePageDto();
        }

        (DateTime? beforeCreatedAt, int? beforeId) = ParseCursor(before);
        int pageSize = Math.Clamp(limit <= 0 ? DefaultPageSize : limit, 1, 100);
        List<ConversationMessage> messages = await _conversationRepository.GetMessagesAsync(
            conversationId, beforeCreatedAt, beforeId, pageSize);

        string? nextCursor = null;
        if (messages.Count == Math.Clamp(pageSize, 1, 100) && messages.Count > 0)
        {
            ConversationMessage oldest = messages[0];
            nextCursor = $"{oldest.CreatedAt.Ticks}|{oldest.Id}";
        }

        return new MessagePageDto
        {
            Messages = messages.Select(ToMessageDto).ToList(),
            NextCursor = nextCursor
        };
    }

    private async Task<Conversation> LoadParticipantConversationAsync(
        int actorUserId,
        int conversationId)
    {
        Conversation? conversation = await _conversationRepository.GetByIdAsync(conversationId);
        if (conversation is null || !IsParticipant(conversation, actorUserId))
        {
            // Generic not-found for non-participants prevents conversation enumeration.
            throw new KeyNotFoundException("The conversation was not found.");
        }
        return conversation;
    }

    private static bool IsParticipant(Conversation conversation, int userId)
    {
        return conversation.ParticipantLowId == userId || conversation.ParticipantHighId == userId;
    }

    private static string ValidateContent(string? value, string label)
    {
        string trimmed = (value ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            throw new ArgumentException($"A {label} is required.");
        }
        if (trimmed.Length > MaxMessageLength)
        {
            throw new ArgumentException($"A {label} cannot exceed {MaxMessageLength} characters.");
        }
        return trimmed;
    }

    private static (DateTime? createdAt, int? id) ParseCursor(string? cursor)
    {
        if (string.IsNullOrWhiteSpace(cursor))
        {
            return (null, null);
        }
        string[] parts = cursor.Split('|');
        if (parts.Length != 2 ||
            !long.TryParse(parts[0], out long ticks) ||
            !int.TryParse(parts[1], out int id))
        {
            throw new ArgumentException("The message cursor is invalid.");
        }
        return (new DateTime(ticks, DateTimeKind.Utc), id);
    }

    private async Task<List<ConversationDto>> ToConversationDtosAsync(
        List<Conversation> conversations,
        int actorUserId)
    {
        var results = new List<ConversationDto>(conversations.Count);
        foreach (Conversation conversation in conversations)
        {
            bool frozen = await _friendshipService.IsBlockedEitherDirectionAsync(
                conversation.ParticipantLowId, conversation.ParticipantHighId);
            results.Add(ToConversationDto(conversation, actorUserId, frozen));
        }
        return results;
    }

    private static ConversationDto ToConversationDto(
        Conversation conversation,
        int actorUserId,
        bool frozen)
    {
        bool actorIsLow = conversation.ParticipantLowId == actorUserId;
        User counterpart = actorIsLow ? conversation.ParticipantHigh : conversation.ParticipantLow;
        int counterpartId = actorIsLow
            ? conversation.ParticipantHighId
            : conversation.ParticipantLowId;

        string availability = conversation.Status == ConversationStatus.Closed
            ? "Closed"
            : frozen ? "Blocked" : "Available";

        return new ConversationDto
        {
            Id = conversation.Id,
            CounterpartUserId = counterpartId,
            CounterpartUsername = counterpart.ClerkUserId,
            Status = conversation.Status,
            OpeningMessage = conversation.OpeningMessage,
            CreatedAt = conversation.CreatedAt,
            AcceptedAt = conversation.AcceptedAt,
            DeclinedAt = conversation.DeclinedAt,
            ClosedAt = conversation.ClosedAt,
            LastMessageAt = conversation.LastMessageAt,
            IsRequester = conversation.RequesterId == actorUserId,
            Frozen = frozen,
            Availability = availability,
            PausedNotice = frozen ? "Messaging is currently paused." : null
        };
    }

    private static MessageDto ToMessageDto(ConversationMessage message)
    {
        return new MessageDto
        {
            Id = message.Id,
            ConversationId = message.ConversationId,
            SenderId = message.SenderId,
            Content = message.Content,
            CreatedAt = message.CreatedAt
        };
    }
}
