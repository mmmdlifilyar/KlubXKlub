namespace FootballTrivia.Application.Friends;

public sealed class FriendshipException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
