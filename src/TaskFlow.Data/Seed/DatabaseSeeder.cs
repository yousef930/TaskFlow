using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TaskFlow.Data.Context;

namespace TaskFlow.Data.Seed;

public static class DatabaseSeeder
{
    public static readonly string[] SystemRoles = { "Admin", "User" };

    public static async Task InitializeAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var services = scope.ServiceProvider;
        var logger = services.GetRequiredService<ILogger<TaskFlowDbContext>>();
        var context = services.GetRequiredService<TaskFlowDbContext>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

        if (context.Database.IsSqlServer())
        {
            logger.LogInformation("Applying EF Core SQL Server migrations...");
            await context.Database.MigrateAsync();
        }
        else if (context.Database.IsSqlite())
        {
            logger.LogInformation("Ensuring local SQLite development database schema exists...");
            await context.Database.EnsureCreatedAsync();
            await context.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys = ON;");
        }
        else
        {
            await context.Database.EnsureCreatedAsync();
        }

        foreach (var roleName in SystemRoles)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                await roleManager.CreateAsync(new IdentityRole(roleName));
            }
        }
    }
}
