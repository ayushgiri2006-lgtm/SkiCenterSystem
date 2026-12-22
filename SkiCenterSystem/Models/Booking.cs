using System;
using System.Collections.Generic;

namespace SkiCenterSystem.Models
{
    public class Booking
    {
        public int BookingId { get; set; }

        public string BookingNumber { get; set; } = "";

        // Relation till kunden
        public int CustomerId { get; set; }

        public Customer? Customer { get; set; }

        // Behålls tills nuvarande UI har kopplats om till databasen.
        public string CustomerName { get; set; } = "";

        // Tillfälliga egenskaper för nuvarande bokningsformulär.
        public string AccommodationType { get; set; } = "";

        public string AccommodationNumber { get; set; } = "";

        public DateTime CheckInDate { get; set; }

        public DateTime CheckOutDate { get; set; }

        // Faktisk incheckning och utcheckning.
        // Null betyder att kunden ännu inte har checkats in/ut.
        public DateTime? CheckedInAt { get; set; }

        public DateTime? CheckedOutAt { get; set; }

        public int NumberOfGuests { get; set; }

        public string Status { get; set; } = "Preliminär";

        public string Comment { get; set; } = "";

        public decimal TotalPrice { get; set; }

        public decimal DiscountAmount { get; set; }

        public decimal VatAmount { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime? UpdatedAt { get; set; }

        // En bokning kan innehålla flera bokningsdelar.
        public List<BookingItem> BookingItems { get; set; } = new();

        // En bokning kan ha flera betalningar.
        public List<Payment> Payments { get; set; } = new();

        // Historik över bokningsmejl (separat tabell, ändrar inte bokningens pris/status).
        public List<BookingEmailLog> EmailLogs { get; set; } = new();
    }
}
