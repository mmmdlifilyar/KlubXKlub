namespace FootballTrivia.Application.Games;

public enum AnswerValidationStatus
{
    Valid,
    ClubsMustBeDifferent,
    ClubNotFound,
    PlayerNotFound,
    PlayerDidNotPlayForBothClubs,
    PlayerAlreadyUsed,
    AmbiguousAnswer
}
