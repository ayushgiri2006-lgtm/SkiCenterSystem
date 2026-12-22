using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Database
{
    public static class DatabaseSeeder
    {
        public static async Task SeedAsync()
        {
            SkiCenterDbContextFactory contextFactory =
                new SkiCenterDbContextFactory();

            await using SkiCenterDbContext context =
                contextFactory.CreateDbContext(
                    Array.Empty<string>());

            // Snabb kontroll vid programstart.
            // Om all grunddata redan finns ska vi INTE köra hela seedningen igen.
            // Det gör inloggning/start mycket snabbare och undviker onödiga
            // databasfrågor varje gång programmet öppnas.
            if (await IsBaseDataAlreadySeededAsync(context))
            {
                // Komplettera bara eventuella saknade skidstavar.
                // Rör inte boenden, priser, kunder eller bokningar vid en normal start.
                int poleCount = await context.EquipmentItems
                    .AsNoTracking()
                    .CountAsync(item =>
                        item.ItemNumber.StartsWith("AST") ||
                        item.ItemNumber.StartsWith("LST"));

                if (poleCount < 600)
                {
                    await SeedEquipmentAsync(context);
                }

                // Skidshoppriser läggs till oberoende av att grunddata redan finns.
                // Metoden lägger bara till saknade prisposter och ändrar inget befintligt.
                await SeedEquipmentPricesAsync(context);
                await SeedSkiSchoolPricesAsync(context);
                await SeedSkiSchoolCatalogAsync(context);
                return;
            }

            // 1. Säkerställ boendetyper
            await SeedAccommodationTypesAsync(context);

            // 2. Lägg in Ski-Centers riktiga logipriser i databasen
            await SeedAccommodationPricesAsync(context);

            // 3. Säkerställ Ski-Centers riktiga boendeobjekt
            await SeedAccommodationsAsync(context);

            // 4. Lägg in alla artikelbenämningar för skidshop/skoter
            await SeedEquipmentAsync(context);

            // Utrustningspriser från Bilaga 1 (utan påverkan på logipriser).
            await SeedEquipmentPricesAsync(context);
            await SeedSkiSchoolPricesAsync(context);
            await SeedSkiSchoolCatalogAsync(context);

            // 5. Lägg in alla konferenslokaler från Bilaga 2
            await SeedConferenceRoomsAsync(context);

            // 6. Rensa gamla DEMO-bokningar och äldre demokunder
            await CleanDemoDataAsync(context);

            // 7. Säkerställ en ren uppsättning demokunder
            await SeedCustomersAsync(context);

            // 8. Lägg till realistiska demobokningar
            await SeedBookingsAsync(context);

            // 9. Rensa gamla testboenden om det är säkert
            await RemoveOldTestAccommodationsAsync(context);
        }


        // =========================================================
        // SNABB STARTKONTROLL
        // =========================================================

        private static async Task<bool> IsBaseDataAlreadySeededAsync(
            SkiCenterDbContext context)
        {
            // Bilaga 2:
            // 350 AS + 150 LS + 500 AP + 200 LP +
            // 85 SB + 90 SS + 15 skotrar = 1 390 grundartiklar.
            // Därtill 425 alpinstavar och 175 längdstavar = totalt 1 990.
            // Grundkontrollen lämnas på 1 390 så en befintlig installation
            // endast kompletterar skidstavar utan att köra övrig seedning.
            int equipmentCount =
                await context.EquipmentItems
                    .AsNoTracking()
                    .CountAsync();

            if (equipmentCount < 1390)
            {
                return false;
            }

            // Boende:
            // 50 LI + 35 LII + 125 Camping = 210 objekt.
            int accommodationCount =
                await context.Accommodations
                    .AsNoTracking()
                    .CountAsync(a =>
                        a.AccommodationNumber.StartsWith("LI") ||
                        a.AccommodationNumber.StartsWith("LII") ||
                        a.AccommodationNumber.StartsWith("Camp"));

            if (accommodationCount < 210)
            {
                return false;
            }

            // Konferens:
            // 3 stora + 5 små = 8 lokaler.
            int conferenceRoomCount =
                await context.ConferenceRooms
                    .AsNoTracking()
                    .CountAsync();

            if (conferenceRoomCount < 8)
            {
                return false;
            }

            // Komplett logiprislista innehåller 408 rader.
            int accommodationPriceCount =
                await context.Prices
                    .AsNoTracking()
                    .CountAsync(price =>
                        price.ServiceType == "Accommodation");

            if (accommodationPriceCount < 304)
            {
                return false;
            }

            // All viktig grunddata finns redan.
            // Seedern kan därför avslutas direkt.
            return true;
        }


        // =========================================================
        // RENSA CAMPING FRÅN DATABASEN
        // =========================================================

        private static async Task RemoveCampingDataAsync(
            SkiCenterDbContext context)
        {
            AccommodationType? campingType =
                await context.AccommodationTypes
                    .FirstOrDefaultAsync(
                        type => type.Name == "Camping");

            if (campingType == null)
            {
                return;
            }

            int campingTypeId =
                campingType.AccommodationTypeId;

            // Säkerhet: ta bara bort campingboenden som inte används
            // av någon bokningsrad.
            List<Accommodation> campingAccommodations =
                await context.Accommodations
                    .Where(a =>
                        a.AccommodationTypeId == campingTypeId ||
                        a.AccommodationNumber.StartsWith("Camp"))
                    .ToListAsync();

            if (campingAccommodations.Count > 0)
            {
                List<int> campingAccommodationIds =
                    campingAccommodations
                        .Select(a => a.AccommodationId)
                        .ToList();

                HashSet<int> usedAccommodationIds =
                    (await context.BookingItems
                        .Where(item =>
                            item.AccommodationId.HasValue &&
                            campingAccommodationIds.Contains(
                                item.AccommodationId.Value))
                        .Select(item =>
                            item.AccommodationId!.Value)
                        .Distinct()
                        .ToListAsync())
                    .ToHashSet();

                List<Accommodation> removableCamping =
                    campingAccommodations
                        .Where(a =>
                            !usedAccommodationIds.Contains(
                                a.AccommodationId))
                        .ToList();

                if (removableCamping.Count > 0)
                {
                    context.Accommodations.RemoveRange(
                        removableCamping);

                    await context.SaveChangesAsync();
                }

                // Om en campingplats används av en riktig bokning
                // raderar vi inte historiken automatiskt.
                if (usedAccommodationIds.Count > 0)
                {
                    return;
                }
            }

            List<Price> campingPrices =
                await context.Prices
                    .Where(p =>
                        p.AccommodationTypeId ==
                        campingTypeId)
                    .ToListAsync();

            if (campingPrices.Count > 0)
            {
                context.Prices.RemoveRange(
                    campingPrices);

                await context.SaveChangesAsync();
            }

            bool campingStillExists =
                await context.Accommodations.AnyAsync(
                    a =>
                        a.AccommodationTypeId ==
                        campingTypeId);

            if (!campingStillExists)
            {
                context.AccommodationTypes.Remove(
                    campingType);

                await context.SaveChangesAsync();
            }
        }


        // =========================================================
        // BOENDETYPER
        // =========================================================

        private static async Task SeedAccommodationTypesAsync(
            SkiCenterDbContext context)
        {
            bool apartmentTypeOneExists =
                await context.AccommodationTypes.AnyAsync(
                    type => type.Name == "Lägenhet I");

            if (!apartmentTypeOneExists)
            {
                AccommodationType apartmentTypeOne =
                    new AccommodationType
                    {
                        Name = "Lägenhet I",

                        Description =
                            "Enrumslägenhet med kök, " +
                            "4 bäddar, 50 m²."
                    };

                context.AccommodationTypes.Add(
                    apartmentTypeOne);
            }


            bool apartmentTypeTwoExists =
                await context.AccommodationTypes.AnyAsync(
                    type => type.Name == "Lägenhet II");

            if (!apartmentTypeTwoExists)
            {
                AccommodationType apartmentTypeTwo =
                    new AccommodationType
                    {
                        Name = "Lägenhet II",

                        Description =
                            "Tvårumslägenhet med kök, " +
                            "6 bäddar, 70 m²."
                    };

                context.AccommodationTypes.Add(
                    apartmentTypeTwo);
            }

            bool campingTypeExists =
                await context.AccommodationTypes.AnyAsync(
                    type => type.Name == "Camping");

            if (!campingTypeExists)
            {
                AccommodationType campingType =
                    new AccommodationType
                    {
                        Name = "Camping",
                        Description =
                            "Campingplats enligt Ski-Centers Bilaga 2."
                    };

                context.AccommodationTypes.Add(
                    campingType);
            }

            await context.SaveChangesAsync();
        }


        // =========================================================
        // PRISLISTA - LOGI
        // =========================================================

        private static async Task SeedAccommodationPricesAsync(
            SkiCenterDbContext context)
        {
            const string priceListName =
                "Ski-Center Logipriser 2026";

            PriceList? priceList =
                await context.PriceLists
                    .Include(pl => pl.Prices)
                    .FirstOrDefaultAsync(
                        pl => pl.Name == priceListName);

            if (priceList == null)
            {
                priceList =
                    new PriceList
                    {
                        Name = priceListName,
                        ValidFrom = new DateTime(2026, 1, 1),
                        ValidTo = new DateTime(2026, 12, 31),
                        IsActive = true,
                        Description =
                            "Logipriser enligt Ski-Centers Bilaga 1 - priser."
                    };

                context.PriceLists.Add(priceList);
                await context.SaveChangesAsync();
            }
            else
            {
                priceList.ValidFrom =
                    new DateTime(2026, 1, 1);

                priceList.ValidTo =
                    new DateTime(2026, 12, 31);

                priceList.IsActive = true;

                priceList.Description =
                    "Logipriser enligt Ski-Centers Bilaga 1 - priser.";

            }


            int existingAccommodationPriceCount =
                await context.Prices
                    .CountAsync(p =>
                        p.PriceListId == priceList.PriceListId &&
                        p.ServiceType == "Accommodation");

            // Komplett logiprislista utan Camping:
            // 152 Lägenhet I + 152 Lägenhet II = 304.
            // Om allt redan finns gör vi inget mer vid programstart.
            if (existingAccommodationPriceCount == 304)
            {
                return;
            }

            // Om listan är ofullständig bygger vi om just
            // boendepriserna från Bilaga 1.
            List<Price> oldAccommodationPrices =
                await context.Prices
                    .Where(p =>
                        p.PriceListId == priceList.PriceListId &&
                        p.ServiceType == "Accommodation")
                    .ToListAsync();

            if (oldAccommodationPrices.Count > 0)
            {
                context.Prices.RemoveRange(oldAccommodationPrices);
                await context.SaveChangesAsync();
            }


            AccommodationType apartmentTypeOne =
                await context.AccommodationTypes
                    .FirstOrDefaultAsync(
                        type =>
                            type.Name == "Lägenhet I")
                ?? throw new InvalidOperationException(
                    "Boendetypen Lägenhet I kunde inte hittas.");

            AccommodationType apartmentTypeTwo =
                await context.AccommodationTypes
                    .FirstOrDefaultAsync(
                        type =>
                            type.Name == "Lägenhet II")
                ?? throw new InvalidOperationException(
                    "Boendetypen Lägenhet II kunde inte hittas.");

            // -----------------------------------------------------
            // LÄGENHET I
            // -----------------------------------------------------

            AddWeeklyAccommodationPrices(
                context,
                priceList,
                apartmentTypeOne,
                "Vecka",
                "Week",
                new Dictionary<int, decimal>
                {
                    [1] = 2895m,
                    [2] = 1695m,
                    [3] = 1695m,
                    [4] = 1695m,
                    [5] = 1895m,
                    [6] = 1895m,
                    [7] = 3895m,
                    [8] = 3895m,
                    [9] = 2895m,
                    [10] = 2095m,
                    [11] = 2095m,
                    [12] = 2095m,
                    [13] = 2895m,
                    [51] = 1695m,
                    [52] = 1695m
                },
                1695m,
                1300m);

            AddWeeklyAccommodationPrices(
                context,
                priceList,
                apartmentTypeOne,
                "Sön-fre",
                "Day",
                new Dictionary<int, decimal>
                {
                    [1] = 415m,
                    [2] = 240m,
                    [3] = 240m,
                    [4] = 240m,
                    [5] = 270m,
                    [6] = 270m,
                    [9] = 415m,
                    [10] = 300m,
                    [11] = 300m,
                    [12] = 300m,
                    [13] = 415m,
                    [51] = 240m,
                    [52] = 240m
                },
                240m,
                200m);

            AddWeeklyAccommodationPrices(
                context,
                priceList,
                apartmentTypeOne,
                "Fre-sön",
                "Day",
                new Dictionary<int, decimal>
                {
                    [1] = 725m,
                    [2] = 370m,
                    [3] = 370m,
                    [4] = 370m,
                    [5] = 410m,
                    [6] = 410m,
                    [9] = 725m,
                    [10] = 455m,
                    [11] = 455m,
                    [12] = 455m,
                    [13] = 725m,
                    [51] = 370m,
                    [52] = 370m
                },
                370m,
                200m);


            // -----------------------------------------------------
            // LÄGENHET II
            // -----------------------------------------------------

            AddWeeklyAccommodationPrices(
                context,
                priceList,
                apartmentTypeTwo,
                "Vecka",
                "Week",
                new Dictionary<int, decimal>
                {
                    [1] = 3895m,
                    [2] = 2295m,
                    [3] = 2295m,
                    [4] = 2295m,
                    [5] = 2595m,
                    [6] = 2595m,
                    [7] = 4995m,
                    [8] = 4995m,
                    [9] = 3895m,
                    [10] = 3095m,
                    [11] = 3095m,
                    [12] = 3095m,
                    [13] = 3895m,
                    [51] = 2295m,
                    [52] = 2295m
                },
                2295m,
                1400m);

            AddWeeklyAccommodationPrices(
                context,
                priceList,
                apartmentTypeTwo,
                "Sön-fre",
                "Day",
                new Dictionary<int, decimal>
                {
                    [1] = 555m,
                    [2] = 330m,
                    [3] = 330m,
                    [4] = 330m,
                    [5] = 370m,
                    [6] = 370m,
                    [9] = 555m,
                    [10] = 440m,
                    [11] = 440m,
                    [12] = 440m,
                    [13] = 555m,
                    [51] = 330m,
                    [52] = 330m
                },
                330m,
                230m);

            AddWeeklyAccommodationPrices(
                context,
                priceList,
                apartmentTypeTwo,
                "Fre-sön",
                "Day",
                new Dictionary<int, decimal>
                {
                    [1] = 975m,
                    [2] = 495m,
                    [3] = 495m,
                    [4] = 495m,
                    [5] = 565m,
                    [6] = 565m,
                    [9] = 975m,
                    [10] = 670m,
                    [11] = 670m,
                    [12] = 670m,
                    [13] = 975m,
                    [51] = 495m,
                    [52] = 495m
                },
                495m,
                230m);


            await context.SaveChangesAsync();
        }


        private static void AddWeeklyAccommodationPrices(
            SkiCenterDbContext context,
            PriceList priceList,
            AccommodationType accommodationType,
            string bookingPeriod,
            string priceUnit,
            Dictionary<int, decimal> specialWeeks,
            decimal weeks14To22Amount,
            decimal weeks23To50Amount)
        {
            for (int weekNumber = 1;
                 weekNumber <= 52;
                 weekNumber++)
            {
                // För Sön-fre och Fre-sön finns inget pris
                // för lägenheterna under vecka 7 och 8.
                // Ingen databaspost skapas för dessa kombinationer.
                if ((bookingPeriod == "Sön-fre" ||
                     bookingPeriod == "Fre-sön") &&
                    (weekNumber == 7 ||
                     weekNumber == 8))
                {
                    continue;
                }

                decimal amount;

                if (specialWeeks.TryGetValue(
                    weekNumber,
                    out decimal specialAmount))
                {
                    amount = specialAmount;
                }
                else if (weekNumber >= 14 &&
                         weekNumber <= 22)
                {
                    amount = weeks14To22Amount;
                }
                else if (weekNumber >= 23 &&
                         weekNumber <= 50)
                {
                    amount = weeks23To50Amount;
                }
                else
                {
                    throw new InvalidOperationException(
                        $"Pris saknas för {accommodationType.Name}, " +
                        $"{bookingPeriod}, vecka {weekNumber}.");
                }

                context.Prices.Add(
                    new Price
                    {
                        PriceList = priceList,
                        ServiceType = "Accommodation",
                        AccommodationTypeId =
                            accommodationType.AccommodationTypeId,
                        WeekNumber = weekNumber,
                        BookingPeriod = bookingPeriod,
                        PriceUnit = priceUnit,
                        Amount = amount,

                        // Momsnivån för logi ska sättas utifrån
                        // projektets fastställda momsregel.
                        // Vi lämnar den tills vidare 0 i seedningen
                        // i stället för att hitta på ett kravvärde.
                        VatRate = 0m,

                        ValidFrom =
                            new DateTime(2026, 1, 1),

                        ValidTo =
                            new DateTime(2026, 12, 31),

                        IsActive = true
                    });
            }
        }


        // =========================================================
        // BOENDEN
        // =========================================================

        private static async Task SeedAccommodationsAsync(
            SkiCenterDbContext context)
        {
            AccommodationType? apartmentTypeOne =
                await context.AccommodationTypes
                    .FirstOrDefaultAsync(
                        type => type.Name == "Lägenhet I");

            AccommodationType? apartmentTypeTwo =
                await context.AccommodationTypes
                    .FirstOrDefaultAsync(
                        type => type.Name == "Lägenhet II");

            AccommodationType? campingType =
                await context.AccommodationTypes
                    .FirstOrDefaultAsync(
                        type => type.Name == "Camping");

            if (apartmentTypeOne == null ||
                apartmentTypeTwo == null ||
                campingType == null)
            {
                throw new InvalidOperationException(
                    "Boendetyperna Lägenhet I, Lägenhet II och Camping kunde inte hittas.");
            }


            HashSet<string> existingAccommodationNumbers =
                (await context.Accommodations
                    .AsNoTracking()
                    .Select(a => a.AccommodationNumber)
                    .ToListAsync())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);


            // =====================================================
            // LÄGENHET I
            // LI1 - LI50
            // 4 bäddar
            // =====================================================

            for (int i = 1; i <= 50; i++)
            {
                string accommodationNumber =
                    $"LI{i}";

                if (!existingAccommodationNumbers.Contains(
                    accommodationNumber))
                {
                    Accommodation accommodation =
                        new Accommodation
                        {
                            AccommodationNumber =
                                accommodationNumber,

                            AccommodationTypeId =
                                apartmentTypeOne.AccommodationTypeId,

                            Capacity = 4,

                            Status = "Tillgänglig",

                            Description =
                                "Enrumslägenhet med kök, " +
                                "4 bäddar, 50 m².",

                            IsActive = true
                        };

                    context.Accommodations.Add(
                        accommodation);
                }
            }


            // =====================================================
            // LÄGENHET II
            // LII1 - LII35
            // 6 bäddar
            // =====================================================

            for (int i = 1; i <= 35; i++)
            {
                string accommodationNumber =
                    $"LII{i}";

                if (!existingAccommodationNumbers.Contains(
                    accommodationNumber))
                {
                    Accommodation accommodation =
                        new Accommodation
                        {
                            AccommodationNumber =
                                accommodationNumber,

                            AccommodationTypeId =
                                apartmentTypeTwo.AccommodationTypeId,

                            Capacity = 6,

                            Status = "Tillgänglig",

                            Description =
                                "Tvårumslägenhet med kök, " +
                                "6 bäddar, 70 m².",

                            IsActive = true
                        };

                    context.Accommodations.Add(
                        accommodation);
                }
            }

            // =====================================================
            // CAMPING
            // Camp1 - Camp125
            // =====================================================

            for (int i = 1; i <= 125; i++)
            {
                string accommodationNumber =
                    $"Camp{i}";

                if (!existingAccommodationNumbers.Contains(
                    accommodationNumber))
                {
                    Accommodation accommodation =
                        new Accommodation
                        {
                            AccommodationNumber =
                                accommodationNumber,

                            AccommodationTypeId =
                                campingType.AccommodationTypeId,

                            Capacity = 1,

                            Status = "Tillgänglig",

                            Description =
                                "Campingplats enligt Ski-Centers Bilaga 2.",

                            IsActive = true
                        };

                    context.Accommodations.Add(
                        accommodation);
                }
            }

            await context.SaveChangesAsync();
        }


        // =========================================================
        // SKIDSHOP OCH SKOTER - BILAGA 2
        // =========================================================

        private static async Task SeedEquipmentAsync(
            SkiCenterDbContext context)
        {
            var equipmentDefinitions =
                new[]
                {
                    new { Name = "Skidor alpint", Prefix = "AS", Count = 350 },
                    new { Name = "Skidor längd", Prefix = "LS", Count = 150 },
                    new { Name = "Stavar alpint", Prefix = "AST", Count = 425 },
                    new { Name = "Stavar längd", Prefix = "LST", Count = 175 },
                    new { Name = "Pjäxor alpint", Prefix = "AP", Count = 500 },
                    new { Name = "Pjäxor längd", Prefix = "LP", Count = 200 },
                    new { Name = "Snowboard", Prefix = "SB", Count = 85 },
                    new { Name = "Snowboardskor", Prefix = "SS", Count = 90 },
                    new { Name = "Skoter", Prefix = "S", Count = 15 }
                };

            HashSet<string> existingItemNumbers =
                (await context.EquipmentItems
                    .AsNoTracking()
                    .Select(item => item.ItemNumber)
                    .ToListAsync())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var definition in equipmentDefinitions)
            {
                EquipmentType? equipmentType =
                    await context.EquipmentTypes
                        .FirstOrDefaultAsync(
                            type => type.Name == definition.Name);

                if (equipmentType == null)
                {
                    equipmentType =
                        new EquipmentType
                        {
                            Name = definition.Name,
                            Description =
                                "Artikeltyp enligt Ski-Centers Bilaga 2.",
                            IsActive = true
                        };

                    context.EquipmentTypes.Add(
                        equipmentType);

                    await context.SaveChangesAsync();
                }

                for (int i = 1; i <= definition.Count; i++)
                {
                    string itemNumber =
                        $"{definition.Prefix}{i}";

                    if (existingItemNumbers.Contains(
                        itemNumber))
                    {
                        continue;
                    }

                    context.EquipmentItems.Add(
                        new EquipmentItem
                        {
                            ItemNumber = itemNumber,
                            EquipmentTypeId =
                                equipmentType.EquipmentTypeId,
                            Brand = "",
                            Model = "",
                            Size = "",
                            Status = "Tillgänglig",
                            Comment = "",
                            IsActive = true
                        });

                    existingItemNumbers.Add(
                        itemNumber);
                }
            }

            await context.SaveChangesAsync();
        }


        // =========================================================
        // SKIDSHOPPRISER – BILAGA 1 / BLAD "UTRUSTNING"
        // =========================================================
        // Importen är idempotent: ändrar inte existerande prisposter.
        // Produkter som består av ett paket eller inte har någon
        // registrerad EquipmentType sparas med EquipmentTypeId = null.
        // ProductCode avgör då exakt prisvariant.
        //
        // Priser för 2 och 4 dagar saknas i bilagan för skoter och pulka.
        // Dessa kombinationer ska INTE tilldelas påhittade priser.
        //
        // Bilagan anger ingen säker momssats för varje utrustningspost:
        // 0 används som okänd/ännu ej fastställd, INTE som momsbeslut.
        // Ändra inte momssatsen utan verifierat affärskrav.

        private sealed record EquipmentPriceDefinition(
            string ProductCode,
            string? EquipmentCategory,
            int RentalDays,
            decimal Amount);

        // PB14–PB15: Prisbilaga 1, fliken Lektioner.
        // Lägger bara till saknade poster; befintliga belopp ändras aldrig vid start.
        private static async Task SeedSkiSchoolPricesAsync(SkiCenterDbContext context)
        {
            const string listName = "Ski-Center Skidskolepriser 2026";
            var list = await context.PriceLists.FirstOrDefaultAsync(x => x.Name == listName);
            if (list == null)
            {
                list = new PriceList
                {
                    Name = listName,
                    Description = "Bilaga 1 - Lektioner. Pris per person och kursperiod, inte per enskilt fyratimmarstillfälle.",
                    ValidFrom = new DateTime(2026, 1, 1),
                    ValidTo = new DateTime(2026, 12, 31),
                    IsActive = true
                };
                context.PriceLists.Add(list);
                await context.SaveChangesAsync();
            }

            var prices = new (string ProductCode, string Period, decimal Amount)[]
            {
                ("SKISCHOOL_GROUP_GREEN", "MonWed", 400m),
                ("SKISCHOOL_GROUP_GREEN", "ThuFri", 500m),
                ("SKISCHOOL_GROUP_BLUE", "MonWed", 415m),
                ("SKISCHOOL_GROUP_BLUE", "ThuFri", 515m),
                ("SKISCHOOL_GROUP_RED", "MonWed", 425m),
                ("SKISCHOOL_GROUP_RED", "ThuFri", 525m),
                ("SKISCHOOL_GROUP_BLACK", "MonWed", 455m),
                ("SKISCHOOL_GROUP_BLACK", "ThuFri", 555m),
                ("SKISCHOOL_PRIVATE", "MonFri", 375m)
            };
            var existing = await context.Prices.AsNoTracking()
                .Where(p => p.PriceListId == list.PriceListId && p.ServiceType == "SkiSchool")
                .Select(p => new { p.ProductCode, p.BookingPeriod })
                .ToListAsync();
            bool changed = false;
            foreach (var item in prices)
            {
                if (existing.Any(p => p.ProductCode == item.ProductCode && p.BookingPeriod == item.Period))
                    continue;
                context.Prices.Add(new Price
                {
                    PriceListId = list.PriceListId,
                    ServiceType = "SkiSchool",
                    ProductCode = item.ProductCode,
                    BookingPeriod = item.Period,
                    PriceUnit = "PersonPerCourse",
                    Amount = item.Amount,
                    // Momssats för skidskolan är inte angiven i Bilaga 1.
                    // Sätts inte som ett antaget momsbelopp.
                    VatRate = 0m,
                    ValidFrom = list.ValidFrom,
                    ValidTo = list.ValidTo,
                    IsActive = true
                });
                changed = true;
            }
            if (changed) await context.SaveChangesAsync();
        }

        private static async Task SeedEquipmentPricesAsync(
            SkiCenterDbContext context)
        {
            const string priceListName = "Ski-Center Utrustningspriser 2026";

            PriceList? priceList = await context.PriceLists
                .FirstOrDefaultAsync(pl => pl.Name == priceListName);

            if (priceList == null)
            {
                priceList = new PriceList
                {
                    Name = priceListName,
                    ValidFrom = new DateTime(2026, 1, 1),
                    ValidTo = new DateTime(2026, 12, 31),
                    IsActive = true,
                    Description = "Exakta hyrpriser ur Bilaga 1, blad Utrustning."
                };
                context.PriceLists.Add(priceList);
                await context.SaveChangesAsync();
            }

            EquipmentPriceDefinition[] definitions =
            {
                new EquipmentPriceDefinition("ALPINE_PACKAGE", null, 1, 180m), // Alpint paket
                new EquipmentPriceDefinition("ALPINE_PACKAGE", null, 2, 305m), // Alpint paket
                new EquipmentPriceDefinition("ALPINE_PACKAGE", null, 3, 405m), // Alpint paket
                new EquipmentPriceDefinition("ALPINE_PACKAGE", null, 4, 495m), // Alpint paket
                new EquipmentPriceDefinition("ALPINE_PACKAGE", null, 5, 560m), // Alpint paket
                new EquipmentPriceDefinition("ALPINE_SKIS", "Skidor alpint", 1, 130m), // Alpinskidor
                new EquipmentPriceDefinition("ALPINE_SKIS", "Skidor alpint", 2, 230m), // Alpinskidor
                new EquipmentPriceDefinition("ALPINE_SKIS", "Skidor alpint", 3, 330m), // Alpinskidor
                new EquipmentPriceDefinition("ALPINE_SKIS", "Skidor alpint", 4, 395m), // Alpinskidor
                new EquipmentPriceDefinition("ALPINE_SKIS", "Skidor alpint", 5, 445m), // Alpinskidor
                new EquipmentPriceDefinition("ALPINE_BOOTS", "Pjäxor alpint", 1, 115m), // Alpinpjäxor
                new EquipmentPriceDefinition("ALPINE_BOOTS", "Pjäxor alpint", 2, 195m), // Alpinpjäxor
                new EquipmentPriceDefinition("ALPINE_BOOTS", "Pjäxor alpint", 3, 255m), // Alpinpjäxor
                new EquipmentPriceDefinition("ALPINE_BOOTS", "Pjäxor alpint", 4, 315m), // Alpinpjäxor
                new EquipmentPriceDefinition("ALPINE_BOOTS", "Pjäxor alpint", 5, 375m), // Alpinpjäxor
                new EquipmentPriceDefinition("ALPINE_POLES", "Stavar alpint", 1, 40m), // Alpinstavar
                new EquipmentPriceDefinition("ALPINE_POLES", "Stavar alpint", 2, 50m), // Alpinstavar
                new EquipmentPriceDefinition("ALPINE_POLES", "Stavar alpint", 3, 60m), // Alpinstavar
                new EquipmentPriceDefinition("ALPINE_POLES", "Stavar alpint", 4, 70m), // Alpinstavar
                new EquipmentPriceDefinition("ALPINE_POLES", "Stavar alpint", 5, 80m), // Alpinstavar
                new EquipmentPriceDefinition("NORDIC_PACKAGE", null, 1, 130m), // Längdpaket
                new EquipmentPriceDefinition("NORDIC_PACKAGE", null, 2, 230m), // Längdpaket
                new EquipmentPriceDefinition("NORDIC_PACKAGE", null, 3, 320m), // Längdpaket
                new EquipmentPriceDefinition("NORDIC_PACKAGE", null, 4, 390m), // Längdpaket
                new EquipmentPriceDefinition("NORDIC_PACKAGE", null, 5, 440m), // Längdpaket
                new EquipmentPriceDefinition("NORDIC_SKIS", "Skidor längd", 1, 100m), // Längdskidor
                new EquipmentPriceDefinition("NORDIC_SKIS", "Skidor längd", 2, 170m), // Längdskidor
                new EquipmentPriceDefinition("NORDIC_SKIS", "Skidor längd", 3, 220m), // Längdskidor
                new EquipmentPriceDefinition("NORDIC_SKIS", "Skidor längd", 4, 270m), // Längdskidor
                new EquipmentPriceDefinition("NORDIC_SKIS", "Skidor längd", 5, 320m), // Längdskidor
                new EquipmentPriceDefinition("NORDIC_BOOTS", "Pjäxor längd", 1, 80m), // Längdpjäxor
                new EquipmentPriceDefinition("NORDIC_BOOTS", "Pjäxor längd", 2, 120m), // Längdpjäxor
                new EquipmentPriceDefinition("NORDIC_BOOTS", "Pjäxor längd", 3, 150m), // Längdpjäxor
                new EquipmentPriceDefinition("NORDIC_BOOTS", "Pjäxor längd", 4, 170m), // Längdpjäxor
                new EquipmentPriceDefinition("NORDIC_BOOTS", "Pjäxor längd", 5, 200m), // Längdpjäxor
                new EquipmentPriceDefinition("NORDIC_POLES", "Stavar längd", 1, 40m), // Längdstavar
                new EquipmentPriceDefinition("NORDIC_POLES", "Stavar längd", 2, 50m), // Längdstavar
                new EquipmentPriceDefinition("NORDIC_POLES", "Stavar längd", 3, 60m), // Längdstavar
                new EquipmentPriceDefinition("NORDIC_POLES", "Stavar längd", 4, 70m), // Längdstavar
                new EquipmentPriceDefinition("NORDIC_POLES", "Stavar längd", 5, 80m), // Längdstavar
                new EquipmentPriceDefinition("SNOWBOARD_PACKAGE", null, 1, 250m), // Snowboardpaket
                new EquipmentPriceDefinition("SNOWBOARD_PACKAGE", null, 2, 415m), // Snowboardpaket
                new EquipmentPriceDefinition("SNOWBOARD_PACKAGE", null, 3, 540m), // Snowboardpaket
                new EquipmentPriceDefinition("SNOWBOARD_PACKAGE", null, 4, 655m), // Snowboardpaket
                new EquipmentPriceDefinition("SNOWBOARD_PACKAGE", null, 5, 760m), // Snowboardpaket
                new EquipmentPriceDefinition("SNOWBOARD", "Snowboard", 1, 190m), // Snowboard
                new EquipmentPriceDefinition("SNOWBOARD", "Snowboard", 2, 335m), // Snowboard
                new EquipmentPriceDefinition("SNOWBOARD", "Snowboard", 3, 455m), // Snowboard
                new EquipmentPriceDefinition("SNOWBOARD", "Snowboard", 4, 555m), // Snowboard
                new EquipmentPriceDefinition("SNOWBOARD", "Snowboard", 5, 625m), // Snowboard
                new EquipmentPriceDefinition("SNOWBOARD_BOOTS", "Snowboardskor", 1, 115m), // Snowboardskor
                new EquipmentPriceDefinition("SNOWBOARD_BOOTS", "Snowboardskor", 2, 195m), // Snowboardskor
                new EquipmentPriceDefinition("SNOWBOARD_BOOTS", "Snowboardskor", 3, 275m), // Snowboardskor
                new EquipmentPriceDefinition("SNOWBOARD_BOOTS", "Snowboardskor", 4, 350m), // Snowboardskor
                new EquipmentPriceDefinition("SNOWBOARD_BOOTS", "Snowboardskor", 5, 395m), // Snowboardskor
                new EquipmentPriceDefinition("HELMET", null, 1, 40m), // Hjälm
                new EquipmentPriceDefinition("HELMET", null, 2, 50m), // Hjälm
                new EquipmentPriceDefinition("HELMET", null, 3, 60m), // Hjälm
                new EquipmentPriceDefinition("HELMET", null, 4, 70m), // Hjälm
                new EquipmentPriceDefinition("HELMET", null, 5, 80m), // Hjälm
                new EquipmentPriceDefinition("SNOWMOBILE_LYNX_50", "Skoter", 1, 1000m), // Skoter Lynx 50
                new EquipmentPriceDefinition("SNOWMOBILE_LYNX_50", "Skoter", 3, 2750m), // Skoter Lynx 50
                new EquipmentPriceDefinition("SNOWMOBILE_LYNX_50", "Skoter", 5, 5950m), // Skoter Lynx 50
                new EquipmentPriceDefinition("SNOWMOBILE_YAMAHA_VIKING", "Skoter", 1, 1300m), // Skoter Yamaha Viking
                new EquipmentPriceDefinition("SNOWMOBILE_YAMAHA_VIKING", "Skoter", 3, 3700m), // Skoter Yamaha Viking
                new EquipmentPriceDefinition("SNOWMOBILE_YAMAHA_VIKING", "Skoter", 5, 7250m), // Skoter Yamaha Viking
                new EquipmentPriceDefinition("SLED_NILAPULKA", null, 1, 240m), // Nilapulka
                new EquipmentPriceDefinition("SLED_NILAPULKA", null, 3, 640m), // Nilapulka
                new EquipmentPriceDefinition("SLED_NILAPULKA", null, 5, 1280m), // Nilapulka
            };

            // Hämta endast prisnycklar, inte alla 304 boendeprisposter.
            var existingPrices = await context.Prices
                .AsNoTracking()
                .Where(p => p.PriceListId == priceList.PriceListId &&
                            p.ServiceType == "Equipment")
                .Select(p => new { p.ProductCode, p.RentalDays })
                .ToListAsync();

            var existingKeys = existingPrices
                .Select(p => (p.ProductCode, p.RentalDays))
                .ToHashSet();

            var equipmentTypeIds = await context.EquipmentTypes
                .AsNoTracking()
                .Where(et => et.IsActive)
                .ToDictionaryAsync(et => et.Name, et => et.EquipmentTypeId);

            foreach (EquipmentPriceDefinition definition in definitions)
            {
                if (existingKeys.Contains((definition.ProductCode,
                                            (int?)definition.RentalDays)))
                {
                    continue;
                }

                int? equipmentTypeId = null;
                if (definition.EquipmentCategory != null)
                {
                    if (!equipmentTypeIds.TryGetValue(
                        definition.EquipmentCategory, out int foundTypeId))
                    {
                        throw new InvalidOperationException(
                            $"Utrustningskategori saknas: {definition.EquipmentCategory}. " +
                            "Import av utrustningspriser avbruten.");
                    }
                    equipmentTypeId = foundTypeId;
                }

                context.Prices.Add(new Price
                {
                    PriceListId = priceList.PriceListId,
                    ServiceType = "Equipment",
                    ProductCode = definition.ProductCode,
                    EquipmentTypeId = equipmentTypeId,
                    RentalDays = definition.RentalDays,
                    BookingPeriod = $"{definition.RentalDays} dagar",
                    PriceUnit = "RentalPeriod",
                    Amount = definition.Amount,
                    VatRate = 0m,
                    ValidFrom = new DateTime(2026, 1, 1),
                    ValidTo = new DateTime(2026, 12, 31),
                    IsActive = true
                });
                existingKeys.Add((definition.ProductCode, definition.RentalDays));
            }

            // Om alla 69 priser finns gör SaveChanges ingen ändring.
            if (context.ChangeTracker.HasChanges())
                await context.SaveChangesAsync();
        }

        // =========================================================
        // KONFERENSLOKALER - BILAGA 2
        // =========================================================

        private static async Task SeedConferenceRoomsAsync(
            SkiCenterDbContext context)
        {
            HashSet<string> existingRoomNumbers =
                (await context.ConferenceRooms
                    .AsNoTracking()
                    .Select(room => room.RoomNumber)
                    .ToListAsync())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            for (int i = 1; i <= 3; i++)
            {
                string roomNumber =
                    $"KLS{i}";

                if (!existingRoomNumbers.Contains(
                    roomNumber))
                {
                    context.ConferenceRooms.Add(
                        new ConferenceRoom
                        {
                            RoomNumber = roomNumber,
                            RoomType = "Konferens stor",
                            Capacity = 50,
                            Status = "Tillgänglig",
                            Comment = "",
                            IsActive = true
                        });

                    existingRoomNumbers.Add(
                        roomNumber);
                }
            }

            for (int i = 1; i <= 5; i++)
            {
                string roomNumber =
                    $"KLL{i}";

                if (!existingRoomNumbers.Contains(
                    roomNumber))
                {
                    context.ConferenceRooms.Add(
                        new ConferenceRoom
                        {
                            RoomNumber = roomNumber,
                            RoomType = "Konferens liten",
                            Capacity = 20,
                            Status = "Tillgänglig",
                            Comment = "",
                            IsActive = true
                        });

                    existingRoomNumbers.Add(
                        roomNumber);
                }
            }

            await context.SaveChangesAsync();
        }


        // =========================================================
        // REN DEMO-DATA
        // =========================================================

        private static async Task CleanDemoDataAsync(
            SkiCenterDbContext context)
        {
            // Hämta bara DEMO-bokningar. Vanliga bokningar, till exempel
            // B00007 och deras betalningar, får aldrig röras här.
            List<Booking> oldDemoBookings =
                await context.Bookings
                    .Where(b => b.BookingNumber.StartsWith("DEMO-"))
                    .ToListAsync();

            if (oldDemoBookings.Count > 0)
            {
                List<int> oldDemoBookingIds =
                    oldDemoBookings
                        .Select(b => b.BookingId)
                        .ToList();

                // Betalningar är kopplade till Booking via BookingId.
                // Sedan betalningsfunktionen lades till kan en DEMO-bokning
                // ha betalningsposter. De måste därför tas bort först,
                // annars kan databasen stoppa borttagningen av bokningen
                // på grund av foreign key-regeln.
                List<Payment> oldDemoPayments =
                    await context.Payments
                        .Where(p => p.BookingId.HasValue &&
                                  oldDemoBookingIds.Contains(p.BookingId.Value))
                        .ToListAsync();

                if (oldDemoPayments.Count > 0)
                {
                    context.Payments.RemoveRange(oldDemoPayments);
                }

                // Ta även bort DEMO-bokningarnas bokningsrader explicit
                // innan själva bokningarna raderas.
                List<BookingItem> oldDemoBookingItems =
                    await context.BookingItems
                        .Where(item =>
                            oldDemoBookingIds.Contains(item.BookingId))
                        .ToListAsync();

                if (oldDemoBookingItems.Count > 0)
                {
                    context.BookingItems.RemoveRange(oldDemoBookingItems);
                }

                context.Bookings.RemoveRange(oldDemoBookings);

                // Alla relaterade DEMO-poster tas bort i samma SaveChanges.
                await context.SaveChangesAsync();
            }

            // Emma och Marcus hörde till den äldre demo-uppsättningen.
            // De tas bara bort om de inte används av någon vanlig bokning.
            string[] obsoleteDemoEmails =
            {
                "emma.karlsson@example.se",
                "marcus.andersson@example.se"
            };

            List<Customer> obsoleteCustomers =
                await context.Customers
                    .Where(c => obsoleteDemoEmails.Contains(c.Email))
                    .ToListAsync();

            foreach (Customer customer in obsoleteCustomers)
            {
                bool usedByNormalBooking =
                    await context.Bookings.AnyAsync(b =>
                        b.CustomerId == customer.CustomerId);

                if (!usedByNormalBooking)
                {
                    context.Customers.Remove(customer);
                }
            }

            await context.SaveChangesAsync();
        }


        // =========================================================
        // DEMOKUNDER
        // 4 privatkunder + 2 godkända företag + 2 ej godkända
        // =========================================================

        private static async Task SeedCustomersAsync(
            SkiCenterDbContext context)
        {
            List<Customer> demoCustomers = new()
            {
                new Customer
                {
                    CustomerType = "Privatkund", Name = "Anna Lindberg",
                    Phone = "070-111 22 33", Email = "anna.lindberg@example.se",
                    Address = "Fjällvägen 12, 123 45 Exempelstad",
                    Discount = 0, CreditLimit = 0, IsApproved = true,
                    Comment = "Demokund.", CreatedAt = DateTime.Now
                },
                new Customer
                {
                    CustomerType = "Privatkund", Name = "Erik Johansson",
                    Phone = "073-222 33 44", Email = "erik.johansson@example.se",
                    Address = "Björkvägen 8, 123 45 Exempelstad",
                    Discount = 0, CreditLimit = 0, IsApproved = true,
                    Comment = "Demokund.", CreatedAt = DateTime.Now
                },
                new Customer
                {
                    CustomerType = "Privatkund", Name = "Sofia Nilsson",
                    Phone = "076-333 44 55", Email = "sofia.nilsson@example.se",
                    Address = "Snövägen 21, 123 45 Exempelstad",
                    Discount = 0, CreditLimit = 0, IsApproved = true,
                    Comment = "Demokund.", CreatedAt = DateTime.Now
                },
                new Customer
                {
                    CustomerType = "Privatkund", Name = "Johan Berg",
                    Phone = "070-444 55 66", Email = "johan.berg@example.se",
                    Address = "Dalvägen 4, 123 45 Exempelstad",
                    Discount = 0, CreditLimit = 0, IsApproved = true,
                    Comment = "Demokund.", CreatedAt = DateTime.Now
                },

                // Redan godkända av Chef.
                new Customer
                {
                    CustomerType = "Företagskund", Name = "Nordfjäll Gruppen AB",
                    OrganizationNumber = "559900-1001", Phone = "033-111 22 33",
                    Email = "bokning@nordfjall.example",
                    Address = "Företagsvägen 10, 123 45 Exempelstad",
                    Discount = 10, CreditLimit = 50000, IsApproved = true,
                    Comment = "Demoföretag - godkänt av Chef.", CreatedAt = DateTime.Now
                },
                new Customer
                {
                    CustomerType = "Företagskund", Name = "Västresor AB",
                    OrganizationNumber = "559900-1002", Phone = "031-222 33 44",
                    Email = "info@vastresor.example",
                    Address = "Resevägen 5, 123 45 Exempelstad",
                    Discount = 5, CreditLimit = 30000, IsApproved = true,
                    Comment = "Demoföretag - godkänt av Chef.", CreatedAt = DateTime.Now
                },

                // Ska godkännas av Chef i systemet.
                new Customer
                {
                    CustomerType = "Företagskund", Name = "Aktiv Konferens AB",
                    OrganizationNumber = "559900-1003", Phone = "08-333 44 55",
                    Email = "bokning@aktivkonferens.example",
                    Address = "Konferensvägen 18, 123 45 Exempelstad",
                    Discount = 0, CreditLimit = 0, IsApproved = false,
                    Comment = "Demoföretag - väntar på Chef.", CreatedAt = DateTime.Now
                },
                new Customer
                {
                    CustomerType = "Företagskund", Name = "Svenska Fjällresor AB",
                    OrganizationNumber = "559900-1004", Phone = "08-444 55 66",
                    Email = "kontakt@fjallresor.example",
                    Address = "Turistvägen 25, 123 45 Exempelstad",
                    Discount = 0, CreditLimit = 0, IsApproved = false,
                    Comment = "Demoföretag - väntar på Chef.", CreatedAt = DateTime.Now
                }
            };

            foreach (Customer demoCustomer in demoCustomers)
            {
                Customer? existing =
                    await context.Customers.FirstOrDefaultAsync(
                        c => c.Email == demoCustomer.Email);

                if (existing == null)
                {
                    context.Customers.Add(demoCustomer);
                    continue;
                }

                if (existing.CustomerType == "Privatkund")
                {
                    existing.Discount = 0;
                    existing.CreditLimit = 0;
                    existing.IsApproved = true;
                }

                // Engångsövergång från den gamla seedningen.
                // Efter detta återställs inte Chefens framtida ändringar.
                if (existing.Email == "bokning@aktivkonferens.example" &&
                    existing.Comment == "Företagskund." &&
                    existing.IsApproved && existing.Discount == 10m &&
                    existing.CreditLimit == 75000m)
                {
                    existing.Discount = 0;
                    existing.CreditLimit = 0;
                    existing.IsApproved = false;
                    existing.Comment = "Demoföretag - väntar på Chef.";
                }

                if (existing.Email == "kontakt@fjallresor.example" &&
                    existing.Comment == "Företagskund." &&
                    existing.IsApproved && existing.Discount == 15m &&
                    existing.CreditLimit == 100000m)
                {
                    existing.Discount = 0;
                    existing.CreditLimit = 0;
                    existing.IsApproved = false;
                    existing.Comment = "Demoföretag - väntar på Chef.";
                }
            }

            await context.SaveChangesAsync();
        }


        // =========================================================
        // DEMOBOKNINGAR
        // =========================================================

        private static async Task SeedBookingsAsync(
            SkiCenterDbContext context)
        {
            DateTime today = DateTime.Today;
            DateTime previousSunday = GetPreviousOrSameDay(today, DayOfWeek.Sunday);
            DateTime nextSunday = GetNextOrSameDay(today, DayOfWeek.Sunday);
            DateTime previousFriday = GetPreviousOrSameDay(today, DayOfWeek.Friday);
            DateTime nextFriday = GetNextOrSameDay(today, DayOfWeek.Friday);

            Customer anna = await GetCustomerAsync(context, "anna.lindberg@example.se");
            Customer erik = await GetCustomerAsync(context, "erik.johansson@example.se");
            Customer sofia = await GetCustomerAsync(context, "sofia.nilsson@example.se");
            Customer johan = await GetCustomerAsync(context, "johan.berg@example.se");
            Customer nordfjall = await GetCustomerAsync(context, "bokning@nordfjall.example");
            Customer vastresor = await GetCustomerAsync(context, "info@vastresor.example");
            Customer aktiv = await GetCustomerAsync(context, "bokning@aktivkonferens.example");
            Customer svenska = await GetCustomerAsync(context, "kontakt@fjallresor.example");

            Accommodation li1 = await GetAccommodationAsync(context, "LI1");
            Accommodation li2 = await GetAccommodationAsync(context, "LI2");
            Accommodation li3 = await GetAccommodationAsync(context, "LI3");
            Accommodation li4 = await GetAccommodationAsync(context, "LI4");
            Accommodation li5 = await GetAccommodationAsync(context, "LI5");
            Accommodation li6 = await GetAccommodationAsync(context, "LI6");
            Accommodation lii1 = await GetAccommodationAsync(context, "LII1");
            Accommodation lii2 = await GetAccommodationAsync(context, "LII2");

            foreach (Accommodation a in new[] { li1, li2, li3, li4, li5, li6, lii1, lii2 })
            {
                a.Status = "Tillgänglig";
            }

            // Pågående privat veckobokning.
            AddDemoBooking(context, "DEMO-AKT-001", anna, li1,
                previousSunday, previousSunday.AddDays(7), 2,
                "Definitiv", "Vecka", "Pågående veckobokning.");

            Booking? activeAnna = GetTrackedDemoBooking(context, "DEMO-AKT-001");
            if (activeAnna != null && previousSunday < today)
            {
                activeAnna.CheckedInAt = previousSunday.AddHours(15);
                li1.Status = "Upptagen";
            }

            // Pågående privat Sön-fre-bokning.
            AddDemoBooking(context, "DEMO-AKT-002", erik, li2,
                previousSunday, previousSunday.AddDays(5), 2,
                "Definitiv", "Sön-fre", "Pågående Sön-fre-bokning.");

            Booking? activeErik = GetTrackedDemoBooking(context, "DEMO-AKT-002");
            if (activeErik != null && previousSunday < today && today < previousSunday.AddDays(5))
            {
                activeErik.CheckedInAt = previousSunday.AddHours(15);
                li2.Status = "Upptagen";
            }

            // Historisk företagsbokning med individuell rabatt.
            AddDemoBooking(context, "DEMO-HIST-001", nordfjall, lii1,
                previousFriday, previousFriday.AddDays(2), 5,
                "Definitiv", "Fre-sön", "Godkänt företag med individuell rabatt.");

            // Kommande privata bokningar.
            AddDemoBooking(context, "DEMO-FRAM-001", sofia, li3,
                nextFriday, nextFriday.AddDays(2), 3,
                "Definitiv", "Fre-sön", "Kommande Fre-sön-bokning.");

            AddDemoBooking(context, "DEMO-FRAM-002", johan, li4,
                nextSunday, nextSunday.AddDays(7), 2,
                "Definitiv", "Vecka", "Kommande veckobokning.");

            // Godkänt företag: definitiv bokning med Chefens villkor.
            AddDemoBooking(context, "DEMO-FRAM-003", vastresor, lii2,
                nextSunday.AddDays(7), nextSunday.AddDays(14), 6,
                "Definitiv", "Vecka", "Godkänt företag.");

            // Ej godkända företag: endast preliminära bokningar.
            AddDemoBooking(context, "DEMO-PREL-001", aktiv, li5,
                nextFriday.AddDays(7), nextFriday.AddDays(9), 4,
                "Preliminär", "Fre-sön", "Väntar på Chefens godkännande.");

            AddDemoBooking(context, "DEMO-PREL-002", svenska, li6,
                nextSunday.AddDays(7), nextSunday.AddDays(12), 4,
                "Preliminär", "Sön-fre", "Väntar på Chefens godkännande.");

            await context.SaveChangesAsync();
        }


        private static DateTime GetPreviousOrSameDay(DateTime date, DayOfWeek dayOfWeek)
        {
            int difference = (7 + (date.DayOfWeek - dayOfWeek)) % 7;
            return date.Date.AddDays(-difference);
        }

        private static DateTime GetNextOrSameDay(DateTime date, DayOfWeek dayOfWeek)
        {
            int difference = (7 + (dayOfWeek - date.DayOfWeek)) % 7;
            return date.Date.AddDays(difference);
        }

        private static Booking? GetTrackedDemoBooking(
            SkiCenterDbContext context, string bookingNumber)
        {
            return context.ChangeTracker
                .Entries<Booking>()
                .Select(entry => entry.Entity)
                .FirstOrDefault(b => b.BookingNumber == bookingNumber);
        }


        private static void AddDemoBooking(
            SkiCenterDbContext context,
            string bookingNumber,
            Customer customer,
            Accommodation accommodation,
            DateTime checkIn,
            DateTime checkOut,
            int numberOfGuests,
            string status,
            string bookingPeriod,
            string comment)
        {
            string accommodationType =
                accommodation.AccommodationType?.Name
                ?? throw new InvalidOperationException(
                    $"Boendet {accommodation.AccommodationNumber} saknar boendetyp.");

            int weekNumber =
                System.Globalization.ISOWeek.GetWeekOfYear(
                    checkIn.Date);

            Price? databasePrice =
                context.Prices
                    .AsNoTracking()
                    .FirstOrDefault(p =>
                        p.ServiceType == "Accommodation" &&
                        p.IsActive &&
                        p.AccommodationTypeId ==
                            accommodation.AccommodationTypeId &&
                        p.BookingPeriod == bookingPeriod &&
                        p.WeekNumber == weekNumber &&
                        p.ValidFrom <= checkIn.Date &&
                        p.ValidTo >= checkIn.Date);

            if (databasePrice == null)
            {
                throw new InvalidOperationException(
                    $"Pris saknas i databasen för {accommodationType}, " +
                    $"{bookingPeriod}, vecka {weekNumber}.");
            }

            decimal originalPrice =
                databasePrice.PriceUnit == "Week"
                    ? databasePrice.Amount
                    : bookingPeriod == "Sön-fre"
                        ? databasePrice.Amount * 5
                        : bookingPeriod == "Fre-sön"
                            ? databasePrice.Amount * 2
                            : throw new InvalidOperationException(
                                $"Ogiltig bokningsperiod: {bookingPeriod}.");

            decimal discountPercent =
                customer.CustomerType == "Företagskund"
                    ? customer.Discount
                    : 0m;

            decimal discountAmount =
                Math.Round(
                    originalPrice * discountPercent / 100m,
                    2,
                    MidpointRounding.AwayFromZero);

            decimal finalPrice =
                originalPrice - discountAmount;

            if (finalPrice < 0)
            {
                finalPrice = 0;
            }


            Booking booking =
                new Booking
                {
                    BookingNumber =
                        bookingNumber,

                    CustomerId =
                        customer.CustomerId,

                    CustomerName =
                        customer.Name,

                    AccommodationType =
                        accommodation.AccommodationType?.Name ?? "",

                    AccommodationNumber =
                        accommodation.AccommodationNumber,

                    CheckInDate =
                        checkIn,

                    CheckOutDate =
                        checkOut,

                    NumberOfGuests =
                        numberOfGuests,

                    Status =
                        status,

                    Comment =
                        comment,

                    TotalPrice =
                        finalPrice,

                    DiscountAmount =
                        discountAmount,

                    VatAmount =
                        0,

                    // Nya demobokningar är inte
                    // automatiskt incheckade.
                    CheckedInAt =
                        null,

                    CheckedOutAt =
                        null,

                    CreatedAt =
                        DateTime.Now.AddDays(-10)
                };


            BookingItem bookingItem =
                new BookingItem
                {
                    ServiceType =
                        "Accommodation",

                    AccommodationId =
                        accommodation.AccommodationId,

                    StartDate =
                        checkIn,

                    EndDate =
                        checkOut,

                    Quantity =
                        1,

                    // Ursprungligt överenskommet pris
                    UnitPrice =
                        originalPrice,

                    DiscountAmount =
                        discountAmount,

                    VatRate =
                        0,

                    // Slutpris efter rabatt
                    TotalAmount =
                        finalPrice,

                    Status =
                        status,

                    Comment =
                        ""
                };


            booking.BookingItems.Add(
                bookingItem);

            context.Bookings.Add(
                booking);
        }


        // =========================================================
        // HÄMTA KUND
        // =========================================================

        private static async Task<Customer> GetCustomerAsync(
            SkiCenterDbContext context,
            string email)
        {
            Customer? customer =
                await context.Customers
                    .FirstOrDefaultAsync(
                        c => c.Email == email);

            if (customer == null)
            {
                throw new InvalidOperationException(
                    $"Demokunden {email} kunde inte hittas.");
            }

            return customer;
        }


        // =========================================================
        // HÄMTA BOENDE
        // =========================================================

        private static async Task<Accommodation> GetAccommodationAsync(
            SkiCenterDbContext context,
            string accommodationNumber)
        {
            Accommodation? accommodation =
                await context.Accommodations
                    .Include(a => a.AccommodationType)
                    .FirstOrDefaultAsync(
                        a =>
                            a.AccommodationNumber ==
                            accommodationNumber);

            if (accommodation == null)
            {
                throw new InvalidOperationException(
                    $"Boendet {accommodationNumber} kunde inte hittas.");
            }

            return accommodation;
        }


        // =========================================================
        // RENSA GAMLA TESTBOENDEN
        // =========================================================

        private static async Task RemoveOldTestAccommodationsAsync(
            SkiCenterDbContext context)
        {
            string[] oldTestNumbers =
            {
                "110",
                "122",
                "123"
            };

            List<Accommodation> oldTestAccommodations =
                await context.Accommodations
                    .Where(a =>
                        oldTestNumbers.Contains(
                            a.AccommodationNumber))
                    .ToListAsync();

            foreach (Accommodation accommodation
                     in oldTestAccommodations)
            {
                bool isUsedByBookingItem =
                    await context.BookingItems.AnyAsync(
                        bookingItem =>
                            bookingItem.AccommodationId ==
                            accommodation.AccommodationId);

                if (!isUsedByBookingItem)
                {
                    context.Accommodations.Remove(
                        accommodation);
                }
            }

            await context.SaveChangesAsync();
        }
        // SKIDSKOLA: 15 fiktiva testlärare och grundkurser.
        // Befintliga lärare och kurstyper lämnas oförändrade.
        // Metoden kan köras flera gånger utan att skapa nya dubbletter.
        private static async Task SeedSkiSchoolCatalogAsync(SkiCenterDbContext context)
        {
            (string First, string Last)[] demoNames =
            {
                ("Emma", "Lindberg"), ("Erik", "Sjöström"),
                ("Sofia", "Berglund"), ("Oscar", "Nyström"),
                ("Linnea", "Andersson"), ("Viktor", "Holm"),
                ("Maja", "Sundberg"), ("Anton", "Lundqvist"),
                ("Elin", "Forsberg"), ("Johan", "Ekström"),
                ("Alva", "Lindström"), ("Filip", "Berg"),
                ("Ida", "Westin"), ("William", "Håkansson"),
                ("Nora", "Dahlberg")
            };

            var existingTeachers = await context.Instructors
                .AsNoTracking()
                .Select(i => new { i.FirstName, i.LastName })
                .ToListAsync();

            int missingTeachers = Math.Max(0, 15 - existingTeachers.Count);
            foreach (var person in demoNames)
            {
                if (missingTeachers == 0) break;
                bool alreadyExists = existingTeachers.Any(i =>
                    string.Equals(i.FirstName, person.First, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(i.LastName, person.Last, StringComparison.OrdinalIgnoreCase));
                if (alreadyExists) continue;

                context.Instructors.Add(new Instructor
                {
                    FirstName = person.First,
                    LastName = person.Last,
                    Phone = "",
                    Email = "",
                    Specialization = "Alpint – alla nivåer",
                    IsActive = true,
                    Comment = "Fiktiv testlärare – ersätt med korrekt personaluppgift vid behov."
                });
                missingTeachers--;
            }

            var lessonDefinitions = new[]
            {
                new { Name = "Alpint – Grön", Level = "Grön", Max = 10 },
                new { Name = "Alpint – Blå", Level = "Blå", Max = 10 },
                new { Name = "Alpint – Röd", Level = "Röd", Max = 10 },
                new { Name = "Alpint – Svart", Level = "Svart", Max = 10 },
                new { Name = "Privatlektion – Alpint", Level = "Privat", Max = 2 }
            };

            var existingLessons = await context.SkiLessons.AsNoTracking()
                .Select(l => new { l.Name, l.ActivityType, l.Level })
                .ToListAsync();

            foreach (var definition in lessonDefinitions)
            {
                bool exists = existingLessons.Any(l =>
                    string.Equals(l.Name, definition.Name, StringComparison.OrdinalIgnoreCase) ||
                    (string.Equals(l.ActivityType, "Alpint", StringComparison.OrdinalIgnoreCase) &&
                     string.Equals(l.Level, definition.Level, StringComparison.OrdinalIgnoreCase)));
                if (exists) continue;

                context.SkiLessons.Add(new SkiLesson
                {
                    Name = definition.Name,
                    Description = definition.Level == "Privat"
                        ? "Privatlektion i alpint för en eller två deltagare."
                        : "Gruppskidskola i alpint, nivå " + definition.Level + ".",
                    ActivityType = "Alpint",
                    Level = definition.Level,
                    DurationMinutes = 240,
                    MaxParticipants = definition.Max,
                    // Pris hämtas vid kursbokning från Prices, inte från detta grundfält.
                    PricePerPerson = 0m,
                    IsActive = true
                });
            }

            await context.SaveChangesAsync();
        }


    }
}