using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Services
{
    // Hämtar data till faktureringsunderlaget (bokningar, uthyrningar, skidskola och betalningar).
    // Flyttad från DashboardView.InvoiceBasis så att vyn inte känner till datalagret.
    public class InvoiceBasisService
    {
        public async Task<InvoiceBasisData> LoadAsync()
        {
            await using var context = new SkiCenterDbContextFactory().CreateDbContext(Array.Empty<string>());

            var data = new InvoiceBasisData();

            // Bokningar med kund, artikelrader och betalningar, nyast först
            data.Bookings = await context.Bookings.AsNoTracking().AsSplitQuery()
                .Include(b => b.Customer).Include(b => b.BookingItems).Include(b => b.Payments)
                .OrderByDescending(b => b.CreatedAt).ToListAsync();

            // Uthyrningar med kund, exemplar, utrustningstyp och betalningar
            data.Rentals = await context.Rentals.AsNoTracking().AsSplitQuery()
                .Include(r => r.Customer).Include(r => r.RentalItems).ThenInclude(ri => ri.EquipmentItem).ThenInclude(e => e!.EquipmentType)
                .Include(r => r.Payments).ToListAsync();

            // Skidskoleanmälningar med kund och kurs
            data.Enrollments = await context.SkiSchoolEnrollments.AsNoTracking()
                .Include(e => e.Customer).Include(e => e.SkiSchoolCourse).ThenInclude(c => c!.SkiLesson)
                .ToListAsync();

            // Betalningar som hör till skidskolan
            data.SchoolPayments = await context.Payments.AsNoTracking()
                .Where(p => p.SkiSchoolEnrollmentId != null).ToListAsync();

            return data;
        }
    }

    // Data som faktureringsunderlaget byggs av
    public class InvoiceBasisData
    {
        public List<Booking> Bookings { get; set; } = new();
        public List<Rental> Rentals { get; set; } = new();
        public List<SkiSchoolEnrollment> Enrollments { get; set; } = new();
        public List<Payment> SchoolPayments { get; set; } = new();
    }
}