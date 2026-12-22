namespace SkiCenterSystem.Models
{
    public class AccountingExportLine
    {
        public int AccountingExportLineId { get; set; }

        // Exporten som raden tillhör.
        public int AccountingExportId { get; set; }

        public AccountingExport? AccountingExport { get; set; }

        // Bokningen som ekonomiposten kommer från,
        // om raden gäller en bokning.
        public int? BookingId { get; set; }

        public Booking? Booking { get; set; }

        // Exempelvis försäljning, moms eller betalning.
        public string LineType { get; set; } = "";

        public string Description { get; set; } = "";

        public decimal Amount { get; set; }

        public decimal VatAmount { get; set; }

        // Kan senare användas vid export till ekonomisystem.
        public string AccountNumber { get; set; } = "";

        public string Reference { get; set; } = "";
    }
}