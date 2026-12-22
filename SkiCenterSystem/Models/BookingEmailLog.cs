using System;

namespace SkiCenterSystem.Models
{
    // Databaspost för ett planerat eller genomfört e-postutskick.
    public class BookingEmailLog
    {
        public int BookingEmailLogId { get; set; }

        public int BookingId { get; set; }
        public Booking? Booking { get; set; }

        public string RecipientEmail { get; set; } = "";

        // Exempel: NyBokning, AndradBokning, Avbokning.
        public string EmailType { get; set; } = "NyBokning";

        // Vantar, Skickat, Misslyckat.
        public string Status { get; set; } = "Vantar";

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? SentAt { get; set; }

        public int AttemptCount { get; set; }
        public DateTime? LastAttemptAt { get; set; }
        public string? ErrorMessage { get; set; }
    }
}
