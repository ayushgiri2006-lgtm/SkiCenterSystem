using System.Collections.Generic;

namespace SkiCenterSystem.Models
{
    public class Instructor
    {
        public int InstructorId { get; set; }

        public string FirstName { get; set; } = "";

        public string LastName { get; set; } = "";

        public string Phone { get; set; } = "";

        public string Email { get; set; } = "";

        // Exempel: Alpint, Snowboard, Barnskidskola
        public string Specialization { get; set; } = "";

        public bool IsActive { get; set; } = true;

        public string Comment { get; set; } = "";

        // En instruktör kan ha flera lektionstillfällen.
        public List<SkiLessonSession> SkiLessonSessions { get; set; } = new();
    }
}