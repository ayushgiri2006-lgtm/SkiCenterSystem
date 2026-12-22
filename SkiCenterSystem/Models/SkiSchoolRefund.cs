using System;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Models
{
    // Registrerar en återbetalning som redan genomförts utanför systemet.
    // Den ursprungliga Payment-posten lämnas oförändrad.
    public class SkiSchoolRefund
    {
        public int SkiSchoolRefundId { get; set; }

        public int SkiSchoolEnrollmentId { get; set; }
        public SkiSchoolEnrollment? SkiSchoolEnrollment { get; set; }

        public int PaymentId { get; set; }
        public Payment? Payment { get; set; }

        public decimal Amount { get; set; }
        public DateTime RefundedAt { get; set; } = DateTime.Now;
        public string RefundMethod { get; set; } = "";
        public string Reference { get; set; } = "";
        public string Comment { get; set; } = "";
    }
}
