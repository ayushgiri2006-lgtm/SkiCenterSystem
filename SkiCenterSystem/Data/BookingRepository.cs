
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Data
{
    public class BookingRepository
    {
        private readonly SkiCenterDbContextFactory _contextFactory;

        public BookingRepository()
        {
            _contextFactory = new SkiCenterDbContextFactory();
        }

        // =========================================================
        // HÄMTA ALLA BOKNINGAR
        // =========================================================

        public async Task<List<Booking>> GetAllBookingsAsync()
        {
            await using var context =
                _contextFactory.CreateDbContext(
                    Array.Empty<string>());

            return await context.Bookings
                .AsNoTracking()
                .AsSplitQuery()
                .Include(b => b.Customer)
                .Include(b => b.BookingItems)
                .Include(b => b.Payments)
                .OrderByDescending(b => b.CreatedAt)
                .ToListAsync();
        }

        // =========================================================
        // HÄMTA BOKNING MED ID
        // =========================================================

        public async Task<Booking?> GetBookingByIdAsync(
            int bookingId)
        {
            await using var context =
                _contextFactory.CreateDbContext(
                    Array.Empty<string>());

            return await context.Bookings
                .AsNoTracking()
                .Include(b => b.Customer)
                .Include(b => b.BookingItems)
                    .ThenInclude(bi => bi.Accommodation)
                        .ThenInclude(a => a!.AccommodationType)
                .Include(b => b.Payments)
                .FirstOrDefaultAsync(
                    b => b.BookingId == bookingId);
        }

        // =========================================================
        // SÖK BOKNING
        // =========================================================

        public async Task<List<Booking>> SearchBookingsAsync(
            string searchText)
        {
            await using var context =
                _contextFactory.CreateDbContext(
                    Array.Empty<string>());

            searchText =
                searchText?.Trim() ?? "";

            IQueryable<Booking> query =
                context.Bookings
                    .AsNoTracking()
                    .Include(b => b.Customer);

            if (!string.IsNullOrWhiteSpace(searchText))
            {
                query = query.Where(b =>
                    b.BookingNumber.Contains(searchText) ||
                    b.CustomerName.Contains(searchText) ||
                    b.AccommodationNumber.Contains(searchText) ||
                    b.Status.Contains(searchText) ||
                    (b.Customer != null &&
                     b.Customer.Name.Contains(searchText)));
            }

            return await query
                .OrderByDescending(b => b.CreatedAt)
                .ToListAsync();
        }

        // =========================================================
        // KREDITKONTROLL FÖR FÖRETAGSKUND
        // =========================================================

        public async Task<decimal> GetUsedCreditAsync(
            int customerId)
        {
            await using var context =
                _contextFactory.CreateDbContext(
                    Array.Empty<string>());

            List<Booking> bookings =
                await context.Bookings
                    .AsNoTracking()
                    .Include(b => b.Payments)
                    .Where(b =>
                        b.CustomerId == customerId &&
                        b.Status == "Definitiv")
                    .ToListAsync();

            decimal usedCredit = 0;

            foreach (Booking booking in bookings)
            {
                decimal paidAmount =
                    booking.Payments
                        .Where(p =>
                            p.RentalId == null && p.SkiSchoolEnrollmentId == null &&
                            (p.Status == "Betald" || p.Status == "Delbetald"))
                        .Sum(p => p.Amount);

                decimal remainingAmount =
                    booking.TotalPrice - paidAmount;

                if (remainingAmount > 0)
                {
                    usedCredit += remainingAmount;
                }
            }

            return usedCredit;
        }

        // =========================================================
        // BETALNING
        // =========================================================

        public async Task<List<Payment>> GetPaymentsForBookingAsync(
            int bookingId)
        {
            await using var context =
                _contextFactory.CreateDbContext(
                    Array.Empty<string>());

            return await context.Payments
                .AsNoTracking()
                .Where(p => p.BookingId == bookingId && p.RentalId == null && p.SkiSchoolEnrollmentId == null)
                .OrderBy(p => p.PaymentDate ?? p.CreatedAt)
                .ToListAsync();
        }

        public async Task<decimal> GetPaidAmountAsync(
            int bookingId)
        {
            await using var context =
                _contextFactory.CreateDbContext(
                    Array.Empty<string>());

            return await context.Payments
                .AsNoTracking()
                .Where(p =>
                    p.BookingId == bookingId && p.RentalId == null && p.SkiSchoolEnrollmentId == null &&
                    (p.Status == "Betald" ||
                     p.Status == "Delbetald"))
                .SumAsync(p => (decimal?)p.Amount)
                ?? 0m;
        }

        public async Task RegisterPaymentAsync(
            int bookingId,
            decimal amount,
            string comment)
        {
            if (amount <= 0)
            {
                throw new InvalidOperationException(
                    "Betalningsbeloppet måste vara större än 0 kr.");
            }

            await using var context =
                _contextFactory.CreateDbContext(
                    Array.Empty<string>());

            Booking? booking =
                await context.Bookings
                    .Include(b => b.Payments)
                    .FirstOrDefaultAsync(
                        b => b.BookingId == bookingId);

            if (booking == null)
            {
                throw new InvalidOperationException(
                    "Bokningen kunde inte hittas.");
            }

            if (booking.Status == "Avbokad")
            {
                throw new InvalidOperationException(
                    "En avbokad bokning kan inte registreras som betald.");
            }

            decimal alreadyPaid =
                booking.Payments
                    .Where(p =>
                        p.RentalId == null && p.SkiSchoolEnrollmentId == null &&
                        (p.Status == "Betald" || p.Status == "Delbetald"))
                    .Sum(p => p.Amount);

            decimal remainingAmount =
                booking.TotalPrice - alreadyPaid;

            if (remainingAmount <= 0)
            {
                throw new InvalidOperationException(
                    "Bokningen är redan fullt betald.");
            }

            if (amount > remainingAmount)
            {
                throw new InvalidOperationException(
                    $"Beloppet får inte vara större än återstående belopp " +
                    $"({remainingAmount:N0} kr).");
            }

            decimal remainingAfterPayment =
                remainingAmount - amount;

            Payment payment = new Payment
            {
                BookingId = booking.BookingId,
                Amount = amount,
                PaymentMethod = "Extern betalning",
                Status =
                    remainingAfterPayment <= 0
                        ? "Betald"
                        : "Delbetald",
                PaymentDate = DateTime.Now,
                Reference = booking.BookingNumber,
                Comment = string.IsNullOrWhiteSpace(comment)
                    ? "Betalning registrerad manuellt i systemet."
                    : comment.Trim(),
                CreatedAt = DateTime.Now
            };

            context.Payments.Add(payment);

            booking.UpdatedAt = DateTime.Now;

            await context.SaveChangesAsync();
        }

        public async Task MarkBookingAsPaidAsync(
            int bookingId)
        {
            await using var context =
                _contextFactory.CreateDbContext(
                    Array.Empty<string>());

            Booking? booking =
                await context.Bookings
                    .AsNoTracking()
                    .Include(b => b.Payments)
                    .FirstOrDefaultAsync(
                        b => b.BookingId == bookingId);

            if (booking == null)
            {
                throw new InvalidOperationException(
                    "Bokningen kunde inte hittas.");
            }

            decimal alreadyPaid =
                booking.Payments
                    .Where(p =>
                        p.RentalId == null && p.SkiSchoolEnrollmentId == null &&
                        (p.Status == "Betald" || p.Status == "Delbetald"))
                    .Sum(p => p.Amount);

            decimal remainingAmount =
                booking.TotalPrice - alreadyPaid;

            await RegisterPaymentAsync(
                bookingId,
                remainingAmount,
                "Resterande belopp registrerat som betalt manuellt i systemet.");
        }

        // =========================================================
        // CHECKA IN
        // =========================================================

        public async Task CheckInBookingAsync(
            int bookingId)
        {
            await using var context =
                _contextFactory.CreateDbContext(
                    Array.Empty<string>());

            Booking? booking =
                await context.Bookings
                    .Include(b => b.BookingItems)
                    .FirstOrDefaultAsync(
                        b => b.BookingId == bookingId);

            if (booking == null)
            {
                throw new InvalidOperationException(
                    "Bokningen kunde inte hittas.");
            }

            if (booking.Status != "Definitiv")
            {
                throw new InvalidOperationException(
                    "Endast definitiva bokningar kan checkas in.");
            }

            if (booking.CheckedInAt.HasValue)
            {
                throw new InvalidOperationException(
                    "Kunden är redan incheckad.");
            }

            if (booking.CheckedOutAt.HasValue)
            {
                throw new InvalidOperationException(
                    "Bokningen är redan utcheckad.");
            }

            // Incheckning får bara ske under den bokade vistelsen.
            // Reception registrerar incheckningen när kunden är på plats.
            DateTime today = DateTime.Today;
            if (today < booking.CheckInDate.Date)
                throw new InvalidOperationException(
                    $"Incheckning är möjlig tidigast {booking.CheckInDate:yyyy-MM-dd} när gästen anländer.");

            if (today >= booking.CheckOutDate.Date)
                throw new InvalidOperationException(
                    "Vistelsens utcheckningsdatum har passerats. Kontrollera bokningen innan incheckning.");

            // Hitta boendet som tillhör bokningen.
            BookingItem? accommodationItem =
                booking.BookingItems
                    .FirstOrDefault(bi =>
                        bi.ServiceType == "Accommodation" &&
                        bi.AccommodationId.HasValue);

            if (accommodationItem != null &&
                accommodationItem.AccommodationId.HasValue)
            {
                Accommodation? accommodation =
                    await context.Accommodations
                        .FirstOrDefaultAsync(a =>
                            a.AccommodationId ==
                            accommodationItem.AccommodationId.Value);

                if (accommodation != null)
                {
                    // När gästen checkar in är boendet upptaget.
                    accommodation.Status = "Upptagen";
                }
            }

            booking.CheckedInAt = DateTime.Now;
            booking.UpdatedAt = DateTime.Now;

            // Incheckning och boendestatus sparas tillsammans.
            await context.SaveChangesAsync();
        }

        // =========================================================
        // CHECKA UT
        // =========================================================

        public async Task CheckOutBookingAsync(
            int bookingId)
        {
            await using var context =
                _contextFactory.CreateDbContext(
                    Array.Empty<string>());

            Booking? booking =
                await context.Bookings
                    .Include(b => b.BookingItems)
                    .FirstOrDefaultAsync(
                        b => b.BookingId == bookingId);

            if (booking == null)
            {
                throw new InvalidOperationException(
                    "Bokningen kunde inte hittas.");
            }

            if (booking.Status != "Definitiv")
            {
                throw new InvalidOperationException(
                    "Endast definitiva bokningar kan checkas ut.");
            }

            if (!booking.CheckedInAt.HasValue)
            {
                throw new InvalidOperationException(
                    "Kunden måste vara incheckad innan utcheckning.");
            }

            if (booking.CheckedOutAt.HasValue)
            {
                throw new InvalidOperationException(
                    "Kunden är redan utcheckad.");
            }

            // Boendet och uthyrning på rummet är separata betalningsflöden.
            // En extern direktbetalning för Skidshop får aldrig räknas in som boendebetalning.
            decimal paidAccommodation = await context.Payments.AsNoTracking()
                .Where(p => p.BookingId == bookingId && p.RentalId == null && p.SkiSchoolEnrollmentId == null &&
                            (p.Status == "Betald" || p.Status == "Delbetald"))
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;

            decimal unpaidAccommodation = Math.Max(0m, booking.TotalPrice - paidAccommodation);
            if (unpaidAccommodation > 0.009m)
                throw new InvalidOperationException(
                    $"Boendet har {unpaidAccommodation:N2} kr kvar att betala. " +
                    "Registrera boendebetalningen på fliken Betalning innan utcheckning.");

            // Utcheckning: skuld på rummet måste hanteras av Reception/Ekonomi först.
            decimal unpaidSkiShop = await context.Payments.AsNoTracking()
                .Where(p => p.BookingId == bookingId && p.RentalId != null &&
                            p.PaymentMethod == "På rummet" && p.Status != "Betald" &&
                            p.Status != "Återbetald")
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;
            if (unpaidSkiShop > 0m)
                throw new InvalidOperationException(
                    $"Det finns {unpaidSkiShop:N2} kr obetalda Skidshopskostnader på rummet. " +
                    "Hantera dessa i fliken Betalning innan utcheckning.");

            // Obetalda skidskoleavgifter kopplade till denna boendebokning.
            decimal unpaidSkiSchool = await context.Payments.AsNoTracking()
                .Where(p => p.BookingId == bookingId && p.SkiSchoolEnrollmentId != null &&
                            p.Status != "Betald" && p.Status != "Återbetald")
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;
            if (unpaidSkiSchool > 0.009m)
                throw new InvalidOperationException(
                    $"Det finns {unpaidSkiSchool:N2} kr obetalda skidskoleavgifter på rummet. " +
                    "Hantera dessa på fliken Betalning innan utcheckning.");

            // Hitta boendet som tillhör bokningen.
            BookingItem? accommodationItem =
                booking.BookingItems
                    .FirstOrDefault(bi =>
                        bi.ServiceType == "Accommodation" &&
                        bi.AccommodationId.HasValue);

            if (accommodationItem != null &&
                accommodationItem.AccommodationId.HasValue)
            {
                Accommodation? accommodation =
                    await context.Accommodations
                        .FirstOrDefaultAsync(a =>
                            a.AccommodationId ==
                            accommodationItem.AccommodationId.Value);

                if (accommodation != null)
                {
                    // Efter utcheckning behöver boendet städas.
                    accommodation.Status = "Behöver städas";
                }
            }

            booking.CheckedOutAt = DateTime.Now;
            booking.UpdatedAt = DateTime.Now;

            // Utcheckning och boendestatus sparas tillsammans.
            await context.SaveChangesAsync();
        }

        // =========================================================
        // LÄGG TILL BOKNING
        // =========================================================

        public async Task AddBookingAsync(
            Booking booking)
        {
            await using var context =
                _contextFactory.CreateDbContext(
                    Array.Empty<string>());

            booking.BookingId = 0;
            booking.CreatedAt = DateTime.Now;
            booking.UpdatedAt = null;

            BookingItem? accommodationItem =
                booking.BookingItems?
                    .FirstOrDefault(bi =>
                        bi.ServiceType == "Accommodation" &&
                        bi.AccommodationId.HasValue);

            if (accommodationItem != null)
            {
                bool hasOverlap =
                    await context.BookingItems
                        .AnyAsync(bi =>
                            bi.AccommodationId ==
                            accommodationItem.AccommodationId &&

                            bi.Status != "Avbokad" &&

                            bi.StartDate <
                            accommodationItem.EndDate &&

                            bi.EndDate >
                            accommodationItem.StartDate);

                if (hasOverlap)
                {
                    throw new InvalidOperationException(
                        "Det valda boendet är redan " +
                        "bokat under hela eller delar " +
                        "av perioden.");
                }
            }

            context.Bookings.Add(booking);

            await context.SaveChangesAsync();
        }

        // =========================================================
        // UPPDATERA BOKNING
        // =========================================================

        public async Task UpdateBookingAsync(
            Booking booking)
        {
            await using var context =
                _contextFactory.CreateDbContext(
                    Array.Empty<string>());

            Booking? existingBooking =
                await context.Bookings
                    .Include(b => b.BookingItems)
                    .FirstOrDefaultAsync(b =>
                        b.BookingId == booking.BookingId);

            if (existingBooking == null)
            {
                throw new InvalidOperationException(
                    "Bokningen kunde inte hittas i databasen.");
            }

            BookingItem? accommodationItem =
                existingBooking.BookingItems
                    .FirstOrDefault(bi =>
                        bi.ServiceType == "Accommodation" &&
                        bi.AccommodationId.HasValue);

            // Vid ett boendebyte måste den fysiska boenderaden också byta
            // AccommodationId. Det räcker inte att ändra texten på bokningen.
            bool changingAccommodation =
                !string.Equals(existingBooking.AccommodationNumber,
                    booking.AccommodationNumber, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(existingBooking.AccommodationType,
                    booking.AccommodationType, StringComparison.OrdinalIgnoreCase);

            int? targetAccommodationId = accommodationItem?.AccommodationId;

            if (changingAccommodation)
            {
                if (booking.Status == "Avbokad" ||
                    existingBooking.Status == "Avbokad" ||
                    existingBooking.CheckedInAt.HasValue ||
                    existingBooking.CheckedOutAt.HasValue)
                    throw new InvalidOperationException(
                        "Avbokade, incheckade eller utcheckade bokningar kan inte byta boende.");

                if (accommodationItem == null)
                    throw new InvalidOperationException(
                        "Bokningen saknar en aktiv boenderad. Boendet kunde inte bytas.");

                // Kontrollera på nytt vid själva sparandet för att undvika
                // att ett gammalt val av boende används efter en annan bokning.
                var targetAccommodation = await context.Accommodations
                    .Include(a => a.AccommodationType)
                    .FirstOrDefaultAsync(a =>
                        a.AccommodationNumber == booking.AccommodationNumber &&
                        a.IsActive);

                if (targetAccommodation == null ||
                    !string.Equals(targetAccommodation.AccommodationType?.Name,
                        booking.AccommodationType, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(
                        "Det nya boendet finns inte eller är inte aktivt.");

                if (booking.NumberOfGuests > targetAccommodation.Capacity)
                    throw new InvalidOperationException(
                        "Det nya boendet har inte tillräckligt många bäddar.");

                if (targetAccommodation.Status != "Tillgänglig")
                    throw new InvalidOperationException(
                        "Det nya boendet är inte markerat som tillgängligt.");

                targetAccommodationId = targetAccommodation.AccommodationId;
            }

            if (accommodationItem != null && booking.Status != "Avbokad")
            {
                bool hasOverlap = await context.BookingItems.AnyAsync(bi =>
                    bi.AccommodationId == targetAccommodationId &&
                    bi.BookingItemId != accommodationItem.BookingItemId &&
                    bi.Status != "Avbokad" &&
                    bi.StartDate < booking.CheckOutDate &&
                    bi.EndDate > booking.CheckInDate);

                if (hasOverlap)
                    throw new InvalidOperationException(
                        "Boendet är inte ledigt under den nya perioden. Välj ett annat boende eller andra datum.");
            }

            existingBooking.BookingNumber =
                booking.BookingNumber;

            existingBooking.CustomerId =
                booking.CustomerId;

            existingBooking.CustomerName =
                booking.CustomerName;

            existingBooking.AccommodationType =
                booking.AccommodationType;

            existingBooking.AccommodationNumber =
                booking.AccommodationNumber;

            existingBooking.CheckInDate =
                booking.CheckInDate;

            existingBooking.CheckOutDate =
                booking.CheckOutDate;

            existingBooking.NumberOfGuests =
                booking.NumberOfGuests;

            existingBooking.Status =
                booking.Status;

            existingBooking.Comment =
                booking.Comment;

            bool rebookingPriceChanged =
                existingBooking.TotalPrice != booking.TotalPrice ||
                existingBooking.DiscountAmount != booking.DiscountAmount;

            // TF-4-11: kom ihåg det avtalade totalpriset innan det skrivs över nedan.
            decimal previousTotalPrice = existingBooking.TotalPrice;

            existingBooking.TotalPrice =
                booking.TotalPrice;

            existingBooking.DiscountAmount =
                booking.DiscountAmount;

            // Behåll sparad moms vid vanlig redigering.
            // Vid prisändrad ombokning räknas moms om från sparade artikelrader.

            // Bevara information om faktisk incheckning och utcheckning.
            existingBooking.CheckedInAt =
                booking.CheckedInAt;

            existingBooking.CheckedOutAt =
                booking.CheckedOutAt;

            existingBooking.UpdatedAt =
                DateTime.Now;

            if (accommodationItem != null)
            {
                if (changingAccommodation)
                    accommodationItem.AccommodationId = targetAccommodationId;

                accommodationItem.StartDate =
                    booking.CheckInDate;

                accommodationItem.EndDate =
                    booking.CheckOutDate;

                accommodationItem.Status =
                    booking.Status;

                // Vid en vanlig redigering är priset oförändrat.
                // Vid en ombokning levererar bokningsvyn ett omräknat
                // totalpris och rabatt, som måste lagras även på logiraden.
                if (rebookingPriceChanged)
                {
                    // Avbeställningsskydd är en egen bokningsrad och
                    // får inte räknas in i logipriset eller logirabatten.
                    decimal protectionTotal = existingBooking.BookingItems
                        .Where(bi => bi.ServiceType == "CancellationProtection" &&
                                     bi.Status != "Avbokad")
                        .Sum(bi => bi.TotalAmount);

                    decimal accommodationTotal = booking.TotalPrice - protectionTotal;
                    decimal originalAccommodationPrice =
                        accommodationTotal + booking.DiscountAmount;

                    if (accommodationTotal < 0m ||
                        booking.DiscountAmount < 0m ||
                        originalAccommodationPrice <= 0m)
                        throw new InvalidOperationException(
                            "Det omräknade boendepriset eller rabatten är ogiltig.");
                    // TF-4-11: spara det tidigare avtalade priset i historiken innan det skrivs över.
                    context.AuditLogs.Add(new AuditLog
                    {
                        UserId = SkiCenterSystem.Services.CurrentUserService.UserId,
                        Action = "Update",
                        EntityType = "BookingItem",
                        EntityId = accommodationItem.BookingItemId,
                        Description =
                            $"Ombokning {existingBooking.BookingNumber}: tidigare avtalat logipris " +
                            $"{accommodationItem.UnitPrice:N2} kr (rabatt {accommodationItem.DiscountAmount:N2} kr, " +
                            $"att betala {accommodationItem.TotalAmount:N2} kr) ändrades till " +
                            $"{originalAccommodationPrice:N2} kr (rabatt {booking.DiscountAmount:N2} kr, " +
                            $"att betala {accommodationTotal:N2} kr). " +
                            $"Totalpris {previousTotalPrice:N2} kr → {booking.TotalPrice:N2} kr.",
                        CreatedAt = DateTime.Now
                    });
                    accommodationItem.UnitPrice = originalAccommodationPrice;
                    accommodationItem.DiscountAmount = booking.DiscountAmount;
                    accommodationItem.TotalAmount = accommodationTotal;

                    // Endast redan verifierad klassificering får räknas om.
                    // Äldre okända poster konverteras aldrig automatiskt.
                    if (accommodationItem.VatClassification == "Taxable" &&
                        accommodationItem.VatRate > 0m)
                        accommodationItem.VatAmount =
                            SkiCenterSystem.Services.VatCalculationService.FromGross(
                                accommodationTotal, accommodationItem.VatRate).VatAmount;

                    bool allRowsHaveVerifiedVat = existingBooking.BookingItems
                        .Where(i => i.Status != "Avbokad")
                        .All(i => (i.VatClassification == "Taxable" || i.VatClassification == "Exempt") &&
                                  i.VatAmount.HasValue);
                    // Booking.VatAmount är ännu ett icke-nullbart decimalfält.
                    // Okänd moms signaleras av radernas null-fält och ska inte
                    // markeras som fullständigt i fakturaunderlaget.
                    existingBooking.VatAmount = allRowsHaveVerifiedVat
                        ? existingBooking.BookingItems
                            .Where(i => i.Status != "Avbokad")
                            .Sum(i => i.VatAmount ?? 0m)
                        : 0m;
                }
            }

            await context.SaveChangesAsync();
        }

        // =========================================================
        // AVBOKA BOKNING
        // =========================================================

        public async Task CancelBookingAsync(
            int bookingId)
        {
            await using var context =
                _contextFactory.CreateDbContext(
                    Array.Empty<string>());

            Booking? booking =
                await context.Bookings
                    .Include(b => b.BookingItems)
                    .FirstOrDefaultAsync(b =>
                        b.BookingId == bookingId);

            if (booking == null)
            {
                throw new InvalidOperationException(
                    "Bokningen kunde inte hittas i databasen.");
            }

            if (booking.Status == "Avbokad")
            {
                return;
            }

            booking.Status = "Avbokad";
            booking.UpdatedAt = DateTime.Now;

            // En avbokad hel bokning ska inte längre
            // reservera någon av bokningens tjänster.
            // Betalningshistoriken rörs inte.
            foreach (BookingItem item in booking.BookingItems)
            {
                item.Status = "Avbokad";
            }

            await context.SaveChangesAsync();
        }

        // =========================================================
        // TA BORT BOKNING
        // =========================================================

        public async Task DeleteBookingAsync(
            int bookingId)
        {
            await using var context =
                _contextFactory.CreateDbContext(
                    Array.Empty<string>());

            Booking? booking =
                await context.Bookings
                    .Include(b => b.BookingItems)
                    .Include(b => b.Payments)
                    .FirstOrDefaultAsync(b =>
                        b.BookingId == bookingId);

            if (booking == null)
            {
                return;
            }

            bool linkedRentals = await context.Rentals.AsNoTracking()
                .AnyAsync(r => r.BookingId == bookingId);
            bool existingPayments = await context.Payments.AsNoTracking()
                .AnyAsync(p => p.BookingId == bookingId);
            if (linkedRentals || existingPayments)
            {
                throw new InvalidOperationException(
                    "Bokningen har kopplade uthyrningar eller betalningshistorik och kan inte raderas. " +
                    "Avboka bokningen i stället, så att historiken finns kvar.");
            }

            if (booking.BookingItems.Count > 0)
            {
                context.BookingItems.RemoveRange(
                    booking.BookingItems);
            }

            context.Bookings.Remove(booking);

            await context.SaveChangesAsync();
        }
    }
}
