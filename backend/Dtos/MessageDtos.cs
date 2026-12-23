using Leaderboard.Models;

namespace Leaderboard.Dtos;

/// <summary>Client request to create a message request with an opening message.</summary>
public class MessageRequestCreateDto
{
    public int TargetUserId { get; set; }
    public string? OpeningMessage { get; set; }
}

/// <summary>Client payload for sending a message in an accepted conversation.</summary>
public class MessageSendDto
{
    public string? Content { get; set; }
}

/// <summary>
/// Participant-scoped projection of a conversation. It never includes the counterpart's
/// private identifiers beyond the display name, and freeze/availability are generic.
/// </summary>
public class ConversationDto
{
    public int Id { get; set; }
    public int CounterpartUserId { get; set; }
    public string? CounterpartUsername { get; set; }
    public ConversationStatus Status { get; set; }
    public string OpeningMessage { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? AcceptedAt { get; set; }
    public DateTime? DeclinedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public DateTime? LastMessageAt { get; set; }
    public bool IsRequester { get; set; }

    /// <summary>True when a block in either direction currently freezes this conversation.</summary>
    public bool Frozen { get; set; }

    /// <summary>Generic availability label: Available, Blocked, Deleted, or Closed.</summary>
    public string Availability { get; set; } = "Available";

    /// <summary>Generic paused notice shown only when frozen; never reveals who blocked whom.</summary>
    public string? PausedNotice { get; set; }
}

/// <summary>A single immutable message returned to a participant.</summary>
public class MessageDto
{
    public int Id { get; set; }
    public int ConversationId { get; set; }
    public int SenderId { get; set; }
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

/// <summary>A page of messages in chronological order plus the cursor for loading older pages.</summary>
public class MessagePageDto
{
    public List<MessageDto> Messages { get; set; } = [];
    public string? NextCursor { get; set; }
}
