using System;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace SkiCenterSystem.Database
{
    public class SkiCenterDbContextFactory
        : IDesignTimeDbContextFactory<SkiCenterDbContext>
    {
        public SkiCenterDbContext CreateDbContext(string[] args)
        {
            var optionsBuilder =
                new DbContextOptionsBuilder<SkiCenterDbContext>();

            optionsBuilder.UseSqlServer(
                @"Server=(localdb)\MSSQLLocalDB;" +
                @"Database=SkiCenterDb;" +
                @"Trusted_Connection=True;" +
                @"TrustServerCertificate=True;");

#if DEBUG
            // Tillfällig diagnostik. Påverkar inte data eller SQL-frågornas logik.
            // Visar när anslutningar och kommandon startar och avslutas.
            // SensitiveDataLogging är avstängt: parametervärden loggas inte.
            optionsBuilder.LogTo(
                message => Debug.WriteLine("[SKICENTER-EF] " + message),
                new[]
                {
                    RelationalEventId.ConnectionOpening,
                    RelationalEventId.ConnectionOpened,
                    RelationalEventId.ConnectionError,
                    RelationalEventId.CommandExecuting,
                    RelationalEventId.CommandExecuted,
                    RelationalEventId.CommandError
                },
                LogLevel.Debug);
#endif

            return new SkiCenterDbContext(optionsBuilder.Options);
        }
    }
}
