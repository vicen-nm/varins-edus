using Microsoft.EntityFrameworkCore;
using VarinsEdu.Domain.Common;
using VarinsEdu.Infrastructure.Persistence;
using VarinsEdu.Infrastructure.Seeding;

namespace VarinsEdu.Api.Seeding;

// Runs once, when the application starts: first the migrations (only when configured), then the seed.
public class SeedHostedService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<SeedHostedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();

        // Off by default: in development migrations are applied by hand with dotnet ef.
        if (configuration.GetValue<bool>("Database:MigrateOnStartup"))
        {
            var dbOptions = scope.ServiceProvider.GetRequiredService<DbContextOptions<AppDbContext>>();

            // A system task: it works with platform-wide scope, like the seeder.
            await using var db = new AppDbContext(dbOptions, new PlatformTenant());
            await db.Database.MigrateAsync(cancellationToken);

            logger.LogInformation("Database migrations applied.");
        }

        var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();
        await seeder.SeedAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
