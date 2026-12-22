using System;

namespace SkiCenterSystem.Models
{
    public class Payment
    {
        public int PaymentId { get; set; }

        // Betalning för boendebokning.
        public int? BookingId { get; set; }
        public Booking? Booking { get; set; }

        // Betalning för skidshopsuthyrning.
        public int? RentalId { get; set; }
        public Rental? Rental { get; set; }

        // NYTT: Betalning för skidskolebokning.
        public int? SkiSchoolEnrollmentId { get; set; }
        public SkiSchoolEnrollment? SkiSchoolEnrollment { get; set; }

        public decimal Amount { get; set; }

        // Exempel: Kort, Kontant.
        public string PaymentMethod { get; set; } = "";

        // Exempel: Obetald, Betald, Delbetald, Återbetald.
        public string Status { get; set; } = "Obetald";

        public DateTime? PaymentDate { get; set; }

        public DateTime? DueDate { get; set; }

        public string Reference { get; set; } = "";

        public string Comment { get; set; } = "";

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}