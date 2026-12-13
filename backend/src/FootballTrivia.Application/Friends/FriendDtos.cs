namespace FootballTrivia.Application.Friends;

public sealed record FriendUserDto(string Id, string DisplayName);
public sealed record FriendRequestDto(Guid Id, string UserId, string DisplayName, DateTimeOffset CreatedAt);
public sealed record FriendOverviewDto(
    IReadOnlyList<FriendRequestDto> Incoming,
    IReadOnlyList<FriendRequestDto> Outgoing,
    IReadOnlyList<FriendUserDto> Friends);
