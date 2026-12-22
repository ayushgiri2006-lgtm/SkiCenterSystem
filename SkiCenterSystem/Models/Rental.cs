using System;
using System.Collections.Generic;

namespace SkiCenterSystem.Models
{
    public class Rental
    {
        public int RentalId { get; set; }

        public string RentalNumber { get; set; } = "";

        // Uthyrningen tillhör en kund.
        public int CustomerId { get; set; }

        public Customer? Customer { get; set; }

        // Kan kopplas till boendebokning eller vara fristående.
        public int? BookingId { get; set; }

        public Booking? Booking { get; set; }

        // Hyresperiod.
        // EndDate är återlämningsdag (exklusivt slutdatum).
        public DateTime StartDate { get; set; }

        public DateTime EndDate { get; set; }

        // Reserverad, Uthyrd, Återlämnad eller Avbokad.
        public string Status { get; set; } = "Reserverad";

        // Slutpris inklusive eventuella rabatter.
        public decimal TotalPrice { get; set; }

        public string Comment { get; set; } = "";

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime? UpdatedAt { get; set; }

        // En uthyrning innehåller ett eller flera exemplar.
        public List<RentalItem> RentalItems { get; set; } = new();

        // Betalningar kan kopplas till denna uthyrning.
        // Fungerar även när BookingId är null.
        public List<Payment> Payments { get; set; } = new();
    }
}