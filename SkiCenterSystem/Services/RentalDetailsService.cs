using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;

namespace SkiCenterSystem.Services
{
    // Hämtar en uthyrning med betalningar och exemplar till RentalManagementView.
    // Flyttad från vyn så att vyn inte känner till datalagret.
    public class RentalDetailsService
    {
        private static SkiCenterDbContext CreateContext()
            => new SkiCenterDbContextFactory().CreateDbContext(Array.Empty<string>());

        // Returnerar null om uthyrningen inte finns
        public async Task<RentalDetails?> GetRentalDetailsAsync(int rentalId)
        {
            await using var db = CreateContext();
            // Behåll samma SQL-anslutning för hela hämtningen
            await db.Database.OpenConnectionAsync();

            var rental = await db.Rentals.AsNoTracking()
                .Where(r => r.RentalId == rentalId)
                .Select(r => new RentalDetails
                {
                    RentalNumber = r.RentalNumber,
                    Status = r.Status,
                    StartDate = r.StartDate,
                    EndDate = r.EndDate,
                    TotalPrice = r.TotalPrice,
                    BookingId = r.BookingId,
                    CustomerName = r.Customer != null ? r.Customer.Name : "Okänd kund"
                }).SingleOrDefaultAsync();
            if (rental == null) return null;

            // Betalningar för uthyrningen
            rental.Payments = await db.Payments.AsNoTracking()
                .Where(p => p.RentalId == rentalId)
                .Select(p => new RentalPaymentInfo { Status = p.Status, Amount = p.Amount, PaymentMethod = p.PaymentMethod })
                .ToListAsync();

            // En liten parameterstyrd SQL-fråga hämtar bara exemplaren i denna uthyrning.
            // Undviker en dyr EF-översättning när detaljvyn öppnas.
            await using (var cmd = db.Database.GetDbConnection().CreateCommand())
            {
                cmd.CommandTimeout = 8; // Vänta inte tyst i 25 sekunder på en blockerad SQL-fråga
                cmd.CommandText = @"SELECT ri.RentalItemId, ei.ItemNumber,
       COALESCE(et.Name, N'Okänd') AS Category,
       ei.Size, ri.Status, ri.HandedOutAt, ri.ReturnedAt, ri.IsDamaged, ei.Brand, ei.Model
FROM dbo.RentalItems AS ri
INNER JOIN dbo.EquipmentItems AS ei ON ei.EquipmentItemId = ri.EquipmentItemId
LEFT JOIN dbo.EquipmentTypes AS et ON et.EquipmentTypeId = ei.EquipmentTypeId
WHERE ri.RentalId = @rentalId
ORDER BY ri.RentalItemId";
                var idParameter = cmd.CreateParameter();
                idParameter.ParameterName = "@rentalId";
                idParameter.Value = rentalId;
                cmd.Parameters.Add(idParameter);

                await using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    rental.Items.Add(new RentalItemInfo
                    {
                        RentalItemId = reader.GetInt32(0),
                        ItemNumber = reader.IsDBNull(1) ? "Okänd" : reader.GetString(1),
                        Category = reader.IsDBNull(2) ? "Okänd" : reader.GetString(2),
                        Size = reader.IsDBNull(3) ? "" : reader.GetString(3),
                        Status = reader.IsDBNull(4) ? "" : reader.GetString(4),
                        HandedOutAt = reader.IsDBNull(5) ? null : reader.GetDateTime(5),
                        ReturnedAt = reader.IsDBNull(6) ? null : reader.GetDateTime(6),
                        IsDamaged = !reader.IsDBNull(7) && reader.GetBoolean(7),
                        Brand = reader.IsDBNull(8) ? "" : reader.GetString(8),
                        Model = reader.IsDBNull(9) ? "" : reader.GetString(9)
                    });
                }
            }

            return rental;
        }

        // Kontrollerar om uthyrningen innehåller minst en skoter (kräver körkortskontroll)
        public async Task<bool> ContainsSnowmobileAsync(int rentalId)
        {
            await using var db = CreateContext();
            return await db.RentalItems.AsNoTracking()
                .AnyAsync(i => i.RentalId == rentalId && i.EquipmentItem != null &&
                    i.EquipmentItem.EquipmentType != null &&
                    i.EquipmentItem.EquipmentType.Name == "Skoter");
        }
    }

    public class RentalDetails
    {
        public string RentalNumber { get; set; } = "";
        public string Status { get; set; } = "";
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public decimal TotalPrice { get; set; }
        public int? BookingId { get; set; }
        public string CustomerName { get; set; } = "";
        public List<RentalPaymentInfo> Payments { get; set; } = new();
        public List<RentalItemInfo> Items { get; set; } = new();
    }

    public class RentalPaymentInfo
    {
        public string Status { get; set; } = "";
        public decimal Amount { get; set; }
        public string PaymentMethod { get; set; } = "";
    }

    public class RentalItemInfo
    {
        public int RentalItemId { get; set; }
        public string ItemNumber { get; set; } = "";
        public string Category { get; set; } = "";
        public string Size { get; set; } = "";
        public string Status { get; set; } = "";
        public DateTime? HandedOutAt { get; set; }
        public DateTime? ReturnedAt { get; set; }
        public bool IsDamaged { get; set; }
        public string Brand { get; set; } = "";
        public string Model { get; set; } = "";
    }
}