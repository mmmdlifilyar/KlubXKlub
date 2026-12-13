namespace FootballTrivia.Domain.Entities;

public sealed class Player
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Nationality { get; set; }
    public string? PhotoUrl { get; set; }
    public string? PhotoAttribution { get; set; }
    public string? PhotoSourceUrl { get; set; }
    public string? SearchAliases { get; set; }
    public string SearchName { get; set; } = string.Empty;
    public long? MarketValue { get; set; }
    public ICollection<PlayerClub> Clubs { get; set; } = new List<PlayerClub>();
}
