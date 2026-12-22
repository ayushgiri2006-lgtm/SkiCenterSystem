using System.Collections.Generic;

namespace SkiCenterSystem.Models
{
    public class AccommodationType
    {
        public int AccommodationTypeId { get; set; }

        public string Name { get; set; } = "";

        public string Description { get; set; } = "";

        public List<Accommodation> Accommodations { get; set; } = new();
    }
}