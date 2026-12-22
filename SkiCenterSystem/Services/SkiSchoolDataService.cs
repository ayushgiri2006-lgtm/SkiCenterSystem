using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Services
{
    // Hämtar och sparar data för skidskolans vy (kurser, tillfällen, deltagare och utbud).
    // Flyttad från SkiSchoolView så att vyn inte känner till datalagret.
    public class SkiSchoolDataService
    {
        private static SkiCenterDbContext CreateContext()
            => new SkiCenterDbContextFactory().CreateDbContext(Array.Empty<string>());

        // ---------- Kunder och boendebokningar ----------

        public async Task<List<Customer>> GetCustomersAsync()
        {
            await using var db = CreateContext();
            return await db.Customers.AsNoTracking().OrderBy(c => c.Name).ToListAsync();
        }

        // Kundens senaste boendebokningar (ej avbokade), max 30
        public async Task<List<Booking>> GetCustomerBookingsAsync(int customerId)
        {
            await using var db = CreateContext();
            return await db.Bookings.AsNoTracking()
                .Where(b => b.CustomerId == customerId && b.Status != "Avbokad")
                .OrderByDescending(b => b.CheckInDate).Take(30).ToListAsync();
        }

        // ---------- Enskilda lektionstillfällen ----------

        // Kommande tillfällen som inte är inställda
        public async Task<List<SkiLessonSession>> GetUpcomingSessionsAsync()
        {
            await using var db = CreateContext();
            return await db.SkiLessonSessions.AsNoTracking()
                .Include(s => s.SkiLesson).Include(s => s.Instructor).Include(s => s.Participants)
                .Where(s => s.StartDateTime >= DateTime.Today && s.Status != "Inställd")
                .OrderBy(s => s.StartDateTime).ToListAsync();
        }

        // Bokar en deltagare på ett tillfälle. Kontrollerar status, platser och att boendebokningen tillhör kunden.
        public async Task<SkiLessonParticipant> BookSessionParticipantAsync(
            int sessionId, int customerId, int? bookingId, string participantName, int? age)
        {
            await using var ctx = CreateContext();
            await using var tx = await ctx.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var record = await ctx.SkiLessonSessions.Include(t => t.SkiLesson).Include(t => t.Participants)
                .SingleAsync(t => t.SkiLessonSessionId == sessionId);
            if (record.Status == "Inställd" || record.StartDateTime < DateTime.Now)
                throw new InvalidOperationException("Tillfället är inställt eller har redan börjat.");
            int allowed = record.SkiLesson?.Level == "Privat" ? Math.Min(record.MaxParticipants, 2) : Math.Min(record.MaxParticipants, 10);
            if (record.Participants.Count(p => p.Status != "Avbokad") >= allowed)
                throw new InvalidOperationException("Tillfället är fullbokat.");
            if (bookingId.HasValue && !await ctx.Bookings.AnyAsync(b => b.BookingId == bookingId.Value && b.CustomerId == customerId))
                throw new InvalidOperationException("Bokningen tillhör inte vald kund.");
            var p = new SkiLessonParticipant
            {
                CustomerId = customerId,
                SkiLessonSessionId = sessionId,
                ParticipantName = participantName.Trim(),
                Age = age,
                BookingId = bookingId,
                Price = record.SkiLesson?.PricePerPerson ?? 0,
                Status = "Bokad"
            };
            ctx.SkiLessonParticipants.Add(p);
            await ctx.SaveChangesAsync();
            await tx.CommitAsync();
            return p;
        }

        // ---------- Utbud (skidlärare och kursnivåer) ----------

        public async Task AddInstructorAsync(string firstName, string lastName, string phone)
        {
            await using var ctx = CreateContext();
            ctx.Instructors.Add(new Instructor { FirstName = firstName, LastName = lastName, Phone = phone, Specialization = "Alpint", IsActive = true });
            await ctx.SaveChangesAsync();
        }

        public async Task AddSkiLessonAsync(string name, string level)
        {
            await using var ctx = CreateContext();
            ctx.SkiLessons.Add(new SkiLesson { Name = name, Level = level, ActivityType = "Alpint", DurationMinutes = 240, MaxParticipants = level == "Privat" ? 2 : 10, PricePerPerson = 0m, IsActive = true });
            await ctx.SaveChangesAsync();
        }

        // Kursnivåer sorterade på namn (alla eller bara aktiva)
        public async Task<List<SkiLesson>> GetSkiLessonsAsync(bool onlyActive)
        {
            await using var db = CreateContext();
            var query = db.SkiLessons.AsNoTracking().AsQueryable();
            if (onlyActive) query = query.Where(l => l.IsActive);
            return await query.OrderBy(l => l.Name).ToListAsync();
        }

        // Skidlärare sorterade på förnamn (alla eller bara aktiva)
        public async Task<List<Instructor>> GetInstructorsAsync(bool onlyActive)
        {
            await using var db = CreateContext();
            var query = db.Instructors.AsNoTracking().AsQueryable();
            if (onlyActive) query = query.Where(i => i.IsActive);
            return await query.OrderBy(i => i.FirstName).ToListAsync();
        }

        // ---------- Kurser ----------

        // Planerade kurser som inte har slutat
        public async Task<List<SkiSchoolCourse>> GetPlannedCoursesAsync()
        {
            await using var db = CreateContext();
            return await db.SkiSchoolCourses.AsNoTracking()
                .Include(c => c.SkiLesson)
                .Include(c => c.Sessions).ThenInclude(s => s.Instructor)
                .Include(c => c.Sessions).ThenInclude(s => s.Participants)
                .Include(c => c.Enrollments)
                .Where(c => c.EndDate >= DateTime.Today && c.Status == "Planerad")
                .OrderBy(c => c.StartDate).ToListAsync();
        }

        // Kurspris från prislistan (kastar fel om pris saknas)
        public async Task<decimal> GetCoursePriceAsync(string level, string bookingPeriod, DateTime startDate)
        {
            await using var db = CreateContext();
            return await SkiSchoolPriceService.GetCoursePriceAsync(db, level, bookingPeriod, startDate);
        }

        // Skapar en kurs med alla fyratimmarstillfällen. Kontrollerar pris och att skidläraren är ledig.
        public async Task CreateCourseAsync(SkiLesson lesson, string bookingPeriod, DateTime first, int days,
            List<DateTime> times, int instructorId, string meetingPoint)
        {
            await using var ctx = CreateContext();
            // Säkerställ att motsvarande pris verkligen finns INNAN vi skapar kursen.
            await SkiSchoolPriceService.GetCoursePriceAsync(ctx, lesson.Level, bookingPeriod, first);
            await using var tx = await ctx.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            foreach (var from in times)
                if (await ctx.SkiLessonSessions.AnyAsync(s => s.InstructorId == instructorId && s.Status != "Inställd" && s.StartDateTime < from.AddHours(4) && s.EndDateTime > from))
                    throw new InvalidOperationException($"Skidläraren är upptagen {from:yyyy-MM-dd HH:mm}.");
            var course = new SkiSchoolCourse { SkiLessonId = lesson.SkiLessonId, BookingPeriod = bookingPeriod, StartDate = first, EndDate = first.AddDays(days - 1), Status = "Planerad" };
            foreach (var from in times)
                course.Sessions.Add(new SkiLessonSession { SkiLessonId = lesson.SkiLessonId, InstructorId = instructorId, StartDateTime = from, EndDateTime = from.AddHours(4), MaxParticipants = lesson.Level == "Privat" ? 2 : 10, MeetingPoint = meetingPoint, Status = "Planerad" });
            ctx.SkiSchoolCourses.Add(course);
            await ctx.SaveChangesAsync();
            await tx.CommitAsync();
        }

        // Skidlärarens bokade tillfällen inom ett tidsintervall
        public async Task<List<SkiSchoolBusyTime>> GetInstructorBusyTimesAsync(int instructorId, DateTime rangeStart, DateTime rangeEnd)
        {
            await using var db = CreateContext();
            return await db.SkiLessonSessions.AsNoTracking()
                .Where(s => s.InstructorId == instructorId && s.Status != "Inställd" &&
                            s.StartDateTime < rangeEnd && s.EndDateTime > rangeStart)
                .Select(s => new SkiSchoolBusyTime { StartDateTime = s.StartDateTime, EndDateTime = s.EndDateTime })
                .OrderBy(s => s.StartDateTime).ToListAsync();
        }

        // En kurs med nivå, tillfällen (med skidlärare) och anmälningar
        public async Task<SkiSchoolCourse> GetCourseAsync(int courseId)
        {
            await using var db = CreateContext();
            return await db.SkiSchoolCourses.AsNoTracking()
                .Include(c => c.SkiLesson)
                .Include(c => c.Sessions).ThenInclude(s => s.Instructor)
                .Include(c => c.Enrollments)
                .SingleAsync(c => c.SkiSchoolCourseId == courseId);
        }

        // Bokar en deltagare på en kurs. Den slutliga kontrollen görs av SkiSchoolCourseBookingService.
        public async Task<int> BookCourseAsync(int courseId, int customerId, string participantName,
            int? age, int? bookingId, string paymentChoice)
        {
            await using var ctx = CreateContext();
            return await SkiSchoolCourseBookingService.BookAsync(ctx, courseId, customerId,
                participantName, age, bookingId, paymentChoice);
        }

        // ---------- Deltagare ----------

        // Alla kurser, nyast först (för deltagaröversikten)
        public async Task<List<SkiSchoolCourse>> GetCoursesForParticipantListAsync()
        {
            await using var db = CreateContext();
            return await db.SkiSchoolCourses.AsNoTracking()
                .Include(c => c.SkiLesson).OrderByDescending(c => c.StartDate).ToListAsync();
        }

        // Kursens anmälningar med betalningar, återbetalningar och kopplade boendebokningar
        public async Task<SkiSchoolEnrollmentData> GetCourseEnrollmentDataAsync(int courseId)
        {
            await using var ctx = CreateContext();
            var data = new SkiSchoolEnrollmentData();
            data.Enrollments = await ctx.SkiSchoolEnrollments.AsNoTracking()
                .Include(e => e.Customer)
                .Where(e => e.SkiSchoolCourseId == courseId)
                .OrderBy(e => e.ParticipantName).ThenBy(e => e.SkiSchoolEnrollmentId).ToListAsync();
            var ids = data.Enrollments.Select(e => e.SkiSchoolEnrollmentId).ToList();
            data.Payments = await ctx.Payments.AsNoTracking()
                .Where(p => p.SkiSchoolEnrollmentId.HasValue && ids.Contains(p.SkiSchoolEnrollmentId.Value))
                .OrderByDescending(p => p.CreatedAt).ToListAsync();
            data.Refunds = await ctx.SkiSchoolRefunds.AsNoTracking()
                .Where(r => ids.Contains(r.SkiSchoolEnrollmentId))
                .OrderByDescending(r => r.RefundedAt).ToListAsync();
            var roomBookingIds = data.Enrollments.Where(e => e.BookingId.HasValue)
                .Select(e => e.BookingId!.Value).Distinct().ToList();
            data.RoomBookingNumbers = await ctx.Bookings.AsNoTracking()
                .Where(b => roomBookingIds.Contains(b.BookingId))
                .ToDictionaryAsync(b => b.BookingId, b => b.BookingNumber);
            return data;
        }

        // Avbokar en kursbokning och alla dess tillfällen
        public async Task CancelEnrollmentAsync(int enrollmentId)
        {
            await using var edit = CreateContext();
            await using var tx = await edit.Database.BeginTransactionAsync();
            var record = await edit.SkiSchoolEnrollments.Include(x => x.SessionAttendances)
                .SingleAsync(x => x.SkiSchoolEnrollmentId == enrollmentId);
            record.Status = "Avbokad";
            foreach (var attendance in record.SessionAttendances) attendance.Status = "Avbokad";
            await edit.SaveChangesAsync();
            await tx.CommitAsync();
        }
    }

    public class SkiSchoolBusyTime
    {
        public DateTime StartDateTime { get; set; }
        public DateTime EndDateTime { get; set; }
    }

    public class SkiSchoolEnrollmentData
    {
        public List<SkiSchoolEnrollment> Enrollments { get; set; } = new();
        public List<Payment> Payments { get; set; } = new();
        public List<SkiSchoolRefund> Refunds { get; set; } = new();
        public Dictionary<int, string> RoomBookingNumbers { get; set; } = new();
    }
}