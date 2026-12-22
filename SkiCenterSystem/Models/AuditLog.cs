using System;

namespace SkiCenterSystem.Models
{
    public class AuditLog
    {
        public int AuditLogId { get; set; }

        // Användaren som utförde ändringen.
        // Nullable eftersom vissa systemhändelser
        // kan ske utan en inloggad användare.
        public int? UserId { get; set; }

        // Exempel: Create, Update, Delete, Cancel
        public string Action { get; set; } = "";

        // Exempel: Customer, Booking, Payment, Rental
        public string EntityType { get; set; } = "";

        // ID för posten som ändrades.
        public int? EntityId { get; set; }

        // Kort beskrivning av vad som hände.
        public string Description { get; set; } = "";

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}