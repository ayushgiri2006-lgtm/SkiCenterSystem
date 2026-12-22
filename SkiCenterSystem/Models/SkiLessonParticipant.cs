namespace SkiCenterSystem.Models
{
    public class SkiLessonParticipant
    {
        public int SkiLessonParticipantId { get; set; }

        public int? SkiSchoolEnrollmentId { get; set; }
        public SkiSchoolEnrollment? SkiSchoolEnrollment { get; set; }

        // Vilket lektionstillfälle deltagaren är bokad på.
        public int SkiLessonSessionId { get; set; }

        public SkiLessonSession? SkiLessonSession { get; set; }

        // Kunden som bokningen tillhör.
        public int CustomerId { get; set; }

        public Customer? Customer { get; set; }

        // Koppling till huvudbokningen om skidskolan
        // ingår i en större bokning.
        public int? BookingId { get; set; }

        public Booking? Booking { get; set; }

        // Deltagaren behöver inte vara samma person
        // som kunden, exempelvis när en förälder bokar åt sitt barn.
        public string ParticipantName { get; set; } = "";

        public int? Age { get; set; }

        public string Status { get; set; } = "Bokad";

        public decimal Price { get; set; }

        public string Comment { get; set; } = "";
    }
}