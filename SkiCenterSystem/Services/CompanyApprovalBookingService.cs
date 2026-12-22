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
    /// <summary>
    /// Godkänner företaget och försöker bekräfta dess preliminära boendebokningar
    /// i EN databastransaktion. Redan avtalade priser ändras aldrig.
    /// </summary>
    public sealed class CompanyApprovalBookingService
    {
        private readonly SkiCenterDbContextFactory factory = new();

        public sealed class ApprovalResult
        {
            public int Confirmed { get; set; }
            public List<string> Skipped { get; } = new();

            // TF-4-13: vilka bokningar som blev definitiva, så att de kan få ett nytt utskick.
            public List<int> ConfirmedBookingIds { get; } = new();
        }

        public async Task<ApprovalResult> ApproveAndConfirmAsync(Customer edited)
        {
            if (edited.CustomerId <= 0 || edited.CustomerType != "Företagskund")
                throw new InvalidOperationException("En giltig företagskund måste väljas.");
            if (edited.CreditLimit < 0 || edited.Discount < 0 || edited.Discount > 100)
                throw new InvalidOperationException("Ogiltig rabatt eller kreditgräns.");

            await using var db = factory.CreateDbContext(Array.Empty<string>());
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            var customer = await db.Customers.FirstOrDefaultAsync(c => c.CustomerId == edited.CustomerId);
            if (customer == null)
                throw new InvalidOperationException("Företagskunden finns inte längre.");
            if (customer.CustomerType != "Företagskund")
                throw new InvalidOperationException("Kundtypen har ändrats. Ladda om kunden.");

            customer.Name = edited.Name;
            customer.OrganizationNumber = edited.OrganizationNumber;
            customer.Phone = edited.Phone;
            customer.Email = edited.Email;
            customer.Address = edited.Address;
            customer.Discount = edited.Discount;
            customer.CreditLimit = edited.CreditLimit;
            customer.Comment = edited.Comment;
            customer.IsApproved = true;
            customer.UpdatedAt = DateTime.Now;

            var bookings = await db.Bookings
                .Include(b => b.BookingItems)
                .Include(b => b.Payments)
                .Where(b => b.CustomerId == customer.CustomerId && b.Status != "Avbokad")
                .OrderBy(b => b.CreatedAt)
                .ThenBy(b => b.BookingId)
                .ToListAsync();

            decimal usedCredit = bookings.Where(b => b.Status == "Definitiv")
                .Sum(b => Math.Max(0m, b.TotalPrice - PaidForAccommodation(b)));

            var pending = bookings.Where(b => b.Status == "Preliminär").ToList();
            var result = new ApprovalResult();
            var newlyConfirmed = new List<(int AccommodationId, DateTime Start, DateTime End)>();
            foreach (var booking in pending)
            {
                var item = booking.BookingItems.FirstOrDefault(i => i.ServiceType == "Accommodation" && i.AccommodationId.HasValue);
                if (item == null)
                {
                    result.Skipped.Add($"{booking.BookingNumber}: ingen kopplad boendepost.");
                    continue;
                }
                if (booking.CheckedInAt.HasValue || booking.CheckedOutAt.HasValue ||
                    booking.CheckInDate.Date < DateTime.Today || booking.CheckOutDate <= booking.CheckInDate)
                {
                    result.Skipped.Add($"{booking.BookingNumber}: bokningsdatum eller incheckningsstatus behöver granskas.");
                    continue;
                }

                var accommodation = await db.Accommodations.AsNoTracking()
                    .FirstOrDefaultAsync(a => a.AccommodationId == item.AccommodationId.Value);
                if (accommodation == null || !accommodation.IsActive || accommodation.Status == "Ur drift")
                {
                    result.Skipped.Add($"{booking.BookingNumber}: boendet är ur drift eller saknas.");
                    continue;
                }

                bool conflict = await db.BookingItems.AsNoTracking().AnyAsync(i =>
                    i.AccommodationId == item.AccommodationId &&
                    i.BookingItemId != item.BookingItemId &&
                    i.Status == "Definitiv" &&
                    i.StartDate < booking.CheckOutDate && i.EndDate > booking.CheckInDate);
                bool newlyConfirmedConflict = newlyConfirmed.Any(c =>
                    c.AccommodationId == item.AccommodationId.Value &&
                    c.Start < booking.CheckOutDate && c.End > booking.CheckInDate);
                if (conflict || newlyConfirmedConflict)
                {
                    result.Skipped.Add($"{booking.BookingNumber}: boendet är redan definitivt bokat för perioden.");
                    continue;
                }

                decimal neededCredit = Math.Max(0m, booking.TotalPrice - PaidForAccommodation(booking));
                if (usedCredit + neededCredit > customer.CreditLimit)
                {
                    result.Skipped.Add($"{booking.BookingNumber}: kreditgränsen räcker inte.");
                    continue;
                }

                booking.Status = "Definitiv";
                booking.UpdatedAt = DateTime.Now;
                foreach (var bookingItem in booking.BookingItems.Where(i => i.Status == "Preliminär"))
                    bookingItem.Status = "Definitiv";
                usedCredit += neededCredit;
                newlyConfirmed.Add((item.AccommodationId.Value, booking.CheckInDate, booking.CheckOutDate));
                result.Confirmed++;
                result.ConfirmedBookingIds.Add(booking.BookingId);
            }

            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return result;
        }
        // TF-4-13 / S4-F06: varje bokning som blivit definitiv får ett nytt utskicksförsök.
        // Körs EFTER att godkännandet sparats, så ett mejlfel kan aldrig ångra godkännandet.
        public async Task<string> SendConfirmationEmailsAsync(IEnumerable<int> bookingIds)
        {
            int sent = 0;
            var problems = new List<string>();

            foreach (int bookingId in bookingIds)
            {
                string label = "Bokning " + bookingId;
                try
                {
                    await using var db = factory.CreateDbContext(Array.Empty<string>());

                    var booking = await db.Bookings.AsNoTracking()
                        .Include(b => b.BookingItems)
                        .FirstOrDefaultAsync(b => b.BookingId == bookingId);
                    if (booking == null)
                    {
                        problems.Add(label + ": finns inte längre.");
                        continue;
                    }
                    label = booking.BookingNumber;

                    var customer = await db.Customers.AsNoTracking()
                        .FirstOrDefaultAsync(c => c.CustomerId == booking.CustomerId);
                    if (customer == null)
                    {
                        problems.Add(label + ": kunden saknas.");
                        continue;
                    }

                    // Samma tjänst som vid ny bokning och ombokning.
                    await new BookingConfirmationEmailService().SendAsync(booking, customer);
                    sent++;
                }
                catch (Exception ex)
                {
                    problems.Add(label + ": " + ex.Message);
                }
            }

            if (sent == 0 && problems.Count == 0) return "";

            string text = $"Bekräftelsemejl skickade: {sent}";
            if (problems.Count > 0)
                text += "\nMejl som inte kunde skickas (försöket finns i bokningens E-posthistorik):\n" +
                        string.Join("\n", problems);
            return text;
        }
        private static decimal PaidForAccommodation(Booking booking) => booking.Payments
            .Where(p => p.RentalId == null && p.SkiSchoolEnrollmentId == null &&
                (p.Status == "Betald" || p.Status == "Delbetald"))
            .Sum(p => p.Amount);
    }
}
