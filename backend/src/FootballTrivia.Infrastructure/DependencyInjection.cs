using FootballTrivia.Infrastructure.Persistence;
using FootballTrivia.Application.Abstractions;
using FootballTrivia.Infrastructure.Catalog;
using FootballTrivia.Infrastructure.Games;
using FootballTrivia.Infrastructure.Friends;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FootballTrivia.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("FootballTrivia")
            ?? throw new InvalidOperationException("Connection string 'FootballTrivia' is missing.");

        services.AddDbContext<FootballTriviaDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<ICatalogQueryService, CatalogQueryService>();
        services.AddScoped<IGameAnswerValidator, GameAnswerValidator>();
        services.AddScoped<IGameMode, ClubPairGameMode>();
        services.AddScoped<IGameMode, SurvivalGameMode>();
        services.AddScoped<IGameMode, GuessPlayerGameMode>();
        services.AddSingleton<IGameStateStore, GameStateStore>();
        services.AddScoped<IFriendshipService, FriendshipService>();
        return services;
    }
}
