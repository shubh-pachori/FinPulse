using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinPulse.Infrastructure.Data
{
    public static class DbInitializer
    {
        public static async Task InitializeAsync(IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<FinPulseDbContext>();

            try
            {
                // Verify if tables are already created by checking if we can query users
                await context.Database.ExecuteSqlRawAsync("SELECT 1 FROM pg_tables WHERE tablename = 'users';");
                Console.WriteLine("Database tables already initialized.");
            }
            catch
            {
                Console.WriteLine("Tables not found. Initializing database schema from init.sql...");
                try
                {
                    // Attempt to read the script from the scratch directory
                    string sqlPath = "/Users/shubh/.gemini/antigravity/scratch/finpulse/db-init/init.sql";
                    if (!File.Exists(sqlPath))
                    {
                        // Try fallback path relative to the solution run dir
                        sqlPath = Path.Combine(AppContext.BaseDirectory, "db-init", "init.sql");
                    }

                    if (File.Exists(sqlPath))
                    {
                        var sql = await File.ReadAllTextAsync(sqlPath);
                        await context.Database.ExecuteSqlRawAsync(sql);
                        Console.WriteLine("Database schema initialized successfully.");
                    }
                    else
                    {
                        Console.WriteLine($"Warning: db-init script not found at {sqlPath}. Ensure tables are created manually.");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error executing init.sql: {ex.Message}");
                }
            }
        }
    }
}
