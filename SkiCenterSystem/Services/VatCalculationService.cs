using System;

namespace SkiCenterSystem.Services
{
    /// <summary>
    /// Räknar moms från redan momsinkluderande priser.
    /// Ingen momssats väljs automatiskt: den måste vara fastställd
    /// för respektive artikel/tjänst innan metoden anropas.
    /// </summary>
    public static class VatCalculationService
    {
        public sealed class VatBreakdown
        {
            public decimal PriceIncludingVat { get; init; }
            public decimal PriceExcludingVat { get; init; }
            public decimal VatRate { get; init; }
            public decimal VatAmount { get; init; }
        }

        /// <summary>
        /// grossAfterDiscount: slutpris inklusive moms EFTER eventuell rabatt.
        /// vatRate: dokumenterat fastställd momssats (t.ex. 12m eller 25m).
        /// En momsfri tjänst får endast anges som 0 när momsfriheten är fastställd.
        /// En okänd momssats får ALDRIG skickas in som 0.
        /// </summary>
        public static VatBreakdown FromGross(decimal grossAfterDiscount, decimal vatRate)
        {
            if (grossAfterDiscount < 0m)
                throw new ArgumentOutOfRangeException(nameof(grossAfterDiscount),
                    "Priset inklusive moms får inte vara negativt.");
            if (vatRate < 0m || vatRate > 100m)
                throw new ArgumentOutOfRangeException(nameof(vatRate),
                    "Momssatsen måste vara mellan 0 och 100 procent.");

            decimal vat = Math.Round(grossAfterDiscount * vatRate / (100m + vatRate),
                2, MidpointRounding.AwayFromZero);

            return new VatBreakdown
            {
                PriceIncludingVat = grossAfterDiscount,
                PriceExcludingVat = grossAfterDiscount - vat,
                VatRate = vatRate,
                VatAmount = vat
            };
        }

        /// <summary>
        /// Beräknar rabatt först; därefter momsen på rabatterat bruttopris.
        /// unitPriceIncludingVat är inkl. moms och quantity ska vara positiv.
        /// discountAmount gäller den sammanlagda raden, inte per exemplar.
        /// </summary>
        public static VatBreakdown FromDiscountedLine(
            decimal unitPriceIncludingVat, int quantity, decimal discountAmount, decimal vatRate)
        {
            if (unitPriceIncludingVat < 0m)
                throw new ArgumentOutOfRangeException(nameof(unitPriceIncludingVat));
            if (quantity <= 0)
                throw new ArgumentOutOfRangeException(nameof(quantity));
            decimal subtotal = unitPriceIncludingVat * quantity;
            if (discountAmount < 0m || discountAmount > subtotal)
                throw new ArgumentOutOfRangeException(nameof(discountAmount));

            return FromGross(subtotal - discountAmount, vatRate);
        }
    }
}
