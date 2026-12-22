using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Services
{
    // Anropas av framtida kursbokningsformulär. Ingen betalning skapas automatiskt.
    public static class SkiSchoolCourseBookingService
    {
        public static async Task<int> BookAsync(SkiCenterDbContext db, int courseId,
            int customerId, string participantName, int? age, int? bookingId,
            string paymentChoice = "Betala senare",
            CancellationToken cancellationToken = default)
        {
            if (paymentChoice != SkiSchoolPaymentService.PayLater &&
                paymentChoice != SkiSchoolPaymentService.DirectPayment &&
                paymentChoice != SkiSchoolPaymentService.ChargeToRoom)
                throw new InvalidOperationException("Välj ett giltigt betalningsalternativ.");
            if (paymentChoice == SkiSchoolPaymentService.ChargeToRoom && !bookingId.HasValue)
                throw new InvalidOperationException("Välj en boendebokning för På rummet.");

            if (string.IsNullOrWhiteSpace(participantName))
                throw new InvalidOperationException("Ange deltagarens namn.");
            if (age.HasValue && (age.Value < 0 || age.Value > 120))
                throw new InvalidOperationException("Ogiltig ålder.");

            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var course = await db.SkiSchoolCourses
                .Include(c => c.SkiLesson)
                .Include(c => c.Sessions).ThenInclude(s => s.Participants)
                .SingleOrDefaultAsync(c => c.SkiSchoolCourseId == courseId, cancellationToken);
            if (course == null || course.SkiLesson == null || course.Status != "Planerad")
                throw new InvalidOperationException("Kursen finns inte eller är inte bokningsbar.");
            if (course.StartDate.Date < DateTime.Today || course.Sessions.Count == 0)
                throw new InvalidOperationException("Kursen har inte kommande planerade tillfällen.");
            if (course.Sessions.Any(s => s.Status == "Inställd" || s.StartDateTime < DateTime.Now ||
                s.SkiLessonId != course.SkiLessonId ||
                (s.EndDateTime - s.StartDateTime) != TimeSpan.FromHours(4)))
                throw new InvalidOperationException("Kontrollera kursens tider och status.");
            if (!await db.Customers.AnyAsync(c => c.CustomerId == customerId, cancellationToken))
                throw new InvalidOperationException("Kunden finns inte.");
            if (bookingId.HasValue && !await db.Bookings.AnyAsync(b => b.BookingId == bookingId.Value &&
                b.CustomerId == customerId && b.Status != "Avbokad", cancellationToken))
                throw new InvalidOperationException("Boendebokningen tillhör inte kunden.");

            int groupLimit = course.SkiLesson.Level == "Privat" ? 2 : 10;
            foreach (var session in course.Sessions)
            {
                int capacity = Math.Min(session.MaxParticipants, groupLimit);
                if (capacity <= 0 || session.Participants.Count(p => p.Status != "Avbokad") >= capacity)
                    throw new InvalidOperationException("Minst ett kurstillfälle är fullbokat.");
            }

            // Kurspris från prislistan — ett belopp per deltagare, inte per tillfälle.
            decimal coursePrice = await SkiSchoolPriceService.GetCoursePriceAsync(
                db, course.SkiLesson.Level, course.BookingPeriod, course.StartDate, cancellationToken);
            var enrollment = new SkiSchoolEnrollment
            {
                SkiSchoolCourseId = courseId,
                CustomerId = customerId,
                BookingId = bookingId,
                ParticipantName = participantName.Trim(),
                Age = age,
                CoursePrice = coursePrice,
                // Praktisk skidundervisning som idrottstjänst: 6 % inklusive moms.
                VatRate = 6m,
                VatAmount = VatCalculationService.FromGross(coursePrice, 6m).VatAmount,
                VatClassification = "Taxable"
            };
            db.SkiSchoolEnrollments.Add(enrollment);
            foreach (var session in course.Sessions)
            {
                enrollment.SessionAttendances.Add(new SkiLessonParticipant
                {
                    SkiLessonSessionId = session.SkiLessonSessionId,
                    CustomerId = customerId,
                    BookingId = bookingId,
                    ParticipantName = enrollment.ParticipantName,
                    Age = age,
                    Price = 0m, // Förhindra att priset räknas en gång för varje lektion.
                    Status = "Bokad"
                });
            }
            await db.SaveChangesAsync(cancellationToken);
            // En och samma transaktion: ingen bokning lämnas utan den valda
            // betalningshanteringen om något går fel vid SaveChanges.
            if (paymentChoice == SkiSchoolPaymentService.ChargeToRoom &&
                !await db.Bookings.AnyAsync(b => b.BookingId == bookingId!.Value &&
                    b.CustomerId == customerId && b.Status != "Avbokad" &&
                    !b.CheckedOutAt.HasValue, cancellationToken))
                throw new InvalidOperationException("Boendebokningen är avslutad eller kan inte debiteras.");
            bool paidNow = paymentChoice == SkiSchoolPaymentService.DirectPayment;
            DateTime now = DateTime.Now;
            db.Payments.Add(new Payment
            {
                SkiSchoolEnrollment = enrollment,
                BookingId = paymentChoice == SkiSchoolPaymentService.ChargeToRoom ? bookingId : null,
                RentalId = null,
                Amount = coursePrice,
                PaymentMethod = paymentChoice,
                Status = paidNow ? "Betald" : "Obetald",
                PaymentDate = paidNow ? now : null,
                CreatedAt = now,
                Reference = "SKIDSKOLA-" + enrollment.SkiSchoolEnrollmentId,
                Comment = "Debiteringssätt: " + paymentChoice + ". " +
                    (paidNow ? "Direktbetalning bekräftad som mottagen av personalen." :
                     paymentChoice == SkiSchoolPaymentService.ChargeToRoom
                        ? "Kursavgiften lagd på boendebokningen, inväntar betalning."
                        : "Betalning registreras senare.")
            });
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return enrollment.SkiSchoolEnrollmentId;
        }
    }
}
