using FootballTrivia.Application.Abstractions;
using FootballTrivia.Application.Friends;
using FootballTrivia.Domain.Entities;
using FootballTrivia.Infrastructure.Identity;
using FootballTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FootballTrivia.Infrastructure.Friends;

public sealed class FriendshipService(FootballTriviaDbContext db) : IFriendshipService
{
    public async Task<IReadOnlyList<FriendUserDto>> SearchUsersAsync(
        string currentUserId, string query, CancellationToken cancellationToken)
    {
        var term = EscapeLikeQuery(query.Trim());
        return await db.Users.AsNoTracking()
            .Where(user => user.Id != currentUserId &&
                (EF.Functions.ILike(user.DisplayName, $"%{term}%", "\\") ||
                 (user.Email != null && EF.Functions.ILike(user.Email, $"%{term}%", "\\"))) &&
                !db.Friendships.Any(friendship =>
                    (friendship.UserLowId == currentUserId && friendship.UserHighId == user.Id ||
                     friendship.UserHighId == currentUserId && friendship.UserLowId == user.Id) &&
                    (friendship.Status == FriendshipStatus.Pending || friendship.Status == FriendshipStatus.Accepted)))
            .OrderByDescending(user => user.DisplayName.ToLower() == query.Trim().ToLower())
            .ThenBy(user => user.DisplayName)
            .Take(20)
            .Select(user => new FriendUserDto(user.Id, user.DisplayName))
            .ToListAsync(cancellationToken);
    }

    public async Task<FriendOverviewDto> GetOverviewAsync(string userId, CancellationToken cancellationToken)
    {
        var incoming = await db.Friendships.AsNoTracking()
            .Where(friendship => friendship.Status == FriendshipStatus.Pending &&
                friendship.RequestedByUserId != userId &&
                (friendship.UserLowId == userId || friendship.UserHighId == userId))
            .Join(db.Users.AsNoTracking(), friendship => friendship.RequestedByUserId, user => user.Id,
                (friendship, user) => new { Friendship = friendship, User = user })
            .OrderByDescending(item => item.Friendship.CreatedAt)
            .Select(item => new FriendRequestDto(item.Friendship.Id, item.User.Id,
                item.User.DisplayName, item.Friendship.CreatedAt))
            .ToListAsync(cancellationToken);

        var outgoing = await db.Friendships.AsNoTracking()
            .Where(friendship => friendship.Status == FriendshipStatus.Pending &&
                friendship.RequestedByUserId == userId)
            .Select(friendship => new
            {
                friendship.Id,
                friendship.CreatedAt,
                TargetId = friendship.UserLowId == userId ? friendship.UserHighId : friendship.UserLowId
            })
            .Join(db.Users.AsNoTracking(), friendship => friendship.TargetId, user => user.Id,
                (friendship, user) => new { Friendship = friendship, User = user })
            .OrderByDescending(item => item.Friendship.CreatedAt)
            .Select(item => new FriendRequestDto(item.Friendship.Id, item.User.Id,
                item.User.DisplayName, item.Friendship.CreatedAt))
            .ToListAsync(cancellationToken);

        var accepted = await db.Friendships.AsNoTracking()
            .Where(friendship => friendship.Status == FriendshipStatus.Accepted &&
                (friendship.UserLowId == userId || friendship.UserHighId == userId))
            .Select(friendship => friendship.UserLowId == userId ? friendship.UserHighId : friendship.UserLowId)
            .ToListAsync(cancellationToken);
        var friends = await db.Users.AsNoTracking()
            .Where(user => accepted.Contains(user.Id))
            .OrderBy(user => user.DisplayName)
            .Select(user => new FriendUserDto(user.Id, user.DisplayName))
            .ToListAsync(cancellationToken);

        return new FriendOverviewDto(incoming, outgoing, friends);
    }

    public async Task SendRequestAsync(string requesterId, string targetUserId, CancellationToken cancellationToken)
    {
        if (requesterId == targetUserId)
            throw new FriendshipException("SelfRequest", "Öz hesabınıza dostluq sorğusu göndərə bilməzsiniz.");
        if (!await db.Users.AnyAsync(user => user.Id == targetUserId, cancellationToken))
            throw new FriendshipException("UserNotFound", "İstifadəçi tapılmadı.");

        var (low, high) = OrderedPair(requesterId, targetUserId);
        var friendship = await db.Friendships.SingleOrDefaultAsync(
            item => item.UserLowId == low && item.UserHighId == high, cancellationToken);
        if (friendship is not null && friendship.Status is FriendshipStatus.Pending or FriendshipStatus.Accepted)
            throw new FriendshipException("RequestExists", "Bu istifadəçi ilə gözləyən sorğu və ya dostluq artıq mövcuddur.");

        if (friendship is null)
        {
            friendship = new Friendship
            {
                Id = Guid.NewGuid(),
                UserLowId = low,
                UserHighId = high,
                RequestedByUserId = requesterId,
                Status = FriendshipStatus.Pending,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.Friendships.Add(friendship);
        }
        else
        {
            friendship.RequestedByUserId = requesterId;
            friendship.Status = FriendshipStatus.Pending;
            friendship.CreatedAt = DateTimeOffset.UtcNow;
            friendship.UpdatedAt = null;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new FriendshipException("RequestExists", "Bu istifadəçi ilə sorğu artıq mövcuddur.");
        }
    }

    public Task AcceptAsync(string userId, Guid requestId, CancellationToken cancellationToken) =>
        RespondAsync(userId, requestId, FriendshipStatus.Accepted, cancellationToken);

    public Task RejectAsync(string userId, Guid requestId, CancellationToken cancellationToken) =>
        RespondAsync(userId, requestId, FriendshipStatus.Declined, cancellationToken);

    public async Task CancelAsync(string userId, Guid requestId, CancellationToken cancellationToken)
    {
        var friendship = await FindPendingAsync(requestId, cancellationToken);
        if (friendship.RequestedByUserId != userId)
            throw new FriendshipException("Forbidden", "Yalnız sorğunu göndərən istifadəçi onu ləğv edə bilər.");
        friendship.Status = FriendshipStatus.Cancelled;
        friendship.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveFriendAsync(string userId, string friendId, CancellationToken cancellationToken)
    {
        if (userId == friendId)
            throw new FriendshipException("FriendshipNotFound", "Dostluq tapılmadı.");
        var (low, high) = OrderedPair(userId, friendId);
        var friendship = await db.Friendships.SingleOrDefaultAsync(
            item => item.UserLowId == low && item.UserHighId == high && item.Status == FriendshipStatus.Accepted,
            cancellationToken);
        if (friendship is null)
            throw new FriendshipException("FriendshipNotFound", "Dostluq tapılmadı.");
        friendship.Status = FriendshipStatus.Cancelled;
        friendship.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task RespondAsync(
        string userId, Guid requestId, FriendshipStatus status, CancellationToken cancellationToken)
    {
        var friendship = await FindPendingAsync(requestId, cancellationToken);
        if (friendship.RequestedByUserId == userId ||
            (friendship.UserLowId != userId && friendship.UserHighId != userId))
            throw new FriendshipException("Forbidden", "Bu sorğuya yalnız onu alan istifadəçi cavab verə bilər.");
        friendship.Status = status;
        friendship.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<Friendship> FindPendingAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Friendships.SingleOrDefaultAsync(
            item => item.Id == id && item.Status == FriendshipStatus.Pending, cancellationToken)
        ?? throw new FriendshipException("RequestNotFound", "Gözləyən dostluq sorğusu tapılmadı.");

    private static (string Low, string High) OrderedPair(string first, string second) =>
        string.CompareOrdinal(first, second) < 0 ? (first, second) : (second, first);

    private static string EscapeLikeQuery(string query) =>
        query.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
