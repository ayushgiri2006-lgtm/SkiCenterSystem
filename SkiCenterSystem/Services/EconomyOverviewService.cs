using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;

namespace SkiCenterSystem.Services
{
    // Räknar ut siffrorna i ekonomiöversikten (betalt, obetalt och antal öppna poster).
    // Flyttad från DashboardView.EconomyOverview så att vyn inte känner till datalagret.
    public class EconomyOverviewService
    {
        public async Task<EconomyOverviewSummary> GetSummaryAsync()
        {
            await using var db = new SkiCenterDbContextFactory().CreateDbContext(Array.Empty<string>());

            var paymentsData = await db.Payments.AsNoTracking()
                .Select(p => new { p.BookingId, p.RentalId, p.SkiSchoolEnrollmentId, p.Status, p.Amount }).ToListAsync();
            var bookingsData = await db.Bookings.AsNoTracking().Where(b => b.Status == "Definitiv")
                .Select(b => new { b.BookingId, b.TotalPrice }).ToListAsync();

            // Betalt boendebelopp per bokning (utan skidshop och skidskola)
            decimal PaidForBooking(int bookingId) => paymentsData.Where(p =>
                p.BookingId == bookingId && !p.RentalId.HasValue && !p.SkiSchoolEnrollmentId.HasValue &&
                (p.Status == "Betald" || p.Status == "Delbetald")).Sum(p => p.Amount);

            return new EconomyOverviewSummary
            {
                Paid = paymentsData.Where(p => p.Status == "Betald" || p.Status == "Delbetald").Sum(p => p.Amount),
                OtherUnpaid = paymentsData.Where(p => p.Status == "Obetald" &&
                    (p.RentalId.HasValue || p.SkiSchoolEnrollmentId.HasValue || !p.BookingId.HasValue)).Sum(p => p.Amount),
                HousingUnpaid = bookingsData.Sum(b => Math.Max(0m, b.TotalPrice - PaidForBooking(b.BookingId))),
                RentalUnpaid = paymentsData.Where(p => p.Status == "Obetald" && p.RentalId.HasValue).Sum(p => p.Amount),
                SchoolUnpaid = paymentsData.Where(p => p.Status == "Obetald" &&
                    !p.RentalId.HasValue && p.SkiSchoolEnrollmentId.HasValue).Sum(p => p.Amount),
                HousingCount = bookingsData.Count(b => b.TotalPrice > PaidForBooking(b.BookingId)),
                OpenPaymentCount = paymentsData.Count(p => p.Status == "Obetald" &&
                    (p.RentalId.HasValue || p.SkiSchoolEnrollmentId.HasValue)),
                RentalUnpaidCount = paymentsData.Count(p => p.Status == "Obetald" && p.RentalId.HasValue),
                SchoolUnpaidCount = paymentsData.Count(p => p.Status == "Obetald" &&
                    !p.RentalId.HasValue && p.SkiSchoolEnrollmentId.HasValue)
            };
        }
    }

    // Färdiga siffror till ekonomiöversiktens kort
    public class EconomyOverviewSummary
    {
        public decimal Paid { get; set; }
        public decimal OtherUnpaid { get; set; }
        public decimal HousingUnpaid { get; set; }
        public decimal RentalUnpaid { get; set; }
        public decimal SchoolUnpaid { get; set; }
        public int HousingCount { get; set; }
        public int OpenPaymentCount { get; set; }
        public int RentalUnpaidCount { get; set; }
        public int SchoolUnpaidCount { get; set; }
    }
}