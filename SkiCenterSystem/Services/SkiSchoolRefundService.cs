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
    /// Registrerar återbetalningar som personalen redan har utfört utanför systemet.
    /// Raderar eller ändrar aldrig den ursprungliga betalningsposten.
    /// </summary>
    public sealed class SkiSchoolRefundService
    {
        private readonly SkiCenterDbContextFactory _factory = new();

        public sealed class RefundSummary
        {
            public int SkiSchoolEnrollmentId { get; set; }
            public decimal Paid { get; set; }
            public decimal Refunded { get; set; }
            public decimal AvailableToRefund { get; set; }
            public int RefundCount { get; set; }
        }

        public async Task<RefundSummary> GetSummaryAsync(int enrollmentId,
            CancellationToken cancellationToken = default)
        {
            await using var db = _factory.CreateDbContext(Array.Empty<string>());
            if (!await db.SkiSchoolEnrollments.AsNoTracking()
                .AnyAsync(e => e.SkiSchoolEnrollmentId == enrollmentId, cancellationToken))
                throw new InvalidOperationException("Skidskolebokningen hittades inte.");

            decimal paid = await db.Payments.AsNoTracking()
                .Where(p => p.SkiSchoolEnrollmentId == enrollmentId && p.Status == "Betald")
                .SumAsync(p => (decimal?)p.Amount, cancellationToken) ?? 0m;
            decimal refunded = await db.SkiSchoolRefunds.AsNoTracking()
                .Where(r => r.SkiSchoolEnrollmentId == enrollmentId)
                .SumAsync(r => (decimal?)r.Amount, cancellationToken) ?? 0m;
            int count = await db.SkiSchoolRefunds.AsNoTracking()
                .CountAsync(r => r.SkiSchoolEnrollmentId == enrollmentId, cancellationToken);

            return new RefundSummary
            {
                SkiSchoolEnrollmentId = enrollmentId,
                Paid = paid,
                Refunded = refunded,
                AvailableToRefund = Math.Max(0m, paid - refunded),
                RefundCount = count
            };
        }

        /// <summary>
        /// Anropa ENDAST när pengar faktiskt har återbetalats till kunden.
        /// Returnerar ID för registreringen; initierar ingen bank- eller korttransaktion.
        /// </summary>
        public async Task<int> RegisterRefundAsync(int enrollmentId, int paymentId,
            decimal amount, string refundMethod, string reference = "", string comment = "",
            CancellationToken cancellationToken = default)
        {
            if (amount <= 0m || decimal.Round(amount, 2) != amount)
                throw new InvalidOperationException("Återbetalningsbeloppet måste vara större än noll och anges med högst två decimaler.");
            if (refundMethod != "Kort" && refundMethod != "Kontant" && refundMethod != "Banköverföring")
                throw new InvalidOperationException("Välj Kort, Kontant eller Banköverföring som återbetalningsmetod.");
            if (reference.Length > 200 || comment.Length > 2000)
                throw new InvalidOperationException("Referens eller kommentar är för lång.");

            await using var db = _factory.CreateDbContext(Array.Empty<string>());
            await using var transaction = await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);

            var enrollment = await db.SkiSchoolEnrollments.AsNoTracking()
                .SingleOrDefaultAsync(e => e.SkiSchoolEnrollmentId == enrollmentId, cancellationToken)
                ?? throw new InvalidOperationException("Skidskolebokningen hittades inte.");
            if (enrollment.Status != "Avbokad")
                throw new InvalidOperationException("Återbetalning kan bara registreras för en avbokad kursbokning.");

            var payment = await db.Payments.AsNoTracking()
                .SingleOrDefaultAsync(p => p.PaymentId == paymentId &&
                    p.SkiSchoolEnrollmentId == enrollmentId, cancellationToken)
                ?? throw new InvalidOperationException("Betalningen hör inte till den valda deltagaren.");
            if (payment.Status != "Betald" || payment.Amount <= 0m)
                throw new InvalidOperationException("Återbetalning kräver en registrerad, betald betalningspost.");

            decimal alreadyRefunded = await db.SkiSchoolRefunds
                .Where(r => r.PaymentId == paymentId)
                .SumAsync(r => (decimal?)r.Amount, cancellationToken) ?? 0m;
            decimal available = payment.Amount - alreadyRefunded;
            if (amount > available)
                throw new InvalidOperationException(available <= 0m
                    ? "Betalningen är redan helt återbetald."
                    : $"Högst {available:N2} kr återstår att återbetala för denna betalning.");

            var refund = new SkiSchoolRefund
            {
                SkiSchoolEnrollmentId = enrollmentId,
                PaymentId = paymentId,
                Amount = amount,
                RefundedAt = DateTime.Now,
                RefundMethod = refundMethod,
                Reference = reference.Trim(),
                Comment = comment.Trim()
            };
            db.SkiSchoolRefunds.Add(refund);
            await db.SaveChangesAsync(cancellationToken);
           
             
            
             
             
            await transaction.CommitAsync(cancellationToken);
            return refund.SkiSchoolRefundId;
        }
    }
}
