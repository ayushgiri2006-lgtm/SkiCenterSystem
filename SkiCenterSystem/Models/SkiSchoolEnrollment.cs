using System;
using System.Collections.Generic;
namespace SkiCenterSystem.Models
{
    // En bokning och ett fryst pris per deltagare för hela kursen.
    public class SkiSchoolEnrollment
    {
        public int SkiSchoolEnrollmentId { get; set; }
        public int SkiSchoolCourseId { get; set; }
        public SkiSchoolCourse? SkiSchoolCourse { get; set; }
        public int CustomerId { get; set; }
        public Customer? Customer { get; set; }
        public int? BookingId { get; set; }
        public Booking? Booking { get; set; }
        public string ParticipantName { get; set; } = "";
        public int? Age { get; set; }
        public decimal CoursePrice { get; set; }

        // null = okänd momssats; 0 % får användas bara efter fastställd klassificering.
        public decimal? VatRate { get; set; }

        // Momsuppgifter fryses per transaktionsrad när klassificeringen är fastställd.
        // null = ännu inte fastställt (gäller även äldre testdata).
        // Taxable = momspliktig; Exempt = uttryckligen momsfri.
        public string? VatClassification { get; set; }
        public decimal? VatAmount { get; set; }
        public string Status { get; set; } = "Bokad";
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public List<SkiLessonParticipant> SessionAttendances { get; set; } = new();
    }
}
