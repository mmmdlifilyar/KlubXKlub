namespace FootballTrivia.Domain.Entities;

public sealed class Club
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? LogoUrl { get; set; }
    public string? LogoAttribution { get; set; }
    public string? LogoSourceUrl { get; set; }
    public string? Country { get; set; }
    public string SearchName { get; set; } = string.Empty;
    public string? LeagueId { get; set; }
    public League? League { get; set; }
    public bool IsSeniorTeam { get; set; } = true;
    public bool IsTopClub { get; set; }
    public int? TopClubOrder { get; set; }
    public ICollection<PlayerClub> Players { get; set; } = new List<PlayerClub>();
}
