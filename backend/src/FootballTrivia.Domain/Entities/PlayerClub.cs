namespace FootballTrivia.Domain.Entities;

// A player can have multiple spells at the same club, so both years are part of the key.
public sealed class PlayerClub
{
    public int Id { get; set; }
    public int PlayerId { get; set; }
    public Player Player { get; set; } = null!;
    public int ClubId { get; set; }
    public Club Club { get; set; } = null!;
    public int? FromYear { get; set; }
    public int? ToYear { get; set; }
}
