using System.Collections.Generic;

namespace SkiCenterSystem.Models
{
    public class SkiLesson
    {
        public int SkiLessonId { get; set; }

        // Exempel: Nybörjare alpint, Snowboard fortsättning
        public string Name { get; set; } = "";

        public string Description { get; set; } = "";

        // Exempel: Alpint, Snowboard
        public string ActivityType { get; set; } = "";

        // Exempel: Nybörjare, Medel, Avancerad
        public string Level { get; set; } = "";

        public int DurationMinutes { get; set; }

        public int MaxParticipants { get; set; }

        public decimal PricePerPerson { get; set; }

        public bool IsActive { get; set; } = true;

        public List<SkiLessonSession> Sessions { get; set; } = new();
    }
}