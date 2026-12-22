namespace SkiCenterSystem.Models
{
    public class ConferenceRoom
    {
        public int ConferenceRoomId { get; set; }

        // Ski-Centers artikelbenämning enligt Bilaga 2.
        // Exempel: KLS1 eller KLL1.
        public string RoomNumber { get; set; } = "";

        // Exempel: Konferens stor eller Konferens liten.
        public string RoomType { get; set; } = "";

        public int Capacity { get; set; }

        // Exempel: Tillgänglig, Bokad, Ur drift.
        public string Status { get; set; } = "Tillgänglig";

        public string Comment { get; set; } = "";

        public bool IsActive { get; set; } = true;
    }
}
