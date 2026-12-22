using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;

namespace SkiCenterSystem.Services
{
    // Hämtar kunder, ledig utrustning och bokningar till formulären för ny uthyrning
    // (NewRentalWindow och NewRentalView). Vyerna känner då inte till datalagret.
    public class RentalLookupService
    {
        private static SkiCenterDbContext CreateContext()
            => new SkiCenterDbContextFactory().CreateDbContext(Array.Empty<string>());

        // Alla kunder, sorterade på namn
        public async Task<List<RentalCustomerInfo>> GetCustomersAsync()
        {
            await using var db = CreateContext();
            return await db.Customers.AsNoTracking()
                .OrderBy(c => c.Name)
                .Select(c => new RentalCustomerInfo { Id = c.CustomerId, Name = c.Name, Phone = c.Phone })
                .ToListAsync();
        }

        // Aktiva exemplar med status "Tillgänglig".
        // Sorteras på EquipmentItemId och kategorierna läses separat (ingen dyr JOIN).
        public async Task<List<RentalEquipmentInfo>> GetAvailableEquipmentAsync()
        {
            await using var db = CreateContext();
            var typeNames = await db.EquipmentTypes.AsNoTracking()
                .ToDictionaryAsync(t => t.EquipmentTypeId, t => t.Name);

            var rows = await db.EquipmentItems.AsNoTracking()
                .Where(e => e.IsActive && e.Status == "Tillgänglig")
                .OrderBy(e => e.EquipmentItemId)
                .Select(e => new
                {
                    e.EquipmentItemId,
                    e.EquipmentTypeId,
                    e.ItemNumber,
                    e.Size,
                    e.Brand,
                    e.Model
                })
                .ToListAsync();

            return rows.Select(e => new RentalEquipmentInfo
            {
                Id = e.EquipmentItemId,
                ItemNumber = e.ItemNumber,
                Category = typeNames.TryGetValue(e.EquipmentTypeId, out string? name) ? name : "",
                Size = e.Size,
                Brand = e.Brand,
                Model = e.Model
            }).ToList();
        }
        
        // Namnen på alla utrustningskategorier (även kategorier utan lediga exemplar)
        public async Task<List<string>> GetEquipmentTypeNamesAsync()
        {
            await using var db = CreateContext();
            return await db.EquipmentTypes.AsNoTracking()
                .Select(t => t.Name)
                .ToListAsync();
        }

        // Kundens senaste bokningar (ej avbokade), nyast först. Används av NewRentalWindow.
        public async Task<List<RentalBookingInfo>> GetRecentBookingsForCustomerAsync(int customerId)
        {
            await using var db = CreateContext();
            return await db.Bookings.AsNoTracking()
                .Where(b => b.CustomerId == customerId && b.Status != "Avbokad")
                .OrderByDescending(b => b.CreatedAt)
                .Take(75)
                .Select(b => new RentalBookingInfo
                {
                    Id = b.BookingId,
                    Number = b.BookingNumber,
                    AccommodationType = b.AccommodationType,
                    AccommodationNumber = b.AccommodationNumber,
                    CheckIn = b.CheckInDate,
                    CheckOut = b.CheckOutDate,
                    Status = b.Status,
                    Guests = b.NumberOfGuests
                })
                .ToListAsync();
        }

        // Kundens bokningar med kommande vistelser först. Används av NewRentalView.
        public async Task<List<RentalBookingInfo>> GetUpcomingBookingsForCustomerAsync(int customerId)
        {
            await using var db = CreateContext();
            return await db.Bookings.AsNoTracking()
                .Where(b => b.CustomerId == customerId && b.Status != "Avbokad")
                .OrderByDescending(b => b.CheckInDate >= DateTime.Today)
                .ThenBy(b => b.CheckInDate >= DateTime.Today ? b.CheckInDate : DateTime.MaxValue)
                .ThenByDescending(b => b.CheckInDate)
                .Take(75)
                .Select(b => new RentalBookingInfo
                {
                    Id = b.BookingId,
                    Number = b.BookingNumber,
                    AccommodationType = b.AccommodationType,
                    AccommodationNumber = b.AccommodationNumber,
                    CheckIn = b.CheckInDate,
                    CheckOut = b.CheckOutDate,
                    Status = b.Status,
                    Guests = b.NumberOfGuests
                })
                .ToListAsync();
        }

        // Möjliga kunddubbletter (samma telefon, e-post eller organisationsnummer).
        // Returnerar texter som "Anna (#12)". Används av NewRentalView.
        public async Task<List<string>> FindPossibleDuplicateCustomersAsync(
            string phone, string email, bool company, string org)
        {
            await using var db = CreateContext();
            var duplicates = await db.Customers.AsNoTracking()
                .Where(c => c.Phone == phone || (email != "" && c.Email == email) ||
                    (company && c.OrganizationNumber == org))
                .Select(c => new { c.CustomerId, c.Name })
                .Take(5)
                .ToListAsync();
            return duplicates.Select(d => $"{d.Name} (#{d.CustomerId})").ToList();
        }
    }

    public class RentalCustomerInfo
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string? Phone { get; set; }
    }

    public class RentalEquipmentInfo
    {
        public int Id { get; set; }
        public string ItemNumber { get; set; } = "";
        public string Category { get; set; } = "";
        public string? Size { get; set; }
        public string? Brand { get; set; }
        public string? Model { get; set; }
    }

    public class RentalBookingInfo
    {
        public int Id { get; set; }
        public string Number { get; set; } = "";
        public string AccommodationType { get; set; } = "";
        public string AccommodationNumber { get; set; } = "";
        public DateTime CheckIn { get; set; }
        public DateTime CheckOut { get; set; }
        public string Status { get; set; } = "";
        public int Guests { get; set; }
    }
}