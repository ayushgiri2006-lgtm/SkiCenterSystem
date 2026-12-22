using System;

namespace SkiCenterSystem.Models
{
    public class BookingItem
    {
        public int BookingItemId { get; set; }

        // Relation till huvudbokningen
        public int BookingId { get; set; }

        public Booking? Booking { get; set; }

        // Typ av bokningsdel:
        // Accommodation, Equipment eller SkiSchool
        public string ServiceType { get; set; } = "";

        // Koppling till boende.
        // Nullable eftersom en bokningsdel också kan vara
        // exempelvis skidutrustning eller skidskola.
        public int? AccommodationId { get; set; }

        public Accommodation? Accommodation { get; set; }

        public DateTime StartDate { get; set; }

        public DateTime EndDate { get; set; }

        public int Quantity { get; set; } = 1;

        // Priset sparas på bokningsdelen.
        // Då behåller gamla bokningar sitt ursprungliga pris
        // även om prislistan senare ändras.
        public decimal UnitPrice { get; set; }

        public decimal DiscountAmount { get; set; }

        public decimal VatRate { get; set; }

        // Momsuppgifter fryses per transaktionsrad när klassificeringen är fastställd.
        // null = ännu inte fastställt (gäller även äldre testdata).
        // Taxable = momspliktig; Exempt = uttryckligen momsfri.
        public string? VatClassification { get; set; }
        public decimal? VatAmount { get; set; }

        public decimal TotalAmount { get; set; }

        public string Status { get; set; } = "Preliminär";

        public string Comment { get; set; } = "";
    }
}