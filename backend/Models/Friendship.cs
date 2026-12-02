using System.ComponentModel.DataAnnotations;

namespace Leaderboard.Models;

public class Friendship
{
	[Key]
	public int Id { get; set; }
	public int UserId1 { get; set; }
	public User User1 { get; set; } = null!;
	public int UserId2 { get; set; }
	public User User2 { get; set; } = null!;
	public DateTime AcceptedAt { get; set; } = DateTime.UtcNow;
}
