namespace SkiCenterSystem.Models
{
    public class EquipmentItem
    {
        public int EquipmentItemId { get; set; }

        // Unikt nummer för den fysiska artikeln.
        // Exempel: SKI-00125
        public string ItemNumber { get; set; } = "";

        public int EquipmentTypeId { get; set; }

        public EquipmentType? EquipmentType { get; set; }

        public string Brand { get; set; } = "";

        public string Model { get; set; } = "";

        // Exempel: 160 cm, 42, M
        public string Size { get; set; } = "";

        // Exempel: Tillgänglig, Uthyrd, Service, Ur drift
        public string Status { get; set; } = "Tillgänglig";

        public string Comment { get; set; } = "";

        public bool IsActive { get; set; } = true;
    }
}