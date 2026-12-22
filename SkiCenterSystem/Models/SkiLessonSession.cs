using System;
using System.Collections.Generic;

namespace SkiCenterSystem.Models
{
    public class SkiLessonSession
    {
        public int SkiLessonSessionId { get; set; }

        public int? SkiSchoolCourseId { get; set; }
        public SkiSchoolCourse? SkiSchoolCourse { get; set; }

        // Vilken typ av lektion detta tillfälle gäller.
        public int SkiLessonId { get; set; }

        public SkiLesson? SkiLesson { get; set; }

        // Instruktören som ansvarar för tillfället.
        public int InstructorId { get; set; }

        public Instructor? Instructor { get; set; }

        public DateTime StartDateTime { get; set; }

        public DateTime EndDateTime { get; set; }

        // Max antal deltagare för just detta tillfälle.
        public int MaxParticipants { get; set; }

        // Exempel: Planerad, Fullbokad, Genomförd, Inställd
        public string Status { get; set; } = "Planerad";

        public string MeetingPoint { get; set; } = "";

        public string Comment { get; set; } = "";

        // Ett lektionstillfälle kan ha flera deltagare.
        public List<SkiLessonParticipant> Participants { get; set; } = new();
    }
}