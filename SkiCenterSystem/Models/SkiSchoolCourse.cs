using System;
using System.Collections.Generic;
namespace SkiCenterSystem.Models
{
    // En kurs omfattar flera lektionstillfällen men säljs till ett kurspris.
    public class SkiSchoolCourse
    {
        public int SkiSchoolCourseId { get; set; }
        public int SkiLessonId { get; set; }
        public SkiLesson? SkiLesson { get; set; }
        public string BookingPeriod { get; set; } = ""; // MonWed, ThuFri eller MonFri (privat)
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public string Status { get; set; } = "Planerad";
        public List<SkiLessonSession> Sessions { get; set; } = new();
        public List<SkiSchoolEnrollment> Enrollments { get; set; } = new();
    }
}
