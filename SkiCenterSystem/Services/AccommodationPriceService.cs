using System;
using System.Globalization;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Services
{
    public class AccommodationPriceService
    {
        private readonly SkiCenterDbContextFactory contextFactory;

        public AccommodationPriceService()
        {
            contextFactory =
                new SkiCenterDbContextFactory();
        }

        // =========================================================
        // HÄMTA PRIS
        // =========================================================

        public decimal GetPrice(
            string accommodationType,
            string bookingPeriod,
            DateTime startDate)
        {
            int weekNumber =
                ISOWeek.GetWeekOfYear(startDate.Date);

            Price? price =
                GetPriceFromDatabase(
                    accommodationType,
                    bookingPeriod,
                    weekNumber,
                    startDate);

            if (price == null)
            {
                throw new InvalidOperationException(
                    "Den valda bokningsperioden är inte tillgänglig " +
                    $"för {accommodationType}, vecka {weekNumber}.");
            }

            // Veckopriset är redan totalpriset för hela veckan.
            if (price.PriceUnit == "Week")
            {
                return price.Amount;
            }

            // Sön-fre lagras som pris per dygn.
            if (bookingPeriod == "Sön-fre")
            {
                return price.Amount * 5;
            }

            // Fre-sön lagras som pris per dygn.
            if (bookingPeriod == "Fre-sön")
            {
                return price.Amount * 2;
            }

            throw new InvalidOperationException(
                "Prisets enhet eller bokningsperiod är ogiltig.");
        }

        // =========================================================
        // OMBOKNING MED SAMMA URSPRUNGLIGA RABATTSATS
        // =========================================================
        // originalAccommodationPrice och originalDiscountAmount kommer
        // från den BEFINTLIGA bokningens logirad (BookingItem).
        // Avbeställningsskydd är en separat tjänst utan logirabatt.
        public (decimal OriginalPrice, decimal DiscountAmount, decimal TotalPrice)
            GetRebookingPrice(
                string accommodationType,
                string bookingPeriod,
                DateTime newStartDate,
                decimal originalAccommodationPrice,
                decimal originalDiscountAmount,
                decimal cancellationProtectionAmount)
        {
            if (originalAccommodationPrice <= 0m)
            {
                throw new InvalidOperationException(
                    "Bokningens ursprungliga logipris saknas. " +
                    "Ombokningen måste kontrolleras manuellt.");
            }

            if (originalDiscountAmount < 0m ||
                originalDiscountAmount > originalAccommodationPrice)
            {
                throw new InvalidOperationException(
                    "Bokningens ursprungliga rabatt är ogiltig.");
            }

            if (cancellationProtectionAmount < 0m)
            {
                throw new InvalidOperationException(
                    "Beloppet för avbeställningsskydd är ogiltigt.");
            }

            decimal originalDiscountRate =
                originalDiscountAmount / originalAccommodationPrice;

            decimal newOriginalPrice = GetPrice(
                accommodationType, bookingPeriod, newStartDate);

            decimal newDiscountAmount = Math.Round(
                newOriginalPrice * originalDiscountRate,
                2, MidpointRounding.AwayFromZero);

            decimal newTotalPrice =
                newOriginalPrice - newDiscountAmount + cancellationProtectionAmount;

            return (newOriginalPrice, newDiscountAmount, newTotalPrice);
        }

        // =========================================================
        // BERÄKNA UTcheckningsDATUM
        // =========================================================

        public DateTime GetEndDate(
            string bookingPeriod,
            DateTime startDate)
        {
            DateTime date =
                startDate.Date;

            return bookingPeriod switch
            {
                "Vecka" =>
                    date.AddDays(7),

                "Sön-fre" =>
                    date.AddDays(5),

                "Fre-sön" =>
                    date.AddDays(2),

                _ =>
                    throw new ArgumentException(
                        "Ogiltig bokningsperiod.")
            };
        }

        // =========================================================
        // KONTROLLERA STARTDAG
        // =========================================================

        public bool IsValidStartDate(
            string bookingPeriod,
            DateTime startDate)
        {
            DayOfWeek day =
                startDate.DayOfWeek;

            return bookingPeriod switch
            {
                "Vecka" =>
                    day == DayOfWeek.Sunday,

                "Sön-fre" =>
                    day == DayOfWeek.Sunday,

                "Fre-sön" =>
                    day == DayOfWeek.Friday,

                _ => false
            };
        }

        // =========================================================
        // FÖRVÄNTAD STARTDAG
        // =========================================================

        public string GetExpectedStartDay(
            string bookingPeriod)
        {
            return bookingPeriod switch
            {
                "Vecka" =>
                    "söndag",

                "Sön-fre" =>
                    "söndag",

                "Fre-sön" =>
                    "fredag",

                _ => ""
            };
        }

        // =========================================================
        // KONTROLLERA OM PERIODEN HAR ETT PRIS
        // =========================================================

        public bool IsPeriodAvailable(
            string accommodationType,
            string bookingPeriod,
            DateTime startDate)
        {
            int weekNumber =
                ISOWeek.GetWeekOfYear(startDate.Date);

            Price? price =
                GetPriceFromDatabase(
                    accommodationType,
                    bookingPeriod,
                    weekNumber,
                    startDate);

            return price != null;
        }

        // =========================================================
        // HÄMTA PRIS FRÅN DATABASEN
        // =========================================================

        private Price? GetPriceFromDatabase(
            string accommodationType,
            string bookingPeriod,
            int weekNumber,
            DateTime bookingDate)
        {
            using SkiCenterDbContext context =
                contextFactory.CreateDbContext(
                    Array.Empty<string>());

            DateTime date =
                bookingDate.Date;

            Price? price =
                context.Prices
                    .AsNoTracking()
                    .Include(p =>
                        p.AccommodationType)
                    .Where(p =>
                        p.ServiceType == "Accommodation" &&
                        p.IsActive &&
                        p.AccommodationType != null &&
                        p.AccommodationType.Name ==
                            accommodationType &&
                        p.BookingPeriod ==
                            bookingPeriod &&
                        p.WeekNumber ==
                            weekNumber &&
                        p.ValidFrom <= date &&
                        p.ValidTo >= date)
                    .OrderByDescending(p =>
                        p.ValidFrom)
                    .FirstOrDefault();

            return price;
        }
    }
}