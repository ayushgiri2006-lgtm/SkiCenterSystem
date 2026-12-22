using System;

namespace SkiCenterSystem.Models
{
    public class Price
    {
        public int PriceId { get; set; }
        public int PriceListId { get; set; }
        public PriceList? PriceList { get; set; }

        // Accommodation, Equipment, SkiSchool etc.
        public string ServiceType { get; set; } = "";

        public int? AccommodationTypeId { get; set; }
        public AccommodationType? AccommodationType { get; set; }

        // Frivillig koppling till den fysiska utrustningskategorin.
        // Paketpriser kan sakna EquipmentTypeId eftersom de täcker flera typer.
        public int? EquipmentTypeId { get; set; }
        public EquipmentType? EquipmentType { get; set; }

        // Stabil identifierare av produkten/prisvarianten i Bilaga 1.
        // T.ex. ALPINE_PACKAGE, ALPINE_SKIS, SNOWMOBILE_LYNX_50.
        public string ProductCode { get; set; } = "";

        // Exakt antal hyrdagar enligt bilagan, t.ex. 1, 3 eller 5.
        // Null för boende och andra ej dagsbaserade priser.
        public int? RentalDays { get; set; }

        public int? WeekNumber { get; set; }
        public string BookingPeriod { get; set; } = "";
        public string PriceUnit { get; set; } = "";
        public decimal Amount { get; set; }
        public decimal VatRate { get; set; }
        public DateTime ValidFrom { get; set; }
        public DateTime ValidTo { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
