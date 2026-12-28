using Microsoft.EntityFrameworkCore;

namespace Leaderboard.Models;
#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{

    public DbSet<User> Users { get; set; } = null!;
	public DbSet<Game> Games { get; set; } = null!;
	public DbSet<Score> Scores { get; set; } = null!;
	public DbSet<Role> Roles { get; set; } = null!;
	public DbSet<UserRole> UserRoles { get; set; } = null!;
	public DbSet<GameModerator> GameModerators { get; set; } = null!;
	public DbSet<ApiKey> ApiKeys { get; set; } = null!;
	public DbSet<ClerkWebhookEvent> ClerkWebhookEvents { get; set; } = null!;
	public DbSet<Leaderboard> Leaderboards { get; set; } = null!;
	public DbSet<PlayerReport> PlayerReports { get; set; } = null!;
	public DbSet<FriendRequest> FriendRequests { get; set; } = null!;
	public DbSet<Friendship> Friendships { get; set; } = null!;
	public DbSet<UserBlock> UserBlocks { get; set; } = null!;
	public DbSet<Conversation> Conversations { get; set; } = null!;
	public DbSet<ConversationMessage> ConversationMessages { get; set; } = null!;
	public DbSet<GameForumPost> GameForumPosts { get; set; } = null!;
	public DbSet<GameForumReply> GameForumReplies { get; set; } = null!;
	public DbSet<GameForumReport> GameForumReports { get; set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
		{
			throw new InvalidOperationException(
				"DbContextOptions must be configured externally");
		}
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
		modelBuilder.Entity<User>().HasIndex(u => u.ClerkUserId).IsUnique();
		modelBuilder.Entity<Game>().HasIndex(g => g.Name).IsUnique();

		modelBuilder.Entity<Leaderboard>()
			.HasOne(leaderboard => leaderboard.Game)
			.WithMany(game => game.Leaderboards)
			.HasForeignKey(leaderboard => leaderboard.GameId)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<Leaderboard>()
			.HasIndex(leaderboard => leaderboard.GameId);

		modelBuilder.Entity<Leaderboard>()
			.HasIndex(leaderboard => new { leaderboard.GameId, leaderboard.Name })
			.IsUnique();

		modelBuilder.Entity<ApiKey>()
			.HasMany(key => key.Leaderboards)
			.WithMany()
			.UsingEntity(join => join.ToTable("ApiKeyLeaderboards"));

		modelBuilder.Entity<Game>()
			.HasOne(g => g.Owner)
			.WithMany()
			.HasForeignKey(g => g.OwnerId)
			.OnDelete(DeleteBehavior.SetNull);

		modelBuilder.Entity<ApiKey>()
			.Property(key => key.KeyHash)
			.HasMaxLength(64)
			.IsRequired();

		modelBuilder.Entity<ApiKey>()
			.HasIndex(key => key.KeyHash)
			.IsUnique();

		modelBuilder.Entity<ApiKey>()
			.HasOne<User>()
			.WithMany()
			.HasForeignKey(key => key.UserId)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<UserRole>().HasKey(ur => new { ur.UserId, ur.RoleId });

		modelBuilder.Entity<UserRole>()
			.HasOne(ur => ur.User)
			.WithMany(u => u.UserRoles)
			.HasForeignKey(ur => ur.UserId);

		modelBuilder.Entity<UserRole>()
			.HasOne(ur => ur.Role)
			.WithMany(r => r.UserRoles)
			.HasForeignKey(ur => ur.RoleId);

		modelBuilder.Entity<Score>()
			.Property(b => b.DateAchieved)
			.HasDefaultValueSql("NOW(6)");

		// Configure Score status with default value, scores from game clients set Approved on submission
		modelBuilder.Entity<Score>()
			.Property(s => s.Status)
			.HasDefaultValue(ScoreStatus.Pending);

		// The name given to scores submitted without a user account, bounded so it stays a compact display name
		modelBuilder.Entity<Score>()
			.Property(s => s.PlayerName)
			.HasMaxLength(64);

		modelBuilder.Entity<Score>()
			.Property(s => s.SubmissionId)
			.HasMaxLength(128);

		modelBuilder.Entity<Score>()
			.HasOne(score => score.Leaderboard)
			.WithMany()
			.HasForeignKey(score => score.LeaderboardId)
			.OnDelete(DeleteBehavior.Restrict);

		modelBuilder.Entity<Score>()
			.HasIndex(score => score.LeaderboardId);

		modelBuilder.Entity<Score>()
			.HasIndex(score => new { score.LeaderboardId, score.Status });

		modelBuilder.Entity<Score>()
			.HasIndex(score => new { score.LeaderboardId, score.UserId, score.Status });

		modelBuilder.Entity<Score>()
			.HasIndex(score => new { score.LeaderboardId, score.SubmissionId })
			.IsUnique();

		// The score owner is optional, scores from game clients only carry a PlayerName
		modelBuilder.Entity<Score>()
			.HasOne(s => s.User)
			.WithMany()
			.HasForeignKey(s => s.UserId)
			.OnDelete(DeleteBehavior.Cascade);

		// Configure GameModerator entity
		modelBuilder.Entity<GameModerator>()
			.HasOne(gm => gm.Game)
			.WithMany()
			.HasForeignKey(gm => gm.GameId)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<GameModerator>()
			.HasOne(gm => gm.User)
			.WithMany()
			.HasForeignKey(gm => gm.UserId)
			.OnDelete(DeleteBehavior.Cascade);

		// Ensure unique game-user moderator assignments
		modelBuilder.Entity<GameModerator>()
			.HasIndex(gm => new { gm.GameId, gm.UserId })
			.IsUnique();

		modelBuilder.Entity<PlayerReport>()
			.Property(report => report.Note)
			.HasMaxLength(500);

		modelBuilder.Entity<PlayerReport>()
			.Property(report => report.OpenTargetKey)
			.HasMaxLength(128);

		modelBuilder.Entity<PlayerReport>()
			.HasOne(report => report.ReporterUser)
			.WithMany()
			.HasForeignKey(report => report.ReporterUserId)
			.OnDelete(DeleteBehavior.Restrict);

		modelBuilder.Entity<PlayerReport>()
			.HasOne(report => report.TargetUser)
			.WithMany()
			.HasForeignKey(report => report.TargetUserId)
			.OnDelete(DeleteBehavior.Restrict);

		modelBuilder.Entity<PlayerReport>()
			.HasOne(report => report.Game)
			.WithMany()
			.HasForeignKey(report => report.GameId)
			.OnDelete(DeleteBehavior.Restrict);

		modelBuilder.Entity<PlayerReport>()
			.HasOne(report => report.ReviewedByUser)
			.WithMany()
			.HasForeignKey(report => report.ReviewedByUserId)
			.OnDelete(DeleteBehavior.Restrict);

		modelBuilder.Entity<PlayerReport>()
			.HasIndex(report => report.OpenTargetKey)
			.IsUnique();

		modelBuilder.Entity<PlayerReport>()
			.HasIndex(report => report.ReporterUserId);

		modelBuilder.Entity<PlayerReport>()
			.HasIndex(report => report.TargetUserId);

		modelBuilder.Entity<PlayerReport>()
			.HasIndex(report => report.Status);

		modelBuilder.Entity<FriendRequest>()
			.HasOne(request => request.SenderUser)
			.WithMany()
			.HasForeignKey(request => request.SenderUserId)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<FriendRequest>()
			.HasOne(request => request.RecipientUser)
			.WithMany()
			.HasForeignKey(request => request.RecipientUserId)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<FriendRequest>()
			.HasIndex(request => new { request.SenderUserId, request.RecipientUserId })
			.IsUnique();

		modelBuilder.Entity<Friendship>()
			.HasOne(friendship => friendship.User1)
			.WithMany()
			.HasForeignKey(friendship => friendship.UserId1)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<Friendship>()
			.HasOne(friendship => friendship.User2)
			.WithMany()
			.HasForeignKey(friendship => friendship.UserId2)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<Friendship>()
			.HasIndex(friendship => new { friendship.UserId1, friendship.UserId2 })
			.IsUnique();

		modelBuilder.Entity<UserBlock>()
			.HasOne(block => block.BlockerUser)
			.WithMany()
			.HasForeignKey(block => block.BlockerUserId)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<UserBlock>()
			.HasOne(block => block.BlockedUser)
			.WithMany()
			.HasForeignKey(block => block.BlockedUserId)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<UserBlock>()
			.HasIndex(block => new { block.BlockerUserId, block.BlockedUserId })
			.IsUnique();

		modelBuilder.Entity<Conversation>()
			.Property(conversation => conversation.OpeningMessage)
			.HasMaxLength(2000)
			.IsRequired();

		modelBuilder.Entity<Conversation>()
			.Property(conversation => conversation.PendingPairKey)
			.HasMaxLength(64);

		modelBuilder.Entity<Conversation>()
			.HasIndex(conversation => conversation.PendingPairKey)
			.IsUnique();

		modelBuilder.Entity<Conversation>()
			.HasOne(conversation => conversation.ParticipantLow)
			.WithMany()
			.HasForeignKey(conversation => conversation.ParticipantLowId)
			.OnDelete(DeleteBehavior.Restrict);

		modelBuilder.Entity<Conversation>()
			.HasOne(conversation => conversation.ParticipantHigh)
			.WithMany()
			.HasForeignKey(conversation => conversation.ParticipantHighId)
			.OnDelete(DeleteBehavior.Restrict);

		modelBuilder.Entity<Conversation>()
			.HasOne(conversation => conversation.Requester)
			.WithMany()
			.HasForeignKey(conversation => conversation.RequesterId)
			.OnDelete(DeleteBehavior.Restrict);

		modelBuilder.Entity<Conversation>()
			.HasOne(conversation => conversation.ClosedByUser)
			.WithMany()
			.HasForeignKey(conversation => conversation.ClosedByUserId)
			.OnDelete(DeleteBehavior.Restrict);

		modelBuilder.Entity<Conversation>()
			.HasIndex(conversation => new
			{
				conversation.ParticipantLowId,
				conversation.ParticipantHighId,
				conversation.Status
			});

		modelBuilder.Entity<Conversation>()
			.HasIndex(conversation => new
			{
				conversation.ParticipantLowId,
				conversation.ParticipantHighId,
				conversation.ClosedAt
			});

		modelBuilder.Entity<ConversationMessage>()
			.Property(message => message.Content)
			.HasMaxLength(2000)
			.IsRequired();

		modelBuilder.Entity<ConversationMessage>()
			.HasOne(message => message.Conversation)
			.WithMany(conversation => conversation.Messages)
			.HasForeignKey(message => message.ConversationId)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<ConversationMessage>()
			.HasOne(message => message.Sender)
			.WithMany()
			.HasForeignKey(message => message.SenderId)
			.OnDelete(DeleteBehavior.Restrict);

		modelBuilder.Entity<ConversationMessage>()
			.HasIndex(message => new
			{
				message.ConversationId,
				message.CreatedAt,
				message.Id
			});

		modelBuilder.Entity<GameForumPost>()
			.Property(post => post.Title)
			.HasMaxLength(200);

		modelBuilder.Entity<GameForumPost>()
			.Property(post => post.Content)
			.HasMaxLength(5000)
			.IsRequired();

		modelBuilder.Entity<GameForumPost>()
			.HasOne(post => post.Game)
			.WithMany()
			.HasForeignKey(post => post.GameId)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<GameForumPost>()
			.HasOne(post => post.AuthorUser)
			.WithMany()
			.HasForeignKey(post => post.AuthorUserId)
			.OnDelete(DeleteBehavior.Restrict);

		modelBuilder.Entity<GameForumPost>()
			.HasOne(post => post.ModeratedByUser)
			.WithMany()
			.HasForeignKey(post => post.ModeratedByUserId)
			.OnDelete(DeleteBehavior.Restrict);

		modelBuilder.Entity<GameForumPost>()
			.HasIndex(post => new { post.GameId, post.CreatedAt });

		modelBuilder.Entity<GameForumReply>()
			.Property(reply => reply.Content)
			.HasMaxLength(5000)
			.IsRequired();

		modelBuilder.Entity<GameForumReply>()
			.HasOne(reply => reply.Post)
			.WithMany(post => post.Replies)
			.HasForeignKey(reply => reply.PostId)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<GameForumReply>()
			.HasOne(reply => reply.AuthorUser)
			.WithMany()
			.HasForeignKey(reply => reply.AuthorUserId)
			.OnDelete(DeleteBehavior.Restrict);

		modelBuilder.Entity<GameForumReply>()
			.HasOne(reply => reply.ModeratedByUser)
			.WithMany()
			.HasForeignKey(reply => reply.ModeratedByUserId)
			.OnDelete(DeleteBehavior.Restrict);

		modelBuilder.Entity<GameForumReply>()
			.HasIndex(reply => new { reply.PostId, reply.CreatedAt });

		modelBuilder.Entity<GameForumReport>()
			.Property(report => report.Note)
			.HasMaxLength(500);

		modelBuilder.Entity<GameForumReport>()
			.Property(report => report.ResolutionNote)
			.HasMaxLength(500);

		modelBuilder.Entity<GameForumReport>()
			.Property(report => report.OpenTargetKey)
			.HasMaxLength(64);

		modelBuilder.Entity<GameForumReport>()
			.HasIndex(report => report.OpenTargetKey)
			.IsUnique();

		modelBuilder.Entity<GameForumReport>()
			.HasOne(report => report.ReporterUser)
			.WithMany()
			.HasForeignKey(report => report.ReporterUserId)
			.OnDelete(DeleteBehavior.Restrict);

		modelBuilder.Entity<GameForumReport>()
			.HasOne(report => report.Game)
			.WithMany()
			.HasForeignKey(report => report.GameId)
			.OnDelete(DeleteBehavior.Restrict);

		modelBuilder.Entity<GameForumReport>()
			.HasOne(report => report.Post)
			.WithMany()
			.HasForeignKey(report => report.PostId)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<GameForumReport>()
			.HasOne(report => report.ReviewedByUser)
			.WithMany()
			.HasForeignKey(report => report.ReviewedByUserId)
			.OnDelete(DeleteBehavior.Restrict);

		modelBuilder.Entity<GameForumReport>()
			.HasIndex(report => new { report.GameId, report.Status, report.CreatedAt });
    }
}

#pragma warning restore CS1591 // Missing XML comment for publicly visible type or member