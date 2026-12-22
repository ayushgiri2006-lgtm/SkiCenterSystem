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
    /// <summary>
    /// Betalningsposter för skidskolan. Inga kortbetalningar genomförs i programmet:
    /// personalen bekräftar betalning som gjorts i ett externt kassasystem.
    /// Denna tjänst skapar INTE betalningar automatiskt vid kursbokning.
    /// </summary>
    public sealed class SkiSchoolPaymentService
    {
        public const string DirectPayment = "Direktbetalning";
        public const string ChargeToRoom = "På rummet";
        public const string PayLater = "Betala senare";

        private readonly SkiCenterDbContextFactory _factory = new();

        public sealed class PaymentSummary
        {
            public decimal CoursePrice { get; set; }
            public decimal Paid { get; set; }
            public decimal Remaining { get; set; }
            public string Status { get; set; } = "Obetald";
            public bool HasPaymentRecord { get; set; }
        }

        public async Task<PaymentSummary> GetSummaryAsync(int enrollmentId,
            CancellationToken cancellationToken = default)
        {
            await using var db = _factory.CreateDbContext(Array.Empty<string>());
            var enrollment = await db.SkiSchoolEnrollments.AsNoTracking()
                .SingleOrDefaultAsync(e => e.SkiSchoolEnrollmentId == enrollmentId, cancellationToken)
                ?? throw new InvalidOperationException("Skidskolebokningen hittades inte.");

            var entries = await db.Payments.AsNoTracking()
                .Where(p => p.SkiSchoolEnrollmentId == enrollmentId)
                .ToListAsync(cancellationToken);

            // Ingen automatisk återbetalning görs vid avbokning.
            decimal paid = entries.Where(p => p.Status == "Betald")
                .Sum(p => p.Amount);
            decimal remaining = Math.Max(0m, enrollment.CoursePrice - paid);
            return new PaymentSummary
            {
                CoursePrice = enrollment.CoursePrice,
                Paid = paid,
                Remaining = remaining,
                HasPaymentRecord = entries.Count > 0,
                Status = enrollment.Status == "Avbokad" ? "Avbokad" :
                    remaining == 0m ? "Betald" : paid > 0m ? "Delbetald" : "Obetald"
            };
        }

        /// <summary>
        /// Skapar exakt en debiteringspost för en deltagare.
        /// Direktbetalning förutsätter att personalen redan har bekräftat betalningen.
        /// På rummet kräver en giltig boendebokning kopplad till deltagaren.
        /// Betala senare skapar en obetald fristående post.
        /// </summary>
        public async Task<int> RegisterChargeAsync(int enrollmentId, string paymentChoice,
            CancellationToken cancellationToken = default)
        {
            if (paymentChoice != DirectPayment && paymentChoice != ChargeToRoom && paymentChoice != PayLater)
                throw new InvalidOperationException("Välj ett giltigt betalningsalternativ.");

            await using var db = _factory.CreateDbContext(Array.Empty<string>());
            await using var transaction = await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);

            var enrollment = await db.SkiSchoolEnrollments
                .SingleOrDefaultAsync(e => e.SkiSchoolEnrollmentId == enrollmentId, cancellationToken)
                ?? throw new InvalidOperationException("Skidskolebokningen hittades inte.");
            if (enrollment.Status != "Bokad")
                throw new InvalidOperationException("Det går bara att debitera en aktiv kursbokning.");
            if (enrollment.CoursePrice <= 0)
                throw new InvalidOperationException("Kursbokningen saknar giltigt pris.");

            // Förhindra upprepad debitering när personalen klickar flera gånger.
            if (await db.Payments.AnyAsync(p => p.SkiSchoolEnrollmentId == enrollmentId,
                    cancellationToken))
                throw new InvalidOperationException("En betalningspost finns redan för deltagaren.");

            int? roomBookingId = null;
            if (paymentChoice == ChargeToRoom)
            {
                if (!enrollment.BookingId.HasValue)
                    throw new InvalidOperationException("På rummet kräver en kopplad boendebokning.");
                var booking = await db.Bookings.AsNoTracking()
                    .SingleOrDefaultAsync(b => b.BookingId == enrollment.BookingId.Value,
                        cancellationToken);
                if (booking == null || booking.CustomerId != enrollment.CustomerId ||
                    booking.Status == "Avbokad" || booking.CheckedOutAt.HasValue)
                    throw new InvalidOperationException("Boendebokningen saknas, är avslutad eller tillhör en annan kund.");
                roomBookingId = booking.BookingId;
            }

            bool paidNow = paymentChoice == DirectPayment;
            var now = DateTime.Now;
            var payment = new Payment
            {
                SkiSchoolEnrollmentId = enrollmentId,
                BookingId = roomBookingId,
                RentalId = null,
                Amount = enrollment.CoursePrice,
                PaymentMethod = paymentChoice,
                Status = paidNow ? "Betald" : "Obetald",
                PaymentDate = paidNow ? now : null,
                Reference = $"SKIDSKOLA-{enrollmentId}",
                // Debiteringssätt sparas separat från PaymentMethod, som senare kan bli Kort/Kontant.
                Comment = $"Debiteringssätt: {paymentChoice}. " + (paidNow
                    ? "Betalning bekräftad av personal i externt kassasystem."
                    : paymentChoice == ChargeToRoom
                        ? "Skidskolekostnad lagd på boendebokningen; inväntar betalning."
                        : "Skidskolebokning; betalning registreras senare."),
                CreatedAt = now
            };
            db.Payments.Add(payment);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return payment.PaymentId;
        }

        /// <summary>Markera en redan registrerad obetald skidskolepost som betald.</summary>
        public async Task MarkPaidAsync(int paymentId, string method,
            CancellationToken cancellationToken = default)
        {
            if (method != "Kort" && method != "Kontant")
                throw new InvalidOperationException("Välj Kort eller Kontant.");

            await using var db = _factory.CreateDbContext(Array.Empty<string>());
            await using var transaction = await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);
            var payment = await db.Payments
                .SingleOrDefaultAsync(p => p.PaymentId == paymentId &&
                    p.SkiSchoolEnrollmentId != null, cancellationToken)
                ?? throw new InvalidOperationException("Skidskolebetalningen hittades inte.");
            if (payment.Status != "Obetald")
                throw new InvalidOperationException("Betalningen är inte obetald.");
            var enrollment = await db.SkiSchoolEnrollments.AsNoTracking()
                .SingleOrDefaultAsync(e => e.SkiSchoolEnrollmentId == payment.SkiSchoolEnrollmentId!.Value,
                    cancellationToken);
            if (enrollment == null || enrollment.Status != "Bokad")
                throw new InvalidOperationException("En avbokad eller saknad kursbokning kan inte markeras som betald.");
            if (await db.Payments.AnyAsync(p => p.SkiSchoolEnrollmentId == payment.SkiSchoolEnrollmentId &&
                    p.PaymentId != payment.PaymentId && p.Status == "Betald", cancellationToken))
                throw new InvalidOperationException("En annan betalning är redan registrerad för deltagaren.");

            // Äldre poster kan sakna ursprungligt debiteringssätt i kommentaren.
            string currentComment = payment.Comment ?? "";
            if (!currentComment.Contains("Debiteringssätt:", StringComparison.OrdinalIgnoreCase))
            {
                string origin = payment.BookingId.HasValue || payment.PaymentMethod == ChargeToRoom
                    ? ChargeToRoom : payment.PaymentMethod == PayLater ? PayLater : payment.PaymentMethod;
                currentComment = $"Debiteringssätt: {origin}. " + currentComment;
            }
            payment.Status = "Betald";
            payment.PaymentMethod = method;
            payment.PaymentDate = DateTime.Now;
            payment.Comment = currentComment.TrimEnd() + " Betalning bekräftad av personal i externt kassasystem.";
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
    }
}
