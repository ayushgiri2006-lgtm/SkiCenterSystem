using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;

namespace SkiCenterSystem.Services
{
    /// <summary>
    /// Hämtar ett kurspris per deltagare från den befintliga tabellen Prices.
    /// Ingen bokning eller debitering utförs av denna tjänst.
    /// </summary>
    public static class SkiSchoolPriceService
    {
        public static async Task<decimal> GetCoursePriceAsync(
            SkiCenterDbContext db,
            string level,
            string bookingPeriod,
            DateTime courseStartDate,
            CancellationToken cancellationToken = default)
        {
            if (db == null) throw new ArgumentNullException(nameof(db));

            string code = level.Trim().ToLowerInvariant() switch
            {
                "grön" or "gron" => "SKISCHOOL_GROUP_GREEN",
                "blå" or "bla" => "SKISCHOOL_GROUP_BLUE",
                "röd" or "rod" => "SKISCHOOL_GROUP_RED",
                "svart" => "SKISCHOOL_GROUP_BLACK",
                "privat" or "privatlektion" => "SKISCHOOL_PRIVATE",
                _ => throw new InvalidOperationException("Okänd nivå för skidskolepriset.")
            };
            if (code == "SKISCHOOL_PRIVATE") bookingPeriod = "MonFri";
            else if (bookingPeriod != "MonWed" && bookingPeriod != "ThuFri")
                throw new InvalidOperationException("Välj kursperiod måndag–onsdag eller torsdag–fredag.");

            var candidates = await db.Prices.AsNoTracking()
                .Where(p => p.ServiceType == "SkiSchool" &&
                            p.ProductCode == code && p.BookingPeriod == bookingPeriod &&
                            p.IsActive && p.PriceList != null && p.PriceList.IsActive &&
                            p.ValidFrom <= courseStartDate.Date && p.ValidTo >= courseStartDate.Date &&
                            p.PriceList.ValidFrom <= courseStartDate.Date && p.PriceList.ValidTo >= courseStartDate.Date)
                .OrderByDescending(p => p.ValidFrom)
                .Select(p => p.Amount)
                .Take(2)
                .ToListAsync(cancellationToken);

            if (candidates.Count == 0)
                throw new InvalidOperationException("Inget aktivt skidskolepris hittades för vald nivå, period och datum.");
            if (candidates.Count > 1)
                throw new InvalidOperationException("Flera skidskolepriser matchar. Kontrollera prislistan innan bokning.");
            return candidates[0];
        }
    }
}
