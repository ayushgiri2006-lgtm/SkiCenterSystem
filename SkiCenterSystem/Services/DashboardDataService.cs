using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Services
{
    // Hämtar data till översiktssidorna i DashboardView.
    // Flyttad från vyn så att vyn inte känner till datalagret.
    public class DashboardDataService
    {
        private static SkiCenterDbContext CreateContext()
            => new SkiCenterDbContextFactory().CreateDbContext(Array.Empty<string>());

        // Siffrorna på skidshopens översikt. Bara antal som hämtats från databasen används.
        public async Task<SkiShopOverviewCounts> GetSkiShopOverviewCountsAsync(DateTime today)
        {
            await using var context = CreateContext();

            var rentals = await context.Rentals.AsNoTracking()
                .Where(r => r.Status == "Reserverad" || r.Status == "Uthyrd")
                .Select(r => new { r.Status, r.StartDate, r.EndDate })
                .ToListAsync();

            var equipmentStatus = await context.EquipmentItems.AsNoTracking()
                .Where(x => x.IsActive)
                .GroupBy(x => x.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToListAsync();

            return new SkiShopOverviewCounts
            {
                ReservationsToday = rentals.Count(x => x.Status == "Reserverad" && x.StartDate.Date == today),
                ToHandOut = rentals.Count(x => x.Status == "Reserverad" && x.StartDate.Date <= today && x.EndDate.Date > today),
                ReturningToday = rentals.Count(x => x.Status == "Uthyrd" && x.EndDate.Date == today),
                Overdue = rentals.Count(x => x.Status == "Uthyrd" && x.EndDate.Date < today),
                Available = equipmentStatus.Where(x => x.Status == "Tillgänglig").Sum(x => x.Count),
                Broken = equipmentStatus.Where(x => x.Status == "Trasig").Sum(x => x.Count)
            };
        }

        // Definitiva bokningar där gästen bor här idag (inte utcheckad). Filtreras i SQL.
        public async Task<List<Booking>> GetActiveBookingsTodayAsync()
        {
            DateTime today = DateTime.Today;
            DateTime tomorrow = today.AddDays(1);
            await using var context = CreateContext();

            return await context.Bookings
                .AsNoTracking()
                .AsSplitQuery()
                .Include(b => b.Customer)
                .Include(b => b.BookingItems)
                .Include(b => b.Payments)
                .Where(b =>
                    b.Status == "Definitiv" &&
                    b.CheckInDate < tomorrow &&
                    b.CheckOutDate > today &&
                    !b.CheckedOutAt.HasValue)
                .OrderByDescending(b => b.CheckedInAt.HasValue)
                .ThenBy(b => b.CustomerName)
                .ToListAsync();
        }

        // Aktiva boenden som inte är bokade idag. En SQL-fråga, inga bokningar läses in i minnet.
        public async Task<List<Accommodation>> GetAvailableAccommodationsTodayAsync()
        {
            DateTime today = DateTime.Today;
            DateTime tomorrow = today.AddDays(1);
            await using var context = CreateContext();

            return await context.Accommodations
                .AsNoTracking()
                .Include(a => a.AccommodationType)
                .Where(a =>
                    a.IsActive &&
                    a.Status != "Ur drift" &&
                    !context.Bookings.Any(b =>
                        b.AccommodationNumber == a.AccommodationNumber &&
                        b.AccommodationNumber != "" &&
                        b.CheckInDate < tomorrow &&
                        b.CheckOutDate > today &&
                        b.Status != "Avbokad" &&
                        !b.CheckedOutAt.HasValue))
                .OrderBy(a => a.AccommodationNumber)
                .ToListAsync();
        }

        // Uthyrningar med exemplar och utrustningstyp som startar inom perioden (till exklusivt)
        public async Task<List<Rental>> GetRentalsWithItemsStartingBetweenAsync(DateTime from, DateTime toExclusive)
        {
            await using var db = CreateContext();
            return await db.Rentals.AsNoTracking()
                .AsSplitQuery()
                .Include(r => r.RentalItems)
                    .ThenInclude(ri => ri.EquipmentItem)
                        .ThenInclude(e => e!.EquipmentType)
                .Where(r => r.StartDate >= from && r.StartDate < toExclusive)
                .ToListAsync();
        }
    }

    // Färdiga siffror till skidshopens översikt
    public class SkiShopOverviewCounts
    {
        public int ReservationsToday { get; set; }
        public int ToHandOut { get; set; }
        public int ReturningToday { get; set; }
        public int Overdue { get; set; }
        public int Available { get; set; }
        public int Broken { get; set; }
    }
}