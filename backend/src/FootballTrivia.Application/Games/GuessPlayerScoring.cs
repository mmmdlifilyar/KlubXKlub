namespace FootballTrivia.Application.Games;

public static class GuessPlayerScoring
{
    public const int DefaultRevealSeconds = 10;
    public const int MultiplayerRounds = 3;

    public const int MaximumPoints = 5;

    public static int PointsForRevealedClubs(int revealedClubCount) =>
        revealedClubCount <= 0 ? 0 : Math.Max(1, MaximumPoints - revealedClubCount + 1);
}
