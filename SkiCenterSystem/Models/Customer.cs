using System;
using System.Collections.Generic;

namespace SkiCenterSystem.Models
{
    public class Customer
    {
        public int CustomerId { get; set; }

        public string CustomerType { get; set; } = "";

        public string Name { get; set; } = "";

        public string? OrganizationNumber { get; set; }

        public string Phone { get; set; } = "";

        public string Email { get; set; } = "";

        public string Address { get; set; } = "";

        public decimal Discount { get; set; }

        public decimal CreditLimit { get; set; }

        public bool IsApproved { get; set; }

        public string Comment { get; set; } = "";

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime? UpdatedAt { get; set; }

        public List<Booking> Bookings { get; set; } = new();
    }
}