namespace FootballTrivia.Application.Games;

/// <summary>Authoritative catalogue of the game modes supported by the application.</summary>
public static class GameRegistry
{
    public static IReadOnlyList<GameGroupDefinition> All { get; } =
    [
        new("shared-player", "Ortaq futbolçunu tap", "İki klub arasında ortaq futbolçunu tap.",
            [new("Classic", "Klub cütü", "İki oyunçu klub seçir.", false, true, ["pointsToWin", "clubSelectionSeconds", "answerSeconds", "league"]),
             new("Random5", "Təsadüfi 5 klub", "Təqdim olunan beş klubdan seçin.", false, true, ["pointsToWin", "clubSelectionSeconds", "answerSeconds", "league"]),
             new("Survival", "Sağ qalma", "Səhv cavaba qədər xal topla.", true, false, ["league"])]),
        new("guess-player", "Futbolçunu tap", "Sistem təsadüfi futbolçu seçir; klublarını görüb adını tap.",
            [new("GuessPlayerSolo", "Tək oyna", "Öz xalını topla.", true, false, ["revealSeconds", "league"]),
             new("GuessPlayer", "Otaqda iki nəfər", "Dostunla eyni anda təxmin et.", false, true, ["revealSeconds", "answerSeconds", "league"])])
    ];

    public static GameDefinition Find(string id) => All.SelectMany(x => x.Modes).FirstOrDefault(x => x.Id == id)
        ?? throw new ArgumentException("Seçilmiş oyun rejimi mövcud deyil.", nameof(id));

    public static void EnsureAllowed(string id, bool multiplayer)
    {
        var mode = Find(id);
        if (multiplayer ? !mode.SupportsMultiplayer : !mode.SupportsSolo)
            throw new ArgumentException("Bu oyun rejimi seçilmiş oyun növündə dəstəklənmir.", nameof(id));
    }
}

public sealed record GameDefinition(string Id, string Title, string Description, bool SupportsSolo,
    bool SupportsMultiplayer, IReadOnlyList<string> Settings);
public sealed record GameGroupDefinition(string Id, string Title, string Description, IReadOnlyList<GameDefinition> Modes);
