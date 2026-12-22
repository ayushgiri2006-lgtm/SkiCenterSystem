using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Services
{
    // PB19 Prislistor + PB08 Prishistorik. Bokningar sparar sitt eget pris och påverkas aldrig.
    public class AdminPriceService
    {
        public const string AllServices = "Alla tjänster";

        // =========================================================
        // RADER FÖR VISNING
        // =========================================================

        public sealed class PriceListRow
        {
            public int PriceListId { get; init; }
            public string Name { get; init; } = "";
            public string Description { get; init; } = "";
            public DateTime ValidFrom { get; init; }
            public DateTime ValidTo { get; init; }
            public bool IsActive { get; init; }
            public int PriceCount { get; init; }
            public string PeriodText => $"{ValidFrom:yyyy-MM-dd} – {ValidTo:yyyy-MM-dd}";
            public string StatusText => IsActive ? "Aktiv" : "Inaktiv";
            public string Display => $"{Name}  ({PeriodText})";
        }

        public sealed class PriceRow
        {
            public int PriceId { get; init; }
            public int PriceListId { get; init; }
            public string PriceListName { get; init; } = "";
            public string ServiceType { get; init; } = "";
            public string ServiceText => ServiceDisplayName(ServiceType);
            public string Article { get; init; } = "";
            public string ProductCode { get; init; } = "";
            public string BookingPeriod { get; init; } = "";
            public int? WeekNumber { get; init; }
            public int? RentalDays { get; init; }
            public string PeriodDetail { get; init; } = "";
            public string PriceUnit { get; init; } = "";
            public decimal Amount { get; init; }
            public string AmountText => Amount.ToString("N2", Sv) + " kr";
            public decimal VatRate { get; init; }
            public string VatText => VatRate.ToString("0.##", Sv) + " %";
            public DateTime ValidFrom { get; init; }
            public DateTime ValidTo { get; init; }
            public string ValidText => $"{ValidFrom:yyyy-MM-dd} – {ValidTo:yyyy-MM-dd}";
            public bool IsActive { get; init; }
            public bool IsCurrent { get; init; }
            public string StatusText => !IsActive ? "Inaktiv" : IsCurrent ? "Gäller nu" : ValidFrom.Date > DateTime.Today ? "Kommande" : "Historisk";
        }

        public sealed class ChangeResult
        {
            public bool CreatedNewVersion { get; init; }
            public int ResultingPriceId { get; init; }
            public string Message { get; init; } = "";
        }

        private static readonly CultureInfo Sv = CultureInfo.GetCultureInfo("sv-SE");

        public static string ServiceDisplayName(string serviceType) => serviceType switch
        {
            "Accommodation" => "Boende",
            "Equipment" => "Skidshop",
            "SkiSchool" => "Skidskola",
            "" => "–",
            _ => serviceType
        };

        public static IReadOnlyList<decimal> AllowedVatRates { get; } = new[] { 0m, 6m, 12m, 25m };

        // =========================================================
        // LÄSA
        // =========================================================

        public async Task<List<PriceListRow>> GetPriceListsAsync()
        {
            await using SkiCenterDbContext db = CreateContext();

            return await db.PriceLists
                .AsNoTracking()
                .OrderByDescending(pl => pl.ValidFrom)
                .ThenBy(pl => pl.Name)
                .Select(pl => new PriceListRow
                {
                    PriceListId = pl.PriceListId,
                    Name = pl.Name,
                    Description = pl.Description,
                    ValidFrom = pl.ValidFrom,
                    ValidTo = pl.ValidTo,
                    IsActive = pl.IsActive,
                    PriceCount = pl.Prices.Count
                })
                .ToListAsync();
        }

        public async Task<List<string>> GetServiceTypesAsync()
        {
            await using SkiCenterDbContext db = CreateContext();
            var types = await db.Prices.AsNoTracking()
                .Select(p => p.ServiceType)
                .Distinct()
                .ToListAsync();
            return types.OrderBy(t => t).ToList();
        }

        // Hämtar priser. onlyCurrent = bara gällande och kommande.
        public async Task<List<PriceRow>> GetPricesAsync(
            int? priceListId,
            string? serviceType,
            string? search,
            bool onlyCurrent)
        {
            await using SkiCenterDbContext db = CreateContext();

            IQueryable<Price> query = db.Prices
                .AsNoTracking()
                .Include(p => p.PriceList)
                .Include(p => p.AccommodationType)
                .Include(p => p.EquipmentType);

            if (priceListId.HasValue)
                query = query.Where(p => p.PriceListId == priceListId.Value);

            if (!string.IsNullOrWhiteSpace(serviceType) && serviceType != AllServices)
                query = query.Where(p => p.ServiceType == serviceType);

            DateTime today = DateTime.Today;
            if (onlyCurrent)
                query = query.Where(p => p.IsActive && p.ValidTo >= today);

            var prices = await query.ToListAsync();

            var rows = prices.Select(p => ToRow(p, today));

            if (!string.IsNullOrWhiteSpace(search))
            {
                string term = search.Trim();
                rows = rows.Where(r =>
                    (r.Article + " " + r.ProductCode + " " + r.BookingPeriod + " " +
                     r.PeriodDetail + " " + r.PriceListName + " " + r.ServiceText)
                    .Contains(term, StringComparison.OrdinalIgnoreCase));
            }

            return rows
                .OrderBy(r => r.ServiceText)
                .ThenBy(r => r.Article)
                .ThenBy(r => r.BookingPeriod)
                .ThenBy(r => r.WeekNumber ?? 0)
                .ThenBy(r => r.RentalDays ?? 0)
                .ThenBy(r => r.ValidFrom)
                .ToList();
        }

        // PB08: alla versioner av samma pris, i tidsordning.
        public async Task<List<PriceRow>> GetPriceHistoryAsync(int priceId)
        {
            await using SkiCenterDbContext db = CreateContext();

            Price price = await db.Prices.AsNoTracking()
                .FirstOrDefaultAsync(p => p.PriceId == priceId)
                ?? throw new InvalidOperationException("Prisposten hittades inte.");

            var history = await SameKey(db.Prices.AsNoTracking(), price)
                .Include(p => p.PriceList)
                .Include(p => p.AccommodationType)
                .Include(p => p.EquipmentType)
                .OrderBy(p => p.ValidFrom)
                .ThenBy(p => p.PriceId)
                .ToListAsync();

            DateTime today = DateTime.Today;
            return history.Select(p => ToRow(p, today)).ToList();
        }

        // Antal bokningar i prisets period (visas som info, de påverkas inte).
        public async Task<int> CountFrozenBookingLinesAsync(int priceId)
        {
            await using SkiCenterDbContext db = CreateContext();

            Price? p = await db.Prices.AsNoTracking().FirstOrDefaultAsync(x => x.PriceId == priceId);
            if (p == null) return 0;

            DateTime from = p.ValidFrom.Date;
            DateTime to = p.ValidTo.Date;

            return p.ServiceType switch
            {
                "Accommodation" => await db.BookingItems.AsNoTracking()
                    .CountAsync(bi => bi.ServiceType == "Accommodation" &&
                                      bi.StartDate >= from && bi.StartDate <= to),
                "Equipment" => await db.RentalItems.AsNoTracking()
                    .CountAsync(ri => ri.Rental != null &&
                                      ri.Rental.StartDate >= from && ri.Rental.StartDate <= to),
                "SkiSchool" => await db.SkiSchoolEnrollments.AsNoTracking()
                    .CountAsync(e => e.SkiSchoolCourse != null &&
                                     e.SkiSchoolCourse.StartDate >= from && e.SkiSchoolCourse.StartDate <= to),
                _ => 0
            };
        }

        // =========================================================
        // ÄNDRA PRIS (PB19 + PB08)
        // =========================================================

        // Ändrar pris från ett datum: gamla raden stängs, ny rad skapas (prishistorik).
        public async Task<ChangeResult> ChangePriceAsync(
            int priceId,
            decimal newAmount,
            decimal newVatRate,
            DateTime effectiveFrom)
        {
            ValidateAmount(newAmount);
            ValidateVat(newVatRate);
            effectiveFrom = effectiveFrom.Date;

            await using SkiCenterDbContext db = CreateContext();

            Price old = await db.Prices
                .Include(p => p.PriceList)
                .FirstOrDefaultAsync(p => p.PriceId == priceId)
                ?? throw new InvalidOperationException("Prisposten hittades inte. Den kan ha ändrats av någon annan.");

            if (!old.IsActive)
                throw new InvalidOperationException("Prisposten är inaktiv. Aktivera den först eller välj den gällande versionen.");

            if (old.Amount == newAmount && old.VatRate == newVatRate)
                throw new InvalidOperationException("Det nya priset och momsen är samma som nuvarande. Inget att spara.");

            if (effectiveFrom > old.ValidTo.Date)
                throw new InvalidOperationException(
                    $"Datumet ligger efter prispostens slutdatum ({old.ValidTo:yyyy-MM-dd}). " +
                    "Använd \"Ny säsong\" för att skapa priser för en senare period.");

            string article = await DescribeAsync(db, old);
            string before = $"{old.Amount.ToString("N2", Sv)} kr / moms {old.VatRate.ToString("0.##", Sv)} %";
            string after = $"{newAmount.ToString("N2", Sv)} kr / moms {newVatRate.ToString("0.##", Sv)} %";

            if (effectiveFrom <= old.ValidFrom.Date)
            {
                old.Amount = newAmount;
                old.VatRate = newVatRate;

                AdminAuditLogger.Add(db, "Update", "Price", old.PriceId,
                    $"Pris rättat för {article} ({old.ValidFrom:yyyy-MM-dd}–{old.ValidTo:yyyy-MM-dd}): {before} → {after}.");

                await db.SaveChangesAsync();

                return new ChangeResult
                {
                    CreatedNewVersion = false,
                    ResultingPriceId = old.PriceId,
                    Message = "Priset uppdaterades för hela prispostens period. Redan gjorda bokningar behåller sina sparade priser."
                };
            }

            var newPrice = new Price
            {
                PriceListId = old.PriceListId,
                ServiceType = old.ServiceType,
                AccommodationTypeId = old.AccommodationTypeId,
                EquipmentTypeId = old.EquipmentTypeId,
                ProductCode = old.ProductCode,
                RentalDays = old.RentalDays,
                WeekNumber = old.WeekNumber,
                BookingPeriod = old.BookingPeriod,
                PriceUnit = old.PriceUnit,
                Amount = newAmount,
                VatRate = newVatRate,
                ValidFrom = effectiveFrom,
                ValidTo = old.ValidTo,
                IsActive = true
            };

            old.ValidTo = effectiveFrom.AddDays(-1);

            await using var transaction = await db.Database.BeginTransactionAsync();

            db.Prices.Add(newPrice);
            await db.SaveChangesAsync();

            AdminAuditLogger.Add(db, "Update", "Price", newPrice.PriceId,
                $"Nytt pris för {article} från {effectiveFrom:yyyy-MM-dd}: {before} → {after}. " +
                $"Tidigare version (PriceId {old.PriceId}) gäller t.o.m. {old.ValidTo:yyyy-MM-dd}.");
            await db.SaveChangesAsync();

            await transaction.CommitAsync();

            return new ChangeResult
            {
                CreatedNewVersion = true,
                ResultingPriceId = newPrice.PriceId,
                Message = $"Nytt pris gäller från {effectiveFrom:yyyy-MM-dd}. Det tidigare priset finns kvar i prishistoriken " +
                          "och redan gjorda bokningar behåller sina sparade priser."
            };
        }

        public async Task SetPriceActiveAsync(int priceId, bool active)
        {
            await using SkiCenterDbContext db = CreateContext();

            Price price = await db.Prices.FirstOrDefaultAsync(p => p.PriceId == priceId)
                ?? throw new InvalidOperationException("Prisposten hittades inte.");

            if (price.IsActive == active) return;

            if (active)
                await EnsureNoOverlapAsync(db, price, price.ValidFrom, price.ValidTo, price.PriceId);

            price.IsActive = active;
            AdminAuditLogger.Add(db, active ? "Activate" : "Deactivate", "Price", price.PriceId,
                $"Prispost {await DescribeAsync(db, price)} ({price.ValidFrom:yyyy-MM-dd}–{price.ValidTo:yyyy-MM-dd}) " +
                (active ? "aktiverades." : "inaktiverades."));
            await db.SaveChangesAsync();
        }

        // =========================================================
        // NY PRISPOST (framtida utbyggnad, PB19)
        // =========================================================

        public sealed class NewPriceInput
        {
            public int PriceListId { get; set; }
            public string ServiceType { get; set; } = "";
            public string ProductCode { get; set; } = "";
            public string BookingPeriod { get; set; } = "";
            public string PriceUnit { get; set; } = "";
            public int? RentalDays { get; set; }
            public int? WeekNumber { get; set; }
            public int? AccommodationTypeId { get; set; }
            public int? EquipmentTypeId { get; set; }
            public decimal Amount { get; set; }
            public decimal VatRate { get; set; }
            public DateTime ValidFrom { get; set; }
            public DateTime ValidTo { get; set; }
        }

        // Ny prispost, t.ex. för en ny tjänst (framtida utbyggnad).
        public async Task<int> AddPriceAsync(NewPriceInput input)
        {
            string serviceType = (input.ServiceType ?? "").Trim();
            string productCode = (input.ProductCode ?? "").Trim().ToUpperInvariant();

            if (serviceType.Length == 0 || serviceType.Length > 100)
                throw new InvalidOperationException("Ange tjänstetyp (högst 100 tecken).");
            if (productCode.Length == 0 || productCode.Length > 80)
                throw new InvalidOperationException("Ange produktkod (högst 80 tecken), t.ex. GUIDED_TOUR.");
            if (input.ValidTo.Date < input.ValidFrom.Date)
                throw new InvalidOperationException("Slutdatum kan inte vara före startdatum.");
            if (input.RentalDays is <= 0)
                throw new InvalidOperationException("Antal dagar måste vara större än 0.");
            if (input.WeekNumber is < 1 or > 53)
                throw new InvalidOperationException("Veckonummer måste vara 1–53.");
            ValidateAmount(input.Amount);
            ValidateVat(input.VatRate);

            await using SkiCenterDbContext db = CreateContext();

            PriceList list = await db.PriceLists.FirstOrDefaultAsync(pl => pl.PriceListId == input.PriceListId)
                ?? throw new InvalidOperationException("Välj en prislista.");

            if (input.ValidFrom.Date < list.ValidFrom.Date || input.ValidTo.Date > list.ValidTo.Date)
                throw new InvalidOperationException(
                    $"Giltighetstiden måste ligga inom prislistans period {list.ValidFrom:yyyy-MM-dd} – {list.ValidTo:yyyy-MM-dd}.");

            var price = new Price
            {
                PriceListId = list.PriceListId,
                ServiceType = serviceType,
                ProductCode = productCode,
                BookingPeriod = (input.BookingPeriod ?? "").Trim(),
                PriceUnit = (input.PriceUnit ?? "").Trim(),
                RentalDays = input.RentalDays,
                WeekNumber = input.WeekNumber,
                AccommodationTypeId = input.AccommodationTypeId,
                EquipmentTypeId = input.EquipmentTypeId,
                Amount = input.Amount,
                VatRate = input.VatRate,
                ValidFrom = input.ValidFrom.Date,
                ValidTo = input.ValidTo.Date,
                IsActive = true
            };

            await EnsureNoOverlapAsync(db, price, price.ValidFrom, price.ValidTo, null);

            db.Prices.Add(price);
            await db.SaveChangesAsync();

            AdminAuditLogger.Add(db, "Create", "Price", price.PriceId,
                $"Ny prispost {ServiceDisplayName(serviceType)} {productCode} i \"{list.Name}\": " +
                $"{price.Amount.ToString("N2", Sv)} kr, {price.ValidFrom:yyyy-MM-dd}–{price.ValidTo:yyyy-MM-dd}.");
            await db.SaveChangesAsync();

            return price.PriceId;
        }

        // =========================================================
        // PRISLISTOR
        // =========================================================

        // Beskrivning och aktiv kan ändras. Namn och period är låsta.
        public async Task UpdatePriceListAsync(int priceListId, string description, bool isActive)
        {
            description = (description ?? "").Trim();
            if (description.Length > 500)
                throw new InvalidOperationException("Beskrivningen får vara högst 500 tecken.");

            await using SkiCenterDbContext db = CreateContext();

            PriceList list = await db.PriceLists.FirstOrDefaultAsync(pl => pl.PriceListId == priceListId)
                ?? throw new InvalidOperationException("Prislistan hittades inte.");

            var changes = new List<string>();
            if (list.Description != description) changes.Add("beskrivning");
            if (list.IsActive != isActive) changes.Add(isActive ? "aktiverad" : "inaktiverad");
            if (changes.Count == 0) return;

            list.Description = description;
            list.IsActive = isActive;

            AdminAuditLogger.Add(db, "Update", "PriceList", list.PriceListId,
                $"Prislistan \"{list.Name}\" ändrades: {string.Join(", ", changes)}.");
            await db.SaveChangesAsync();
        }

        // Ny säsong: kopierar gällande priser till en ny prislista, med valfri %-justering.
        public async Task<(int PriceListId, int CopiedPrices)> CreateSeasonFromAsync(
            int sourcePriceListId,
            string newName,
            DateTime validFrom,
            DateTime validTo,
            decimal percentChange,
            string description)
        {
            newName = (newName ?? "").Trim();
            description = (description ?? "").Trim();
            validFrom = validFrom.Date;
            validTo = validTo.Date;

            if (newName.Length < 3 || newName.Length > 150)
                throw new InvalidOperationException("Ange ett namn på 3–150 tecken för den nya prislistan.");
            if (validTo < validFrom)
                throw new InvalidOperationException("Slutdatum kan inte vara före startdatum.");
            if ((validTo - validFrom).TotalDays > 366)
                throw new InvalidOperationException("En säsong kan vara högst ett år lång.");
            if (percentChange < -50m || percentChange > 100m)
                throw new InvalidOperationException("Prisjusteringen måste ligga mellan −50 % och +100 %.");

            await using SkiCenterDbContext db = CreateContext();

            PriceList source = await db.PriceLists.AsNoTracking()
                .FirstOrDefaultAsync(pl => pl.PriceListId == sourcePriceListId)
                ?? throw new InvalidOperationException("Välj vilken prislista som ska kopieras.");

            if (await db.PriceLists.AnyAsync(pl => pl.Name == newName))
                throw new InvalidOperationException($"Det finns redan en prislista som heter \"{newName}\".");

            if (validFrom <= source.ValidTo.Date && validTo >= source.ValidFrom.Date)
                throw new InvalidOperationException(
                    $"Den nya perioden överlappar källistans period ({source.ValidFrom:yyyy-MM-dd} – {source.ValidTo:yyyy-MM-dd}). " +
                    "Välj en period efter den gamla, eller använd \"Ändra pris\" för ändringar inom samma säsong.");

            var sourcePrices = await db.Prices.AsNoTracking()
                .Where(p => p.PriceListId == sourcePriceListId && p.IsActive)
                .ToListAsync();

            // Endast senaste versionen per nyckel (inte stängda historiska rader).
            var latest = sourcePrices
                .GroupBy(KeyOf)
                .Select(g => g.OrderByDescending(p => p.ValidFrom).First())
                .ToList();

            if (latest.Count == 0)
                throw new InvalidOperationException("Källistan innehåller inga aktiva priser att kopiera.");

            // Kontrollera överlapp mot befintliga priser i andra listor för samma nycklar.
            var overlapping = await db.Prices.AsNoTracking()
                .Where(p => p.IsActive && p.ValidFrom <= validTo && p.ValidTo >= validFrom)
                .ToListAsync();
            var overlapKeys = overlapping.Select(KeyOf).ToHashSet();
            int conflicts = latest.Count(p => overlapKeys.Contains(KeyOf(p)));
            if (conflicts > 0)
                throw new InvalidOperationException(
                    $"{conflicts} priser finns redan för den valda perioden i en annan prislista. " +
                    "Kontrollera prislistorna så att samma artikel inte får två priser samtidigt.");

            decimal factor = 1m + percentChange / 100m;

            await using var transaction = await db.Database.BeginTransactionAsync();

            var list = new PriceList
            {
                Name = newName,
                Description = description.Length > 0
                    ? description
                    : $"Kopierad från \"{source.Name}\"" +
                      (percentChange != 0m ? $" med {percentChange.ToString("+0.##;-0.##", Sv)} %." : "."),
                ValidFrom = validFrom,
                ValidTo = validTo,
                IsActive = true
            };
            db.PriceLists.Add(list);
            await db.SaveChangesAsync();

            foreach (Price p in latest)
            {
                decimal amount = percentChange == 0m
                    ? p.Amount
                    : Math.Round(p.Amount * factor, 0, MidpointRounding.AwayFromZero);

                db.Prices.Add(new Price
                {
                    PriceListId = list.PriceListId,
                    ServiceType = p.ServiceType,
                    AccommodationTypeId = p.AccommodationTypeId,
                    EquipmentTypeId = p.EquipmentTypeId,
                    ProductCode = p.ProductCode,
                    RentalDays = p.RentalDays,
                    WeekNumber = p.WeekNumber,
                    BookingPeriod = p.BookingPeriod,
                    PriceUnit = p.PriceUnit,
                    Amount = amount,
                    VatRate = p.VatRate,
                    ValidFrom = validFrom,
                    ValidTo = validTo,
                    IsActive = true
                });
            }

            AdminAuditLogger.Add(db, "Create", "PriceList", list.PriceListId,
                $"Ny prislista \"{newName}\" ({validFrom:yyyy-MM-dd}–{validTo:yyyy-MM-dd}) skapad från \"{source.Name}\" " +
                $"med {latest.Count} priser, justering {percentChange.ToString("0.##", Sv)} %.");

            await db.SaveChangesAsync();
            await transaction.CommitAsync();

            return (list.PriceListId, latest.Count);
        }

        // =========================================================
        // HJÄLPMETODER
        // =========================================================

        // Nyckel som identifierar "samma artikel/prisvariant" över tid.
        private static (string, int?, int?, string, int?, int?, string) KeyOf(Price p)
            => (p.ServiceType, p.AccommodationTypeId, p.EquipmentTypeId,
                p.ProductCode ?? "", p.RentalDays, p.WeekNumber, p.BookingPeriod ?? "");

        private static IQueryable<Price> SameKey(IQueryable<Price> query, Price p)
            => query.Where(x =>
                x.ServiceType == p.ServiceType &&
                x.AccommodationTypeId == p.AccommodationTypeId &&
                x.EquipmentTypeId == p.EquipmentTypeId &&
                x.ProductCode == p.ProductCode &&
                x.RentalDays == p.RentalDays &&
                x.WeekNumber == p.WeekNumber &&
                x.BookingPeriod == p.BookingPeriod);

        private static async Task EnsureNoOverlapAsync(
            SkiCenterDbContext db, Price key, DateTime from, DateTime to, int? exceptPriceId)
        {
            bool overlap = await SameKey(db.Prices.AsNoTracking(), key)
                .AnyAsync(x => x.IsActive &&
                               (exceptPriceId == null || x.PriceId != exceptPriceId.Value) &&
                               x.ValidFrom <= to && x.ValidTo >= from);

            if (overlap)
                throw new InvalidOperationException(
                    "Det finns redan ett aktivt pris för samma artikel under hela eller delar av perioden. " +
                    "Två priser får inte gälla samtidigt. Använd \"Ändra pris\" på den befintliga posten i stället.");
        }

        private static PriceRow ToRow(Price p, DateTime today)
        {
            string article = p.ServiceType switch
            {
                "Accommodation" => p.AccommodationType?.Name ?? "Boende",
                "Equipment" => IsKnownCode(p.ProductCode)
                    ? FriendlyCode(p.ProductCode)
                    : p.EquipmentType?.Name ?? FriendlyCode(p.ProductCode),
                "SkiSchool" => FriendlyCode(p.ProductCode),
                _ => FriendlyCode(p.ProductCode)
            };

            var details = new List<string>();
            if (p.WeekNumber.HasValue) details.Add($"v. {p.WeekNumber}");
            if (!string.IsNullOrWhiteSpace(p.BookingPeriod)) details.Add(PeriodText(p.BookingPeriod));
            else if (p.RentalDays.HasValue) details.Add($"{p.RentalDays} dagar");

            return new PriceRow
            {
                PriceId = p.PriceId,
                PriceListId = p.PriceListId,
                PriceListName = p.PriceList?.Name ?? "",
                ServiceType = p.ServiceType,
                Article = article,
                ProductCode = p.ProductCode ?? "",
                BookingPeriod = p.BookingPeriod ?? "",
                WeekNumber = p.WeekNumber,
                RentalDays = p.RentalDays,
                PeriodDetail = string.Join(" · ", details),
                PriceUnit = p.PriceUnit,
                Amount = p.Amount,
                VatRate = p.VatRate,
                ValidFrom = p.ValidFrom,
                ValidTo = p.ValidTo,
                IsActive = p.IsActive,
                IsCurrent = p.IsActive && p.ValidFrom.Date <= today && p.ValidTo.Date >= today
            };
        }

        private static string PeriodText(string period) => period switch
        {
            "MonWed" => "Mån–ons",
            "ThuFri" => "Tors–fre",
            "MonFri" => "Mån–fre",
            _ => period
        };

        private static string FriendlyCode(string? code) => (code ?? "") switch
        {
            "SKISCHOOL_GROUP_GREEN" => "Grupplektion grön",
            "SKISCHOOL_GROUP_BLUE" => "Grupplektion blå",
            "SKISCHOOL_GROUP_RED" => "Grupplektion röd",
            "SKISCHOOL_GROUP_BLACK" => "Grupplektion svart",
            "SKISCHOOL_PRIVATE" => "Privatlektion",
            "HELMET" => "Hjälm",
            "SLED_NILAPULKA" => "Nilapulka",
            "SNOWMOBILE_LYNX_50" => "Skoter Lynx 50",
            "SNOWMOBILE_YAMAHA_VIKING" => "Skoter Yamaha Viking",
            "" => "–",
            string other => other.Replace('_', ' ')
        };

        private static bool IsKnownCode(string? code)
            => FriendlyCode(code) != (code ?? "").Replace('_', ' ');

        private static async Task<string> DescribeAsync(SkiCenterDbContext db, Price p)
        {
            string name = p.ServiceType switch
            {
                "Accommodation" when p.AccommodationTypeId.HasValue =>
                    await db.AccommodationTypes.Where(t => t.AccommodationTypeId == p.AccommodationTypeId)
                        .Select(t => t.Name).FirstOrDefaultAsync() ?? "Boende",
                "Equipment" when p.EquipmentTypeId.HasValue && !string.IsNullOrEmpty(p.ProductCode) =>
                    FriendlyCode(p.ProductCode),
                _ => FriendlyCode(p.ProductCode)
            };

            var parts = new List<string> { ServiceDisplayName(p.ServiceType), name };
            if (p.WeekNumber.HasValue) parts.Add($"v. {p.WeekNumber}");
            if (!string.IsNullOrWhiteSpace(p.BookingPeriod)) parts.Add(PeriodText(p.BookingPeriod));
            return string.Join(" ", parts);
        }

        private static void ValidateAmount(decimal amount)
        {
            if (amount <= 0m)
                throw new InvalidOperationException("Priset kan inte vara negativt.");
            if (amount > 1_000_000m)
                throw new InvalidOperationException("Priset är orimligt högt. Kontrollera beloppet.");
            if (decimal.Round(amount, 2) != amount)
                throw new InvalidOperationException("Priset får ha högst två decimaler.");
        }

        private static void ValidateVat(decimal vat)
        {
            if (!AllowedVatRates.Contains(vat))
                throw new InvalidOperationException("Momssatsen måste vara 0, 6, 12 eller 25 %.");
        }

        private static SkiCenterDbContext CreateContext()
            => new SkiCenterDbContextFactory().CreateDbContext(Array.Empty<string>());
    }
}