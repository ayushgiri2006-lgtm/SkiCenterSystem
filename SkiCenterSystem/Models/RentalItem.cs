using System;

namespace SkiCenterSystem.Models
{
    public class RentalItem
    {
        public int RentalItemId { get; set; }

        // Koppling till uthyrning.
        public int RentalId { get; set; }

        public Rental? Rental { get; set; }

        // Det specifika fysiska utrustningsexemplaret.
        public int EquipmentItemId { get; set; }

        public EquipmentItem? EquipmentItem { get; set; }

        // Priser sparas historiskt även om prislistan ändras.
        public decimal UnitPrice { get; set; }

        public decimal DiscountAmount { get; set; }

        public decimal TotalAmount { get; set; }

        // null = okänd momssats; 0 % får användas bara efter fastställd klassificering.
        public decimal? VatRate { get; set; }

        // Momsuppgifter fryses per transaktionsrad när klassificeringen är fastställd.
        // null = ännu inte fastställt (gäller även äldre testdata).
        // Taxable = momspliktig; Exempt = uttryckligen momsfri.
        public string? VatClassification { get; set; }
        public decimal? VatAmount { get; set; }

        // Reserverad, Uthyrd, Återlämnad eller Skadad.
        public string Status { get; set; } = "Reserverad";

        public string Comment { get; set; } = "";

        // NYTT: När exemplaret faktiskt lämnades ut.
       public DateTime? HandedOutAt { get; set; }

        // NYTT: När exemplaret faktiskt lämnades tillbaka.
        public DateTime? ReturnedAt { get; set; }

        // NYTT: Anteckningar om eventuella skador.
        public string DamageNotes { get; set; } = "";

        // NYTT: Om skada upptäckts vid återlämning.
        public bool IsDamaged { get; set; } = false;
    }
}