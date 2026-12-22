namespace SkiCenterSystem.Models
{
    public class Accommodation
    {
        public int AccommodationId { get; set; }

        public string AccommodationNumber { get; set; } = "";

        public int AccommodationTypeId { get; set; }

        public AccommodationType? AccommodationType { get; set; }

        public int Capacity { get; set; }

        public string Status { get; set; } = "Tillgänglig";

        public string Description { get; set; } = "";

        public bool IsActive { get; set; } = true;
    }
}