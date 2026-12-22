using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;

namespace SkiCenterSystem.Services
{
    public class DashboardSummary
    {
        public int ArrivalsToday { get; set; }
        public int DeparturesToday { get; set; }
        public int AvailableToday { get; set; }
        public int OccupiedToday { get; set; }
        public int ActiveBookings { get; set; }
        public int TotalUsableAccommodations { get; set; }
        public int PendingCompanyCustomers { get; set; }
        public int ApprovedCompanyCustomers { get; set; }
        public int AccommodationsNeedingCleaning { get; set; }
        public int ArrivalAttentionCount { get; set; }
        public int DepartureAttentionCount { get; set; }
    }

    public class DashboardSummaryService
    {
        private readonly SkiCenterDbContextFactory _contextFactory;

        public DashboardSummaryService()
        {
            _contextFactory = new SkiCenterDbContextFactory();
        }

        public async Task<DashboardSummary> GetReceptionSummaryAsync()
        {
            DateTime today = DateTime.Today;
            DateTime tomorrow = today.AddDays(1);

            await using SkiCenterDbContext context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            // Projektion: databasen räknar ut statistiken direkt.
            // Bara de färdiga siffrorna skickas tillbaka till appen.
            var accommodationCounts = await context.Accommodations
                .AsNoTracking()
                .GroupBy(a => 1)
                .Select(group => new
                {
                    TotalUsable = group.Count(a => a.IsActive && a.Status != "Ur drift"),
                    NeedsCleaning = group.Count(a => a.IsActive && a.Status == "Behöver städas")
                })
                .FirstOrDefaultAsync();

            var bookingCounts = await context.Bookings
                .AsNoTracking()
                .GroupBy(b => 1)
                .Select(group => new
                {
                    Arrivals = group.Count(b =>
                        b.CheckInDate >= today && b.CheckInDate < tomorrow && b.Status != "Avbokad"),
                    Departures = group.Count(b =>
                        b.CheckOutDate >= today && b.CheckOutDate < tomorrow && b.Status != "Avbokad"),
                    ArrivalAttention = group.Count(b =>
                        b.CheckInDate >= today && b.CheckInDate < tomorrow &&
                        b.Status == "Definitiv" && !b.CheckedInAt.HasValue && !b.CheckedOutAt.HasValue),
                    DepartureAttention = group.Count(b =>
                        b.CheckOutDate >= today && b.CheckOutDate < tomorrow &&
                        b.Status == "Definitiv" && b.CheckedInAt.HasValue && !b.CheckedOutAt.HasValue),
                    Active = group.Count(b =>
                        b.Status == "Definitiv" && b.CheckInDate < tomorrow && b.CheckOutDate > today)
                })
                .FirstOrDefaultAsync();

            // DISTINCT räknas separat för att säkerställa samma beläggningsregel.
            int occupied = await context.Bookings
                .AsNoTracking()
                .Where(b => b.CheckInDate < tomorrow && b.CheckOutDate > today &&
                            b.Status != "Avbokad" && b.AccommodationNumber != "")
                .Select(b => b.AccommodationNumber)
                .Distinct()
                .CountAsync();

            var companyCounts = await context.Customers
                .AsNoTracking()
                .GroupBy(c => 1)
                .Select(group => new
                {
                    Pending = group.Count(c => c.CustomerType == "Företagskund" && !c.IsApproved),
                    Approved = group.Count(c => c.CustomerType == "Företagskund" && c.IsApproved)
                })
                .FirstOrDefaultAsync();

            int totalUsable = accommodationCounts?.TotalUsable ?? 0;

            return new DashboardSummary
            {
                ArrivalsToday = bookingCounts?.Arrivals ?? 0,
                DeparturesToday = bookingCounts?.Departures ?? 0,
                AvailableToday = Math.Max(0, totalUsable - occupied),
                OccupiedToday = occupied,
                ActiveBookings = bookingCounts?.Active ?? 0,
                TotalUsableAccommodations = totalUsable,
                PendingCompanyCustomers = companyCounts?.Pending ?? 0,
                ApprovedCompanyCustomers = companyCounts?.Approved ?? 0,
                AccommodationsNeedingCleaning = accommodationCounts?.NeedsCleaning ?? 0,
                ArrivalAttentionCount = bookingCounts?.ArrivalAttention ?? 0,
                DepartureAttentionCount = bookingCounts?.DepartureAttention ?? 0
            };
        }
    }
}
