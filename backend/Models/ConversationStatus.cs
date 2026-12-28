namespace Leaderboard.Models;

/// <summary>
/// Lifecycle state of a one-to-one conversation. A conversation doubles as the
/// message request while <see cref="Pending"/> and as the thread once <see cref="Accepted"/>.
/// </summary>
public enum ConversationStatus
{
    /// <summary>The request has been sent and awaits the recipient's decision.</summary>
    Pending = 0,

    /// <summary>The recipient accepted the request; messages are allowed.</summary>
    Accepted = 1,

    /// <summary>The recipient declined the request; a new request may be sent later.</summary>
    Declined = 2,

    /// <summary>A participant closed the conversation; it is read-only history.</summary>
    Closed = 3
}
