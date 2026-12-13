namespace FootballTrivia.Domain.Entities;

public sealed class League
{
    public string Id { get; set; } = string.Empty;
    public string? SourceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public bool IsTopFive { get; set; }
    public int? Rank { get; set; }
    public ICollection<Club> Clubs { get; set; } = new List<Club>();
}
