namespace Leaderboard.Models;

/// <summary>
/// An immutable message inside a conversation. Messages are plain text bounded to
/// 2000 characters and are never edited or deleted.
/// </summary>
public class ConversationMessage
{
    public int Id { get; set; }
    public int ConversationId { get; set; }
    public Conversation Conversation { get; set; } = null!;
    public int SenderId { get; set; }
    public User Sender { get; set; } = null!;
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
