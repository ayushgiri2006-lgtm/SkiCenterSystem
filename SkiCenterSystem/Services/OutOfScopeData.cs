using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;

namespace SkiCenterSystem.Services
{
    // Avgränsning (TF-4-28): camping ingår inte i systemet.
    // Campingplatserna inaktiveras i stället för att raderas,
    // eftersom DatabaseSeeder räknar dem vid start (210 boenden).
    internal static class OutOfScopeData
    {
        public static async Task HideCampingAsync()
        {
            try
            {
                await using SkiCenterDbContext db =
                    new SkiCenterDbContextFactory().CreateDbContext(Array.Empty<string>());

                var camping = await db.Accommodations
                    .Where(a => a.IsActive &&
                                (a.AccommodationNumber.StartsWith("Camp") ||
                                 a.AccommodationType!.Name == "Camping"))
                    .ToListAsync();

                if (camping.Count == 0) return;

                foreach (var place in camping)
                    place.IsActive = false;

                await db.SaveChangesAsync();
            }
            catch
            {
                // Programmet ska starta även om detta misslyckas.
            }
        }
    }
}