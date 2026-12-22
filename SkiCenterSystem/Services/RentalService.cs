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
    // Uthyrning av enskilda, identifierbara exemplar.
    // Skoterpriserna styrs av den verifierade fysiska modellen.
    public sealed class RentalService
    {
        private readonly SkiCenterDbContextFactory factory = new();

        public sealed class RentalSelection
        {
            public int EquipmentItemId { get; set; }
            public string ProductCode { get; set; } = "";
        }

        public sealed class PriceQuote
        {
            public int EquipmentItemId { get; set; }
            public string ItemNumber { get; set; } = "";
            public string ProductCode { get; set; } = "";
            public decimal UnitPrice { get; set; }
        }

        // EndDate är exklusivt: 11–12 oktober = en hyrdag.
        public async Task<List<PriceQuote>> QuoteAsync(
            DateTime startDate, DateTime endDate,
            IReadOnlyCollection<RentalSelection> selections)
        {
            ValidateInput(startDate, endDate, selections);
            DateTime from = startDate.Date;
            DateTime to = endDate.Date;
            await using var db = factory.CreateDbContext(Array.Empty<string>());
            var quoted = await QuoteInternalAsync(db, from, to, selections);
            await EnsureNoOverlappingRentalsAsync(db,
                selections.Select(s => s.EquipmentItemId).ToArray(), from, to);
            return quoted;
        }

        public async Task<Rental> CreateRentalAsync(
            int customerId, int? bookingId,
            DateTime startDate, DateTime endDate,
            IReadOnlyCollection<RentalSelection> selections,
            string? comment = null)
        {
            ValidateInput(startDate, endDate, selections);
            DateTime from = startDate.Date;
            DateTime to = endDate.Date;

            await using var db = factory.CreateDbContext(Array.Empty<string>());
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            Customer customer = await db.Customers.SingleOrDefaultAsync(c => c.CustomerId == customerId)
                ?? throw new InvalidOperationException("Kunden finns inte i databasen.");

            if (bookingId.HasValue)
            {
                Booking booking = await db.Bookings.SingleOrDefaultAsync(b => b.BookingId == bookingId.Value)
                    ?? throw new InvalidOperationException("Den kopplade bokningen finns inte.");
                if (booking.CustomerId != customerId || booking.Status == "Avbokad")
                    throw new InvalidOperationException("Bokningen tillhör inte kunden eller är avbokad.");
            }

            var quoted = await QuoteInternalAsync(db, from, to, selections);
            await EnsureNoOverlappingRentalsAsync(db,
                selections.Select(s => s.EquipmentItemId).ToArray(), from, to);

            decimal discountRate = customer.CustomerType == "Företagskund" && customer.IsApproved
                ? Math.Clamp(customer.Discount, 0m, 100m) : 0m;

            Rental rental = new Rental
            {
                RentalNumber = "R-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
                CustomerId = customerId,
                BookingId = bookingId,
                StartDate = from,
                EndDate = to,
                Status = "Reserverad",
                Comment = (comment ?? "").Trim(),
                CreatedAt = DateTime.Now
            };

            foreach (var q in quoted)
            {
                decimal discount = Math.Round(q.UnitPrice * discountRate / 100m, 2,
                    MidpointRounding.AwayFromZero);
                decimal discountedGross = q.UnitPrice - discount;
                var itemVat = VatCalculationService.FromGross(discountedGross, 25m);
                rental.RentalItems.Add(new RentalItem
                {
                    EquipmentItemId = q.EquipmentItemId,
                    UnitPrice = q.UnitPrice,
                    DiscountAmount = discount,
                    TotalAmount = discountedGross,
                    VatRate = 25m,
                    VatAmount = itemVat.VatAmount,
                    VatClassification = "Taxable",
                    Status = "Reserverad",
                    Comment = "Prisprodukt: " + q.ProductCode
                });
            }

            rental.TotalPrice = rental.RentalItems.Sum(ri => ri.TotalAmount);
            db.Rentals.Add(rental);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return rental;
        }

        // Avboka ett reserverat exemplar utan att ändra boendebokningen.
        // Prisraden sparas i historiken, men räknas inte längre in i uthyrningspriset.
        public async Task<bool> CancelReservedItemAsync(int rentalId, int rentalItemId)
        {
            await using var db = factory.CreateDbContext(Array.Empty<string>());
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            Rental? rental = await db.Rentals.Include(r => r.RentalItems)
                .SingleOrDefaultAsync(r => r.RentalId == rentalId);
            if (rental == null || rental.Status != "Reserverad") return false;

            RentalItem? item = rental.RentalItems
                .SingleOrDefault(i => i.RentalItemId == rentalItemId);
            if (item == null || item.Status != "Reserverad" || item.HandedOutAt.HasValue)
                return false;

            // Reserverade uthyrningar ska normalt inte ha betalningsposter.
            // Stoppa istället för att riskera att skapa en felaktig skuld/återbetalning.
            if (await db.Payments.AnyAsync(p => p.RentalId == rentalId))
                throw new InvalidOperationException(
                    "Uthyrningen har en betalningspost. Hantera betalningen innan reservationen ändras.");

            item.Status = "Avbokad";
            item.Comment = string.IsNullOrWhiteSpace(item.Comment)
                ? $"Avbokad {DateTime.Now:yyyy-MM-dd HH:mm}."
                : item.Comment.TrimEnd() + Environment.NewLine +
                  $"Avbokad {DateTime.Now:yyyy-MM-dd HH:mm}.";

            var remaining = rental.RentalItems.Where(i => i.Status == "Reserverad").ToList();
            rental.TotalPrice = remaining.Sum(i => i.TotalAmount);
            if (remaining.Count == 0) rental.Status = "Avbokad";
            rental.UpdatedAt = DateTime.Now;

            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return true;
        }

        // Avboka hela reservationen innan utrustningen lämnats ut.
        // Kopplad boendebokning och eventuella andra uthyrningar lämnas orörda.
        public async Task<bool> CancelReservedRentalAsync(int rentalId)
        {
            await using var db = factory.CreateDbContext(Array.Empty<string>());
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            Rental? rental = await db.Rentals.Include(r => r.RentalItems)
                .SingleOrDefaultAsync(r => r.RentalId == rentalId);
            if (rental == null || rental.Status != "Reserverad") return false;
            if (rental.RentalItems.Any(i => i.Status != "Reserverad" && i.Status != "Avbokad" ||
                                            i.HandedOutAt.HasValue))
                throw new InvalidOperationException("Utlämnad utrustning kan inte avbokas som en reservation.");
            if (await db.Payments.AnyAsync(p => p.RentalId == rentalId))
                throw new InvalidOperationException(
                    "Uthyrningen har en betalningspost. Hantera betalningen innan reservationen avbokas.");

            DateTime now = DateTime.Now;
            foreach (RentalItem item in rental.RentalItems.Where(i => i.Status == "Reserverad"))
            {
                item.Status = "Avbokad";
                item.Comment = string.IsNullOrWhiteSpace(item.Comment)
                    ? $"Avbokad {now:yyyy-MM-dd HH:mm}."
                    : item.Comment.TrimEnd() + Environment.NewLine +
                      $"Avbokad {now:yyyy-MM-dd HH:mm}.";
            }
            rental.TotalPrice = 0m;
            rental.Status = "Avbokad";
            rental.UpdatedAt = now;

            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return true;
        }

        // Betalningsval görs vid utlämning. Själva betalningen sker i extern kassa.
        // Värdena sparas i PaymentMethod, inte som en kort-/Swish-transaktion.
        public const string DirectPayment = "Direktbetalning";
        public const string ChargeToRoom = "På rummet";

        // Den gamla signaturen får inte kringgå det obligatoriska betalningsvalet.
        public Task<bool> HandOutAsync(int rentalId) =>
            throw new InvalidOperationException("Välj betalningssätt innan utlämningen registreras.");

        // Allt sparas atomärt: betalningspost + uthyrningens status + exemplarens status.
        // directPaymentConfirmed får bara vara true när kassabetalningen verkligen är utförd.
        public async Task<bool> HandOutAsync(int rentalId, string paymentMethod,
            bool directPaymentConfirmed = false, bool drivingLicenceChecked = false)
        {
            if (paymentMethod != DirectPayment && paymentMethod != ChargeToRoom)
                throw new ArgumentException("Välj Direktbetalning eller På rummet.", nameof(paymentMethod));
            if (paymentMethod == DirectPayment && !directPaymentConfirmed)
                throw new InvalidOperationException("Bekräfta att betalningen har genomförts i kassasystemet.");

            await using var db = factory.CreateDbContext(Array.Empty<string>());
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            Rental? rental = await db.Rentals.Include(r => r.RentalItems)
                .SingleOrDefaultAsync(r => r.RentalId == rentalId);
            if (rental == null || rental.Status != "Reserverad" || !rental.RentalItems.Any(i => i.Status == "Reserverad"))
                return false;

            // Avbokade exemplar får inte lämnas ut eller debiteras.
            var reservedItems = rental.RentalItems.Where(i => i.Status == "Reserverad").ToList();
            if (rental.RentalItems.Any(i => i.Status != "Reserverad" && i.Status != "Avbokad"))
                throw new InvalidOperationException("Reservationen innehåller en artikel med ogiltig status.");
            if (rental.TotalPrice != reservedItems.Sum(i => i.TotalAmount))
                throw new InvalidOperationException("Uthyrningens pris stämmer inte med kvarvarande reserverade artiklar.");

            // Kundkrav: kontrollera uppvisat körkort vid skoterutlämning.
            // Kontroll i tjänstelagret förhindrar att GUI-spärren kringgås.
            int[] rentalEquipmentIds = reservedItems.Select(i => i.EquipmentItemId).ToArray();
            bool containsSnowmobile = await db.EquipmentItems.AsNoTracking()
                .AnyAsync(e => rentalEquipmentIds.Contains(e.EquipmentItemId) &&
                    e.EquipmentType != null && e.EquipmentType.Name == "Skoter");
            if (containsSnowmobile && !drivingLicenceChecked)
                throw new InvalidOperationException(
                    "Skoter kan inte lämnas ut innan personalen har kontrollerat kundens körkort.");

            DateTime today = DateTime.Today;
            if (today < rental.StartDate.Date)
                throw new InvalidOperationException(
                    $"Uthyrningen börjar {rental.StartDate:yyyy-MM-dd}. Utrustningen kan inte lämnas ut i förväg.");
            if (today >= rental.EndDate.Date)
                throw new InvalidOperationException(
                    $"Hyresperioden slutade {rental.EndDate:yyyy-MM-dd}. Ändra eller skapa en ny reservation innan utlämning.");

            // Förhindra dubbeldebitering för samma uthyrning.
            if (await db.Payments.AnyAsync(p => p.RentalId == rentalId))
                throw new InvalidOperationException(
                    "Uthyrningen har redan en betalningspost. Kontrollera den innan utlämning för att undvika dubbeldebitering.");

            int? paymentBookingId = null;
            if (paymentMethod == ChargeToRoom)
            {
                if (!rental.BookingId.HasValue)
                    throw new InvalidOperationException("På rummet kräver en kopplad boendebokning.");
                Booking? booking = await db.Bookings.SingleOrDefaultAsync(b => b.BookingId == rental.BookingId.Value);
                if (booking == null || booking.CustomerId != rental.CustomerId || booking.Status == "Avbokad")
                    throw new InvalidOperationException("Boendebokningen saknas, är avbokad eller tillhör en annan kund.");
                paymentBookingId = booking.BookingId;
            }

            int[] ids = reservedItems.Select(ri => ri.EquipmentItemId).ToArray();
            bool blocked = await db.EquipmentItems.AnyAsync(e =>
                ids.Contains(e.EquipmentItemId) && (!e.IsActive || e.Status != "Tillgänglig"));
            if (blocked)
                throw new InvalidOperationException("Ett exemplar är trasigt eller ur drift.");

            bool alreadyOut = await db.RentalItems.AnyAsync(ri =>
                ids.Contains(ri.EquipmentItemId) && ri.RentalId != rentalId &&
                ri.Rental != null && ri.Rental.Status == "Uthyrd" &&
                ri.Status == "Uthyrd");
            if (alreadyOut)
                throw new InvalidOperationException("Ett exemplar är redan utlämnat på en annan uthyrning.");

            // Håll den fysiska utrustningens status i synk med uthyrningen.
            // Samma transaktion sparar Rental, RentalItem, EquipmentItem och Payment.
            var equipmentItems = await db.EquipmentItems
                .Where(e => ids.Contains(e.EquipmentItemId))
                .ToDictionaryAsync(e => e.EquipmentItemId);
            if (equipmentItems.Count != ids.Distinct().Count())
                throw new InvalidOperationException("Ett eller flera utrustningsexemplar saknas.");

            DateTime now = DateTime.Now;
            if (containsSnowmobile)
            {
                string confirmation = $"Körkort uppvisat och kontrollerat av personal {now:yyyy-MM-dd HH:mm}.";
                rental.Comment = string.IsNullOrWhiteSpace(rental.Comment)
                    ? confirmation : rental.Comment.TrimEnd() + Environment.NewLine + confirmation;
            }
            rental.Status = "Uthyrd";
            rental.UpdatedAt = now;
            foreach (RentalItem item in reservedItems)
            {
                if (item.Status != "Reserverad")
                    throw new InvalidOperationException("Uthyrningen innehåller ett exemplar med felaktig status.");
                item.Status = "Uthyrd";
                item.HandedOutAt = now;
                equipmentItems[item.EquipmentItemId].Status = "Uthyrd";
            }

            db.Payments.Add(new Payment
            {
                RentalId = rental.RentalId,
                BookingId = paymentBookingId,
                Amount = rental.TotalPrice,
                PaymentMethod = paymentMethod,
                Status = paymentMethod == DirectPayment ? "Betald" : "Obetald",
                PaymentDate = paymentMethod == DirectPayment ? now : null,
                Reference = rental.RentalNumber,
                Comment = paymentMethod == DirectPayment
                    ? "Betalning bekräftad av personal i externt kassasystem."
                    : "Kostnad lagd på boendebokningen; inväntar betalning.",
                CreatedAt = now
            });

            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return true;
        }

        // Återlämna ETT exemplar; sätt isDamaged till true och ange anteckning vid skada.
        // rentalItemId är identifieraren för RentalItem (inte EquipmentItemId).
        public async Task<bool> ReturnItemAsync(int rentalId, int rentalItemId,
            bool isDamaged = false, string? damageNotes = null)
        {
            await using var db = factory.CreateDbContext(Array.Empty<string>());
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            Rental? rental = await db.Rentals.Include(r => r.RentalItems)
                .SingleOrDefaultAsync(r => r.RentalId == rentalId);
            if (rental == null || rental.Status != "Uthyrd") return false;

            RentalItem? item = rental.RentalItems.SingleOrDefault(ri => ri.RentalItemId == rentalItemId);
            if (item == null || item.Status != "Uthyrd") return false;

            string notes = (damageNotes ?? "").Trim();
            if (isDamaged && string.IsNullOrWhiteSpace(notes))
                throw new InvalidOperationException("Beskriv skadan innan exemplaret återlämnas.");

            DateTime now = DateTime.Now;
            item.Status = "Återlämnad";
            item.ReturnedAt = now;
            item.IsDamaged = isDamaged;
            item.DamageNotes = isDamaged ? notes : "";

            // Exemplarets långsiktiga skick sparas på EquipmentItem.
            // Framtida reservationer ligger i RentalItem och ska inte försvinna.
            EquipmentItem equipment = await db.EquipmentItems
                .SingleAsync(e => e.EquipmentItemId == item.EquipmentItemId);
            equipment.Status = isDamaged ? "Trasig" : "Tillgänglig";

            if (rental.RentalItems.All(ri => ri.Status == "Återlämnad"))
                rental.Status = "Återlämnad";
            rental.UpdatedAt = now;

            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return true;
        }

        // Bakåtkompatibel metod: återlämna samtliga kvarvarande exemplar utan skada.
        // För delvis återlämning eller skada används ReturnItemAsync ovan.
        public async Task<bool> ReturnAsync(int rentalId)
        {
            await using var db = factory.CreateDbContext(Array.Empty<string>());
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            Rental? rental = await db.Rentals.Include(r => r.RentalItems)
                .SingleOrDefaultAsync(r => r.RentalId == rentalId);
            if (rental == null || rental.Status != "Uthyrd") return false;

            DateTime now = DateTime.Now;
            var outstandingItems = rental.RentalItems.Where(ri => ri.Status == "Uthyrd").ToList();
            int[] equipmentIds = outstandingItems.Select(ri => ri.EquipmentItemId).ToArray();
            var equipmentItems = await db.EquipmentItems
                .Where(e => equipmentIds.Contains(e.EquipmentItemId))
                .ToDictionaryAsync(e => e.EquipmentItemId);
            if (equipmentItems.Count != equipmentIds.Distinct().Count())
                throw new InvalidOperationException("Ett eller flera utrustningsexemplar saknas.");

            foreach (RentalItem item in outstandingItems)
            {
                item.Status = "Återlämnad";
                item.ReturnedAt = now;
                item.IsDamaged = false;
                item.DamageNotes = "";
                equipmentItems[item.EquipmentItemId].Status = "Tillgänglig";
            }
            if (!rental.RentalItems.All(ri => ri.Status == "Återlämnad"))
                throw new InvalidOperationException("Alla exemplar kan inte markeras som återlämnade.");

            rental.Status = "Återlämnad";
            rental.UpdatedAt = now;
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return true;
        }

        private static void ValidateInput(DateTime startDate, DateTime endDate,
            IReadOnlyCollection<RentalSelection> selections)
        {
            int days = (endDate.Date - startDate.Date).Days;
            if (days < 1)
                throw new ArgumentException("Återlämningsdatum måste vara senare än hämtningsdatum.");
            if (selections == null || selections.Count == 0)
                throw new ArgumentException("Välj minst ett utrustningsexemplar.");
            if (selections.Any(s => s.EquipmentItemId <= 0 || string.IsNullOrWhiteSpace(s.ProductCode)))
                throw new ArgumentException("Ogiltigt utrustningsexemplar eller prisprodukt.");
            if (selections.Select(s => s.EquipmentItemId).Distinct().Count() != selections.Count)
                throw new ArgumentException("Samma exemplar har valts flera gånger.");
        }

        private static async Task EnsureNoOverlappingRentalsAsync(
            SkiCenterDbContext db, int[] ids, DateTime from, DateTime to)
        {
            bool overlap = await db.RentalItems.AnyAsync(ri =>
                ids.Contains(ri.EquipmentItemId) &&
                ri.Rental != null &&
                ri.Rental.Status != "Avbokad" &&
                ri.Rental.Status != "Återlämnad" &&
                ri.Status != "Återlämnad" && ri.Status != "Avbokad" &&
                ri.Rental.StartDate < to && ri.Rental.EndDate > from);
            if (overlap)
                throw new InvalidOperationException("Minst ett exemplar är redan bokat under den valda perioden.");
        }

        private static async Task<List<PriceQuote>> QuoteInternalAsync(
            SkiCenterDbContext db, DateTime from, DateTime to,
            IReadOnlyCollection<RentalSelection> selections)
        {
            int days = (to - from).Days;
            int[] ids = selections.Select(s => s.EquipmentItemId).ToArray();
            var items = await db.EquipmentItems.AsNoTracking()
                .Where(i => ids.Contains(i.EquipmentItemId))
                .Select(i => new {
                    i.EquipmentItemId,
                    i.ItemNumber,
                    i.EquipmentTypeId,
                    i.IsActive,
                    i.Status,
                    i.Brand,
                    i.Model,
                    Category = i.EquipmentType != null ? i.EquipmentType.Name : ""
                })
                .ToListAsync();
            if (items.Count != ids.Length || items.Any(i => !i.IsActive || i.Status != "Tillgänglig"))
                throw new InvalidOperationException("Ett valt exemplar finns inte eller är ur drift.");

            // Skoter: Bilaga 1 anger endast 1, 3 och 5 dagar. Ingen gissad mellanprisregel.
            if (items.Any(i => i.Category == "Skoter") && days != 1 && days != 3 && days != 5)
                throw new InvalidOperationException("Skoter kan bara prissättas för 1, 3 eller 5 hyrdagar enligt prislistan. Välj en sådan period.");

            // Projektregel för längre uthyrning: hela femdagarsblock + återstående 1–4 dagar.
            // Varje del prissätts med den faktiska prispost som gäller för just delens datum.
            // Exempel: 7 dagar = 5 dagar + 2 dagar, INTE sju gånger dagspriset.
            var periods = new List<(DateTime From, DateTime To, int Days)>();
            DateTime cursor = from;
            while (cursor < to)
            {
                int segmentDays = Math.Min(5, (to - cursor).Days);
                DateTime segmentEnd = cursor.AddDays(segmentDays);
                periods.Add((cursor, segmentEnd, segmentDays));
                cursor = segmentEnd;
            }

            var codes = selections.Select(s => s.ProductCode.Trim()).Distinct().ToArray();
            var requiredDays = periods.Select(p => p.Days).Distinct().ToArray();
            var prices = await db.Prices.AsNoTracking()
                .Include(p => p.PriceList)
                .Where(p => p.ServiceType == "Equipment" && p.IsActive &&
                    p.RentalDays.HasValue && requiredDays.Contains(p.RentalDays.Value) &&
                    codes.Contains(p.ProductCode) &&
                    p.ValidFrom < to && p.ValidTo >= from &&
                    p.PriceList != null && p.PriceList.IsActive &&
                    p.PriceList.ValidFrom < to && p.PriceList.ValidTo >= from)
                .ToListAsync();

            List<PriceQuote> result = new();
            foreach (var selection in selections)
            {
                var item = items.Single(i => i.EquipmentItemId == selection.EquipmentItemId);
                string code = selection.ProductCode.Trim();
                if (item.Category == "Skoter")
                {
                    string? actualCode = (item.Brand ?? "").Trim().Equals("Lynx", StringComparison.OrdinalIgnoreCase) &&
                        (item.Model ?? "").Trim().Equals("50", StringComparison.OrdinalIgnoreCase)
                        ? "SNOWMOBILE_LYNX_50"
                        : (item.Brand ?? "").Trim().Equals("Yamaha", StringComparison.OrdinalIgnoreCase) &&
                          (item.Model ?? "").Trim().Equals("Viking", StringComparison.OrdinalIgnoreCase)
                          ? "SNOWMOBILE_YAMAHA_VIKING" : null;
                    if (actualCode == null || !code.Equals(actualCode, StringComparison.Ordinal))
                        throw new InvalidOperationException($"Skoter {item.ItemNumber} saknar verifierad modell eller har fel prisvariant. Kontrollera märke och modell i utrustningsregistret.");
                }
                else if (code.StartsWith("SNOWMOBILE_", StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("Skoterpris kan bara användas för en skoter.");
                }
                decimal total = 0m;
                foreach (var period in periods)
                {
                    // Slutdatum är exklusivt. Priset måste gälla t.o.m. sista hyresdagen.
                    DateTime lastDay = period.To.AddDays(-1);
                    var matching = prices.Where(p =>
                        p.ProductCode == code &&
                        p.EquipmentTypeId == item.EquipmentTypeId &&
                        p.RentalDays == period.Days &&
                        p.ValidFrom.Date <= period.From && p.ValidTo.Date >= lastDay &&
                        p.PriceList != null && p.PriceList.ValidFrom.Date <= period.From &&
                        p.PriceList.ValidTo.Date >= lastDay &&
                        !p.ProductCode.EndsWith("PACKAGE", StringComparison.Ordinal))
                        .ToList();
                    if (matching.Count != 1)
                        throw new InvalidOperationException(
                            $"Saknar entydigt pris för {item.ItemNumber} ({code}), " +
                            $"{period.Days} dagar ({period.From:yyyy-MM-dd}–{period.To:yyyy-MM-dd}).");
                    total += matching[0].Amount;
                }
                result.Add(new PriceQuote
                {
                    EquipmentItemId = item.EquipmentItemId,
                    ItemNumber = item.ItemNumber,
                    ProductCode = code,
                    UnitPrice = total
                });
            }
            return result;
        }
    }
}
