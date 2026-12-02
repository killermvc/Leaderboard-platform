namespace Leaderboard.Dtos;

public class FriendRequestCreateDto
{
	public int TargetUserId { get; set; }
}

public class FriendRequestReceiptDto
{
	public int Id { get; set; }
	public int SenderUserId { get; set; }
	public int RecipientUserId { get; set; }
	public string Status { get; set; } = "Pending";
	public DateTime SentAt { get; set; }
}

public class FriendshipCardDto
{
	public int Id { get; set; }
	public int UserId { get; set; }
	public string? Username { get; set; }
	public string? ProfileImageUrl { get; set; }
	public DateTime ActivityAt { get; set; }
	public string State { get; set; } = "Friends";
}
