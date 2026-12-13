using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace FootballTrivia.Infrastructure.Persistence;

public sealed class FootballTriviaDbContextFactory : IDesignTimeDbContextFactory<FootballTriviaDbContext>
{
    public FootballTriviaDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__FootballTrivia");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            var configuration = new ConfigurationBuilder()
                .AddUserSecrets<FootballTriviaDbContextFactory>(optional: true)
                .Build();
            connectionString = configuration.GetConnectionString("FootballTrivia");
        }
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Connection string 'FootballTrivia' is missing. Set it in User Secrets or ConnectionStrings__FootballTrivia.");
        var options = new DbContextOptionsBuilder<FootballTriviaDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        return new FootballTriviaDbContext(options);
    }
}
