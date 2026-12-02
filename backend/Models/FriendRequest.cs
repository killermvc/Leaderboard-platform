using System.ComponentModel.DataAnnotations;

namespace Leaderboard.Models;

public class FriendRequest
{
	[Key]
	public int Id { get; set; }
	public int SenderUserId { get; set; }
	public User SenderUser { get; set; } = null!;
	public int RecipientUserId { get; set; }
	public User RecipientUser { get; set; } = null!;
	public DateTime SentAt { get; set; } = DateTime.UtcNow;
}
