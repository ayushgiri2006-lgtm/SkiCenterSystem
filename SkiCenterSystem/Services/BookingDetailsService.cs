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
    // Hämtar och uppdaterar data för bokningsdetaljerna (boende, in-/utcheckning, betalningar och e-post).
    // Flyttad från BookingDetailsView så att vyn inte känner till datalagret.
    public class BookingDetailsService
    {
        private static SkiCenterDbContext CreateContext()
            => new SkiCenterDbContextFactory().CreateDbContext(Array.Empty<string>());

        // ---------- Byte av boende ----------

        // Upptagna boenden under perioden (andra bokningar) och boenden som rymmer gästerna
        public async Task<BookingDetailsAccommodationData> GetAccommodationChangeDataAsync(
            int bookingId, DateTime from, DateTime until, int guests)
        {
            await using var db = CreateContext();
            var data = new BookingDetailsAccommodationData();
            data.TakenIds = await db.BookingItems.AsNoTracking()
                .Where(item => item.AccommodationId.HasValue &&
                    item.BookingId != bookingId &&
                    item.Status != "Avbokad" && item.StartDate < until && item.EndDate > from)
                .Select(item => item.AccommodationId!.Value).Distinct().ToListAsync();
            data.Accommodations = await db.Accommodations.AsNoTracking()
                .Include(a => a.AccommodationType)
                .Where(a => a.IsActive && a.Status == "Tillgänglig" && a.Capacity >= guests)
                .OrderBy(a => a.AccommodationNumber).ToListAsync();
            return data;
        }

        // ---------- In-/utcheckning ----------

        // Bokningen som den ser ut i databasen just nu
        public async Task<Booking?> GetBookingAsync(int bookingId)
        {
            await using var db = CreateContext();
            return await db.Bookings.AsNoTracking()
                .FirstOrDefaultAsync(b => b.BookingId == bookingId);
        }

        // Obetalda kostnader vid utcheckning (boende, skidshop "På rummet" och skidskola).
        // Tom lista betyder att inget är obetalt.
        public async Task<List<(string Description, decimal Amount)>> GetUnpaidCheckoutRowsAsync(
            int bookingId, decimal totalPrice, string accommodationNumber)
        {
            await using var db = CreateContext();
            var unpaidRows = new List<(string Description, decimal Amount)>();

            decimal lodgingPaid = await db.Payments.AsNoTracking()
                .Where(p => p.BookingId == bookingId && p.RentalId == null && p.SkiSchoolEnrollmentId == null &&
                       (p.Status == "Betald" || p.Status == "Delbetald"))
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;
            decimal lodgingDue = Math.Max(0m, totalPrice - lodgingPaid);

            // Ta endast med OBETALDA skidshopsposter som lagts på rummet
            var unpaidShopPayments = await db.Payments.AsNoTracking()
                .Where(p => p.BookingId == bookingId && p.RentalId != null &&
                       p.PaymentMethod == "På rummet" && p.Status != "Betald" &&
                       p.Status != "Återbetald")
                .Select(p => new { p.RentalId, p.Amount })
                .ToListAsync();
            decimal shopDue = unpaidShopPayments.Sum(p => p.Amount);

            var unpaidSchoolPayments = await db.Payments.AsNoTracking()
                .Where(p => p.BookingId == bookingId && p.SkiSchoolEnrollmentId != null &&
                            p.Status != "Betald" && p.Status != "Återbetald")
                .Select(p => new { p.Amount, ParticipantName = p.SkiSchoolEnrollment!.ParticipantName })
                .ToListAsync();
            decimal schoolDue = unpaidSchoolPayments.Sum(p => p.Amount);

            if (lodgingDue <= 0.009m && shopDue <= 0.009m && schoolDue <= 0.009m)
                return unpaidRows;

            if (lodgingDue > 0.009m)
                unpaidRows.Add(($"Boende ({accommodationNumber})", lodgingDue));

            var rentalIds = unpaidShopPayments
                .Where(p => p.RentalId.HasValue)
                .Select(p => p.RentalId!.Value)
                .Distinct().ToArray();

            if (rentalIds.Length > 0)
            {
                // En enda databasfråga för alla obetalda uthyrningars exemplar
                var items = await db.RentalItems.AsNoTracking()
                    .Where(ri => rentalIds.Contains(ri.RentalId))
                    .Select(ri => new
                    {
                        ri.RentalId,
                        Number = ri.EquipmentItem.ItemNumber,
                        Category = ri.EquipmentItem.EquipmentType.Name,
                        Size = ri.EquipmentItem.Size
                    })
                    .ToListAsync();

                var descriptions = items.GroupBy(i => i.RentalId)
                    .ToDictionary(g => g.Key, g => string.Join(" · ", g.Select(i =>
                        $"{i.Category} ({i.Number}{(string.IsNullOrWhiteSpace(i.Size) ? "" : ", " + i.Size)})")));

                foreach (var group in unpaidShopPayments.GroupBy(p => p.RentalId!.Value))
                {
                    string description = descriptions.TryGetValue(group.Key, out var equipmentName)
                        ? equipmentName : $"Skidshop – uthyrning {group.Key}";
                    unpaidRows.Add((description, group.Sum(p => p.Amount)));
                }
            }

            foreach (var schoolPayment in unpaidSchoolPayments)
                unpaidRows.Add(($"Skidskola – {schoolPayment.ParticipantName}", schoolPayment.Amount));

            return unpaidRows;
        }

        // ---------- Betalningar ----------

        // Betalt för boendet (utan skidshop och skidskola)
        public async Task<decimal> GetAccommodationPaidAmountAsync(int bookingId)
        {
            await using var db = CreateContext();
            return await db.Payments.AsNoTracking()
                .Where(p => p.BookingId == bookingId &&
                            p.RentalId == null && p.SkiSchoolEnrollmentId == null && (p.Status == "Betald" || p.Status == "Delbetald"))
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;
        }

        // Alla betalningar på bokningen (för den gemensamma lägesbilden)
        public async Task<List<BookingDetailsPaymentInfo>> GetBookingPaymentRowsAsync(int bookingId)
        {
            await using var db = CreateContext();
            return await db.Payments.AsNoTracking()
                .Where(p => p.BookingId == bookingId)
                .Select(p => new BookingDetailsPaymentInfo
                {
                    RentalId = p.RentalId,
                    SkiSchoolEnrollmentId = p.SkiSchoolEnrollmentId,
                    Amount = p.Amount,
                    Status = p.Status
                })
                .ToListAsync();
        }

        // Skidshopsbetalningar som hör till bokningen
        public async Task<List<BookingDetailsShopPayment>> GetRoomSkiShopPaymentsAsync(int bookingId)
        {
            await using var db = CreateContext();
            return await db.Payments.AsNoTracking()
                .Where(p => p.BookingId == bookingId && p.RentalId != null)
                .Select(p => new BookingDetailsShopPayment
                {
                    PaymentId = p.PaymentId,
                    RentalId = p.RentalId,
                    Amount = p.Amount,
                    Status = p.Status,
                    PaymentMethod = p.PaymentMethod,
                    RentalNumber = p.Rental != null ? p.Rental.RentalNumber : "",
                    StartDate = p.Rental != null ? p.Rental.StartDate : (DateTime?)null,
                    EndDate = p.Rental != null ? p.Rental.EndDate : (DateTime?)null
                }).OrderBy(x => x.PaymentId).ToListAsync();
        }

        // Fysiska exemplar i uthyrningarna (visas i receptionen)
        public async Task<List<BookingDetailsEquipmentLine>> GetRentalEquipmentLinesAsync(int[] rentalIds)
        {
            await using var db = CreateContext();
            return await db.RentalItems.AsNoTracking()
                .Where(ri => rentalIds.Contains(ri.RentalId))
                .OrderBy(ri => ri.RentalItemId)
                .Select(ri => new BookingDetailsEquipmentLine
                {
                    RentalId = ri.RentalId,
                    Number = ri.EquipmentItem.ItemNumber,
                    Category = ri.EquipmentItem.EquipmentType.Name,
                    Size = ri.EquipmentItem.Size
                })
                .ToListAsync();
        }

        // Skidskolebetalningar som hör till bokningen
        public async Task<List<BookingDetailsSchoolPayment>> GetSkiSchoolRoomPaymentsAsync(int bookingId)
        {
            await using var db = CreateContext();
            return await db.Payments.AsNoTracking()
                .Where(p => p.BookingId == bookingId && p.SkiSchoolEnrollmentId != null)
                .OrderBy(p => p.PaymentId)
                .Select(p => new BookingDetailsSchoolPayment
                {
                    PaymentId = p.PaymentId,
                    ParticipantName = p.SkiSchoolEnrollment!.ParticipantName,
                    CourseName = p.SkiSchoolEnrollment!.SkiSchoolCourse!.SkiLesson!.Name,
                    Amount = p.Amount,
                    Status = p.Status
                }).ToListAsync();
        }

        // Receptionen bekräftar en obetald skidskoleavgift (betald i extern kassa)
        public async Task ConfirmSkiSchoolRoomPaymentAsync(int paymentId, int bookingId)
        {
            await using var db = CreateContext();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var payment = await db.Payments.SingleOrDefaultAsync(p =>
                p.PaymentId == paymentId && p.BookingId == bookingId && p.SkiSchoolEnrollmentId != null);
            if (payment == null || payment.Status != "Obetald")
                throw new InvalidOperationException("Betalningen är redan hanterad eller har ändrats.");
            payment.Status = "Betald";
            payment.PaymentDate = DateTime.Now;
            payment.Comment = (payment.Comment ?? "") + " | Betalning bekräftad i receptionen (extern kassa).";
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }

        // Receptionen bekräftar en obetald skidshopspost "På rummet" (betald i extern kassa)
        public async Task ConfirmSkiShopRoomPaymentAsync(int paymentId, int bookingId)
        {
            await using var db = CreateContext();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var payment = await db.Payments.SingleOrDefaultAsync(p =>
                p.PaymentId == paymentId && p.BookingId == bookingId && p.RentalId != null);
            if (payment == null || payment.Status != "Obetald" || payment.PaymentMethod != "På rummet")
                throw new InvalidOperationException("Betalningsposten har ändrats eller är redan hanterad.");
            payment.Status = "Betald";
            payment.PaymentDate = DateTime.Now;
            payment.Comment = (payment.Comment ?? "") +
                " | Registrerad som betald av receptionen efter kontroll i externt kassasystem.";
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }

        // ---------- E-post ----------

        // Bokningens e-posthistorik, nyast först
        public async Task<List<BookingEmailLog>> GetEmailLogsAsync(int bookingId)
        {
            await using var db = CreateContext();
            return await db.BookingEmailLogs.AsNoTracking()
                .Where(x => x.BookingId == bookingId)
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync();
        }

        // Förbereder ett nytt utskick av ett misslyckat mejl.
        // Kundens e-post sätts till den ursprungliga adressen i loggen.
        public async Task<(Booking Booking, Customer Customer)> PrepareEmailRetryAsync(int emailLogId, int bookingId)
        {
            await using var db = CreateContext();

            var log = await db.BookingEmailLogs.AsNoTracking()
                .FirstOrDefaultAsync(x => x.BookingEmailLogId == emailLogId &&
                                          x.BookingId == bookingId &&
                                          x.Status == "Misslyckat");
            if (log == null)
                throw new InvalidOperationException("Det valda utskicket är inte längre markerat som misslyckat.");

            var currentBooking = await db.Bookings.AsNoTracking()
                .Include(x => x.BookingItems)
                .FirstOrDefaultAsync(x => x.BookingId == bookingId);
            if (currentBooking == null)
                throw new InvalidOperationException("Bokningen finns inte kvar.");

            var customer = await db.Customers.AsNoTracking()
                .FirstOrDefaultAsync(x => x.CustomerId == currentBooking.CustomerId);
            if (customer == null)
                throw new InvalidOperationException("Kunden finns inte kvar.");

            customer.Email = log.RecipientEmail;
            return (currentBooking, customer);
        }
    }

    public class BookingDetailsAccommodationData
    {
        public List<int> TakenIds { get; set; } = new();
        public List<Accommodation> Accommodations { get; set; } = new();
    }

    public class BookingDetailsPaymentInfo
    {
        public int? RentalId { get; set; }
        public int? SkiSchoolEnrollmentId { get; set; }
        public decimal Amount { get; set; }
        public string Status { get; set; } = "";
    }

    public class BookingDetailsShopPayment
    {
        public int PaymentId { get; set; }
        public int? RentalId { get; set; }
        public decimal Amount { get; set; }
        public string Status { get; set; } = "";
        public string PaymentMethod { get; set; } = "";
        public string RentalNumber { get; set; } = "";
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
    }

    public class BookingDetailsEquipmentLine
    {
        public int RentalId { get; set; }
        public string Number { get; set; } = "";
        public string Category { get; set; } = "";
        public string Size { get; set; } = "";
    }

    public class BookingDetailsSchoolPayment
    {
        public int PaymentId { get; set; }
        public string ParticipantName { get; set; } = "";
        public string CourseName { get; set; } = "";
        public decimal Amount { get; set; }
        public string Status { get; set; } = "";
    }
}