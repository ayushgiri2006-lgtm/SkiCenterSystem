using System.Collections.Generic;

namespace SkiCenterSystem.Models
{
    public class EquipmentType
    {
        public int EquipmentTypeId { get; set; }

        // Exempel: Alpinskidor, Snowboard, Pjäxor, Hjälm
        public string Name { get; set; } = "";

        public string Description { get; set; } = "";

        public bool IsActive { get; set; } = true;

        // En utrustningstyp kan bestå av många fysiska artiklar.
        public List<EquipmentItem> EquipmentItems { get; set; } = new();
    }
}