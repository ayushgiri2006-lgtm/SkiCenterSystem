using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Services
{
    // Hämtar och uppdaterar betalningar för ekonomins betalningsvy.
    // Flyttad från DashboardView.EconomyPayments så att vyn inte känner till datalagret.
    public class EconomyPaymentService
    {
        private static SkiCenterDbContext CreateContext()
            => new SkiCenterDbContextFactory().CreateDbContext(Array.Empty<string>());

        // Alla betalningar med kund (via bokning, uthyrning eller skidskola), nyast först
        public async Task<List<Payment>> GetPaymentsWithCustomersAsync()
        {
            await using var context = CreateContext();
            return await context.Payments.AsNoTracking()
                .Include(p => p.Booking).ThenInclude(b => b!.Customer)
                .Include(p => p.Rental).ThenInclude(r => r!.Customer)
                .Include(p => p.SkiSchoolEnrollment).ThenInclude(e => e!.Customer)
                .OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.PaymentId)
                .ToListAsync();
        }

        // Bokningar som inte är avbokade eller preliminära (för att visa kvarvarande boendeskuld)
        public async Task<List<Booking>> GetActiveBookingsAsync()
        {
            await using var context = CreateContext();
            return await context.Bookings.AsNoTracking().Include(b => b.Customer)
                .Where(b => b.Status != "Avbokad" && b.Status != "Preliminär")
                .ToListAsync();
        }

        // En betalningspost, eller null om den inte finns
        public async Task<Payment?> GetPaymentByIdAsync(int paymentId)
        {
            await using var db = CreateContext();
            return await db.Payments.AsNoTracking().SingleOrDefaultAsync(p => p.PaymentId == paymentId);
        }

        // Återstående belopp för bokningen, uthyrningen eller skidskolan som betalningen hör till.
        // Returnerar null om det inte går att räkna ut.
        public async Task<decimal?> GetRemainingBalanceAsync(Payment payment)
        {
            await using var db = CreateContext();

            if (payment.BookingId.HasValue && !payment.RentalId.HasValue && !payment.SkiSchoolEnrollmentId.HasValue)
            {
                var booking = await db.Bookings.AsNoTracking().SingleOrDefaultAsync(b => b.BookingId == payment.BookingId);
                if (booking == null) return null;
                var paid = await db.Payments.AsNoTracking()
                    .Where(p => p.BookingId == booking.BookingId && p.RentalId == null && p.SkiSchoolEnrollmentId == null &&
                                (p.Status == "Betald" || p.Status == "Delbetald"))
                    .SumAsync(p => (decimal?)p.Amount) ?? 0m;
                return Math.Max(0m, booking.TotalPrice - paid);
            }
            if (payment.RentalId.HasValue)
            {
                var rental = await db.Rentals.AsNoTracking().SingleOrDefaultAsync(r => r.RentalId == payment.RentalId);
                if (rental == null) return null;
                var paid = await db.Payments.AsNoTracking().Where(p => p.RentalId == rental.RentalId &&
                    (p.Status == "Betald" || p.Status == "Delbetald"))
                    .SumAsync(p => (decimal?)p.Amount) ?? 0m;
                return Math.Max(0m, rental.TotalPrice - paid);
            }
            if (payment.SkiSchoolEnrollmentId.HasValue)
            {
                var enrollment = await db.SkiSchoolEnrollments.AsNoTracking()
                    .SingleOrDefaultAsync(e => e.SkiSchoolEnrollmentId == payment.SkiSchoolEnrollmentId);
                if (enrollment == null) return null;
                var paid = await db.Payments.AsNoTracking().Where(p => p.SkiSchoolEnrollmentId == enrollment.SkiSchoolEnrollmentId &&
                    (p.Status == "Betald" || p.Status == "Delbetald"))
                    .SumAsync(p => (decimal?)p.Amount) ?? 0m;
                return Math.Max(0m, enrollment.CoursePrice - paid);
            }
            return null;
        }

        // Skidshop har en obetald post skapad vid utlämning. Uppdatera den,
        // skapa aldrig en extra betalningspost för samma mottagna belopp.
        public async Task MarkRentalPaidAsync(int paymentId, string method)
        {
            if (method != "Kort" && method != "Kontant") throw new InvalidOperationException("Välj Kort eller Kontant.");
            await using var db = CreateContext();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var p = await db.Payments.SingleOrDefaultAsync(x => x.PaymentId == paymentId && x.RentalId != null)
                ?? throw new InvalidOperationException("Uthyrningsbetalningen hittades inte.");
            if (p.Status != "Obetald") throw new InvalidOperationException("Posten är inte längre obetald.");
            var rental = await db.Rentals.AsNoTracking().SingleOrDefaultAsync(x => x.RentalId == p.RentalId)
                ?? throw new InvalidOperationException("Uthyrningen finns inte.");
            if (rental.Status == "Avbokad" || rental.Status == "Reserverad")
                throw new InvalidOperationException("En avbokad eller ännu inte utlämnad uthyrning får inte markeras som betald här.");
            var siblings = await db.Payments.AsNoTracking().Where(x => x.RentalId == p.RentalId && x.PaymentId != p.PaymentId).ToListAsync();
            if (siblings.Any(x => x.Status == "Betald" || x.Status == "Delbetald"))
                throw new InvalidOperationException("Det finns redan andra betalningar för uthyrningen. Kontrollera dessa först.");
            if (p.Amount != rental.TotalPrice)
                throw new InvalidOperationException("Betalningspostens belopp skiljer sig från uthyrningens totalpris. Kontrollera manuellt.");
            string original = p.PaymentMethod;
            p.Status = "Betald"; p.PaymentMethod = method; p.PaymentDate = DateTime.Now;
            p.Comment = ((p.Comment ?? "") + " Ursprungligt betalsätt: " + original + ". Betalning bekräftad av Ekonomi i externt kassasystem.").Trim();
            await db.SaveChangesAsync(); await tx.CommitAsync();
        }
    }
}