namespace FootballTrivia.Domain.Entities;

public enum FriendshipStatus
{
    Pending,
    Accepted,
    Declined,
    Cancelled
}

public sealed class Friendship
{
    public Guid Id { get; set; }
    public string UserLowId { get; set; } = string.Empty;
    public string UserHighId { get; set; } = string.Empty;
    public string RequestedByUserId { get; set; } = string.Empty;
    public FriendshipStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
}
