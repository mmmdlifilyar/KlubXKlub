using FootballTrivia.Application.Friends;

namespace FootballTrivia.Application.Abstractions;

public interface IFriendshipService
{
    Task<IReadOnlyList<FriendUserDto>> SearchUsersAsync(string currentUserId, string query, CancellationToken cancellationToken);
    Task<FriendOverviewDto> GetOverviewAsync(string userId, CancellationToken cancellationToken);
    Task SendRequestAsync(string requesterId, string targetUserId, CancellationToken cancellationToken);
    Task AcceptAsync(string userId, Guid requestId, CancellationToken cancellationToken);
    Task RejectAsync(string userId, Guid requestId, CancellationToken cancellationToken);
    Task CancelAsync(string userId, Guid requestId, CancellationToken cancellationToken);
    Task RemoveFriendAsync(string userId, string friendId, CancellationToken cancellationToken);
}
