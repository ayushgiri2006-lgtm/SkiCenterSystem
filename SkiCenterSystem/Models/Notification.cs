using System;

namespace SkiCenterSystem.Models
{
    public class Notification
    {
        public int NotificationId { get; set; }

        // Vilken användare notisen tillhör.
        public int UserId { get; set; }

        // Exempel:
        // Arrivals, Departures, Cleaning,
        // Bookings, CompanyCustomers
        public string Category { get; set; } = "";

        // Rubrik som kan användas senare
        // om vi vill visa en riktig notislista.
        public string Title { get; set; } = "";

        // Kort information om vad som har hänt.
        public string Message { get; set; } = "";

        // Gör att vi kan koppla notisen till exempelvis
        // en viss bokning eller ett visst boende.
        public int? RelatedEntityId { get; set; }

        // Används för att veta om den röda
        // notisen fortfarande ska visas.
        public bool IsRead { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime? ReadAt { get; set; }
    }
}