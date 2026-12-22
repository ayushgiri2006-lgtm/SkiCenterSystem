using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;

namespace SkiCenterSystem.Services
{
    // Hämtar betalningar och definitiva bokningar till ekonomirapporterna.
    // Flyttad från DashboardView.EconomyReports så att vyn inte känner till datalagret.
    public class EconomyReportService
    {
        public async Task<EconomyReportData> LoadAsync()
        {
            await using var db = new SkiCenterDbContextFactory().CreateDbContext(Array.Empty<string>());

            var data = new EconomyReportData();

            // Alla betalningsposter (bara de fält som rapporterna behöver)
            data.Payments = await db.Payments.AsNoTracking()
                .Select(p => new EconomyReportPayment
                {
                    Status = p.Status,
                    Amount = p.Amount,
                    PaymentDate = p.PaymentDate,
                    RentalId = p.RentalId,
                    SkiSchoolEnrollmentId = p.SkiSchoolEnrollmentId,
                    BookingId = p.BookingId
                }).ToListAsync();

            // Definitiva boendebokningar med totalpris
            data.Bookings = await db.Bookings.AsNoTracking()
                .Where(b => b.Status == "Definitiv")
                .Select(b => new EconomyReportBooking { BookingId = b.BookingId, TotalPrice = b.TotalPrice })
                .ToListAsync();

            return data;
        }
    }

    public class EconomyReportData
    {
        public List<EconomyReportPayment> Payments { get; set; } = new();
        public List<EconomyReportBooking> Bookings { get; set; } = new();
    }

    public class EconomyReportPayment
    {
        public string Status { get; set; } = "";
        public decimal Amount { get; set; }
        public DateTime? PaymentDate { get; set; }
        public int? RentalId { get; set; }
        public int? SkiSchoolEnrollmentId { get; set; }
        public int? BookingId { get; set; }
    }

    public class EconomyReportBooking
    {
        public int BookingId { get; set; }
        public decimal TotalPrice { get; set; }
    }
}