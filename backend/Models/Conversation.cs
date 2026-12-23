namespace Leaderboard.Models;

/// <summary>
/// A single one-to-one conversation aggregate. While <see cref="Status"/> is
/// <see cref="ConversationStatus.Pending"/> it represents a message request; once accepted
/// it is the ongoing thread. Participant ids are stored ordered low/high so a pair has one
/// canonical key for lookups and uniqueness.
/// </summary>
public class Conversation
{
    public int Id { get; set; }

    /// <summary>The lower participant user id (min of the pair).</summary>
    public int ParticipantLowId { get; set; }
    public User ParticipantLow { get; set; } = null!;

    /// <summary>The higher participant user id (max of the pair).</summary>
    public int ParticipantHighId { get; set; }
    public User ParticipantHigh { get; set; } = null!;

    /// <summary>The participant who created the request.</summary>
    public int RequesterId { get; set; }
    public User Requester { get; set; } = null!;

    public ConversationStatus Status { get; set; } = ConversationStatus.Pending;

    /// <summary>The opening message, promoted to the first message on acceptance.</summary>
    public string OpeningMessage { get; set; } = string.Empty;
    /// <summary>
    /// A nullable unique key for pending participant pairs. It is set only while the
    /// conversation is pending and cleared on acceptance, decline, close, or block cleanup.
    /// </summary>
    public string? PendingPairKey { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? AcceptedAt { get; set; }
    public DateTime? DeclinedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public int? ClosedByUserId { get; set; }
    public User? ClosedByUser { get; set; }
    public DateTime? LastMessageAt { get; set; }

    public List<ConversationMessage> Messages { get; set; } = [];
}
