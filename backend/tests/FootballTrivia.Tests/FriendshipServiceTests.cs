using FootballTrivia.Application.Friends;
using FootballTrivia.Domain.Entities;
using FootballTrivia.Infrastructure.Friends;
using FootballTrivia.Infrastructure.Identity;
using FootballTrivia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FootballTrivia.Tests;

public sealed class FriendshipServiceTests
{
    [Fact]
    public async Task SendRequestAsync_RejectsSelfRequest()
    {
        await using var db = CreateDatabase();
        var service = new FriendshipService(db);

        var error = await Assert.ThrowsAsync<FriendshipException>(
            () => service.SendRequestAsync("alice", "alice", CancellationToken.None));

        Assert.Equal("SelfRequest", error.Code);
    }

    [Fact]
    public async Task SendRequestAsync_RejectsDuplicateActiveRequest()
    {
        await using var db = CreateDatabase();
        var service = new FriendshipService(db);
        await service.SendRequestAsync("alice", "bob", CancellationToken.None);

        var error = await Assert.ThrowsAsync<FriendshipException>(
            () => service.SendRequestAsync("bob", "alice", CancellationToken.None));

        Assert.Equal("RequestExists", error.Code);
        Assert.Single(db.Friendships);
    }

    [Fact]
    public async Task AcceptAsync_AllowsRecipient_AndListsBothAsFriends()
    {
        await using var db = CreateDatabase();
        var service = new FriendshipService(db);
        await service.SendRequestAsync("alice", "bob", CancellationToken.None);
        var requestId = await db.Friendships.Select(item => item.Id).SingleAsync();

        await service.AcceptAsync("bob", requestId, CancellationToken.None);
        var alice = await service.GetOverviewAsync("alice", CancellationToken.None);
        var bob = await service.GetOverviewAsync("bob", CancellationToken.None);

        Assert.Equal("Bob", Assert.Single(alice.Friends).DisplayName);
        Assert.Equal("Alice", Assert.Single(bob.Friends).DisplayName);
        Assert.Empty(alice.Outgoing);
        Assert.Empty(bob.Incoming);
    }

    [Fact]
    public async Task AcceptAsync_DoesNotAllowRequesterToAcceptOwnRequest()
    {
        await using var db = CreateDatabase();
        var service = new FriendshipService(db);
        await service.SendRequestAsync("alice", "bob", CancellationToken.None);
        var requestId = await db.Friendships.Select(item => item.Id).SingleAsync();

        var error = await Assert.ThrowsAsync<FriendshipException>(
            () => service.AcceptAsync("alice", requestId, CancellationToken.None));

        Assert.Equal("Forbidden", error.Code);
    }

    [Fact]
    public async Task AcceptAsync_RejectsUserOutsideTheRequest()
    {
        await using var db = CreateDatabase();
        db.Users.Add(new ApplicationUser { Id = "mallory", UserName = "mallory@example.com", DisplayName = "Mallory" });
        await db.SaveChangesAsync();
        var service = new FriendshipService(db);
        await service.SendRequestAsync("alice", "bob", CancellationToken.None);
        var requestId = await db.Friendships.Select(item => item.Id).SingleAsync();

        var error = await Assert.ThrowsAsync<FriendshipException>(
            () => service.AcceptAsync("mallory", requestId, CancellationToken.None));

        Assert.Equal("Forbidden", error.Code);
    }

    [Fact]
    public async Task CancelAsync_MarksOutgoingRequestCancelled_AndAllowsLaterRequest()
    {
        await using var db = CreateDatabase();
        var service = new FriendshipService(db);
        await service.SendRequestAsync("alice", "bob", CancellationToken.None);
        var requestId = await db.Friendships.Select(item => item.Id).SingleAsync();

        await service.CancelAsync("alice", requestId, CancellationToken.None);
        await service.SendRequestAsync("bob", "alice", CancellationToken.None);

        Assert.Single(db.Friendships);
        Assert.Equal(FriendshipStatus.Pending, (await db.Friendships.SingleAsync()).Status);
        Assert.Equal("bob", (await db.Friendships.SingleAsync()).RequestedByUserId);
    }

    private static FootballTriviaDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<FootballTriviaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new FootballTriviaDbContext(options);
        db.Users.AddRange(
            new ApplicationUser { Id = "alice", UserName = "alice@example.com", Email = "alice@example.com", DisplayName = "Alice" },
            new ApplicationUser { Id = "bob", UserName = "bob@example.com", Email = "bob@example.com", DisplayName = "Bob" });
        db.SaveChanges();
        return db;
    }
}
