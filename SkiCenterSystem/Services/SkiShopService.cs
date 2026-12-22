using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;

namespace SkiCenterSystem.Services
{
    // Hämtar data till skidshopens vy: utrustningslista, uthyrningar, statistik och storlekar.
    // Flyttad från SkiShopView så att vyn inte känner till datalagret.
    public class SkiShopService
    {
        private static SkiCenterDbContext CreateContext()
            => new SkiCenterDbContextFactory().CreateDbContext(Array.Empty<string>());

        // En sida i utrustningsregistret, med sökning och filter
        public async Task<SkiShopEquipmentPage> GetEquipmentPageAsync(
            string search,
            string selectedCategory,
            string filterSize,
            string filterStatus,
            int page,
            int pageSize)
        {
            await using var db = CreateContext();

            // Hämta de få kategorierna separat. Det tar bort JOIN ur den långsamma sidfrågan.
            var categories = await db.EquipmentTypes.AsNoTracking()
                .Select(type => new { type.EquipmentTypeId, type.Name })
                .ToListAsync();
            var categoryNames = categories.ToDictionary(x => x.EquipmentTypeId, x => x.Name);
            var matchingCategoryIds = categories
                .Where(x => x.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
                .Select(x => x.EquipmentTypeId).ToArray();

            var query = db.EquipmentItems.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(selectedCategory))
            {
                var selectedTypeIds = categories
                    .Where(x => string.Equals(x.Name, selectedCategory, StringComparison.OrdinalIgnoreCase))
                    .Select(x => x.EquipmentTypeId).ToArray();
                query = query.Where(item => selectedTypeIds.Contains(item.EquipmentTypeId));
            }
            if (filterSize == "Ej angiven") query = query.Where(item => item.Size == "" || item.Size == null);
            else if (filterSize != "Alla storlekar") query = query.Where(item => item.Size == filterSize);
            if (filterStatus == "Ur drift") query = query.Where(item => !item.IsActive);
            else if (filterStatus != "Alla statusar") query = query.Where(item => item.IsActive && item.Status == filterStatus);
            if (search.Length > 0)
            {
                query = query.Where(item =>
                    item.ItemNumber.Contains(search) ||
                    item.Brand.Contains(search) ||
                    item.Model.Contains(search) ||
                    item.Size.Contains(search) ||
                    matchingCategoryIds.Contains(item.EquipmentTypeId));
            }

            int count = await query.CountAsync();
            int maxPage = Math.Max(0, (count - 1) / pageSize);
            if (page > maxPage) page = maxPage;

            // Sortera efter primärnyckel (snabbt index) och hämta bara aktuell sida
            var rawRows = await query
                .OrderBy(item => item.EquipmentItemId)
                .Skip(page * pageSize)
                .Take(pageSize)
                .Select(item => new
                {
                    item.EquipmentItemId,
                    item.ItemNumber,
                    item.EquipmentTypeId,
                    item.Brand,
                    item.Model,
                    item.Size,
                    item.Status,
                    item.IsActive
                })
                .ToListAsync();

            var items = rawRows.Select(item => new SkiShopEquipmentItem
            {
                EquipmentItemId = item.EquipmentItemId,
                ItemNumber = item.ItemNumber,
                Category = categoryNames.TryGetValue(item.EquipmentTypeId, out string? name) ? name : "Okänd",
                Brand = item.Brand,
                Model = item.Model,
                Size = item.Size,
                Status = item.IsActive ? item.Status : "Ur drift"
            }).ToList();

            return new SkiShopEquipmentPage
            {
                CategoryNames = categories.Select(c => c.Name).ToList(),
                TotalCount = count,
                Page = page,
                Items = items
            };
        }

        // Uthyrningar för vald flik (max 100, nyast först)
        public async Task<List<SkiShopRentalItem>> GetRentalsAsync(string tab, string search)
        {
            await using var db = CreateContext();
            var query = db.Rentals.AsNoTracking().AsQueryable();
            DateTime today = DateTime.Today;
            DateTime tomorrow = today.AddDays(1);

            if (tab == "Reservations")
                query = query.Where(r => r.Status == "Reserverad");
            else if (tab == "Active")
                query = query.Where(r => r.Status == "Uthyrd" &&
                    r.RentalItems.Any(ri => ri.Status == "Uthyrd"));
            else if (tab == "DueToday")
                query = query.Where(r => r.Status == "Uthyrd" &&
                    r.EndDate >= today && r.EndDate < tomorrow &&
                    r.RentalItems.Any(ri => ri.Status == "Uthyrd"));
            else if (tab == "Returned")
                query = query.Where(r => r.Status == "Återlämnad");
            else if (tab == "Late")
                query = query.Where(r => r.Status == "Uthyrd" && r.EndDate < today &&
                    r.RentalItems.Any(ri => ri.Status == "Uthyrd"));
            else if (tab == "History")
                query = query.Where(r => r.Status == "Återlämnad" || r.Status == "Avbokad");

            if (search.Length > 0)
            {
                query = query.Where(r => r.RentalNumber.Contains(search) ||
                    r.Status.Contains(search) ||
                    (r.Customer != null && r.Customer.Name.Contains(search)) ||
                    r.RentalItems.Any(ri => ri.EquipmentItem != null && ri.EquipmentItem.ItemNumber.Contains(search)));
            }

            return await query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.RentalId)
                .Take(100)
                .Select(r => new SkiShopRentalItem
                {
                    RentalId = r.RentalId,
                    Number = r.RentalNumber,
                    CustomerName = r.Customer == null ? "Okänd kund" : r.Customer.Name,
                    StartDate = r.StartDate,
                    EndDate = r.EndDate,
                    Status = r.Status,
                    TotalPrice = r.TotalPrice,
                    BookingId = r.BookingId
                }).ToListAsync();
        }

        // Siffrorna i översiktskorten. SQL räknar på servern, inga stora listor hämtas.
        public async Task<SkiShopRentalStatistics> GetRentalStatisticsAsync()
        {
            await using var db = CreateContext();
            DateTime today = DateTime.Today;
            DateTime tomorrow = today.AddDays(1);

            return new SkiShopRentalStatistics
            {
                Reserved = await db.Rentals.AsNoTracking().CountAsync(r => r.Status == "Reserverad"),
                Active = await db.Rentals.AsNoTracking().CountAsync(r => r.Status == "Uthyrd" &&
                    r.RentalItems.Any(ri => ri.Status == "Uthyrd")),
                DueToday = await db.Rentals.AsNoTracking().CountAsync(r => r.Status == "Uthyrd" &&
                    r.EndDate >= today && r.EndDate < tomorrow && r.RentalItems.Any(ri => ri.Status == "Uthyrd")),
                Late = await db.Rentals.AsNoTracking().CountAsync(r => r.Status == "Uthyrd" &&
                    r.EndDate < today && r.RentalItems.Any(ri => ri.Status == "Uthyrd"))
            };
        }

        // Unika storlekar för vald kategori (eller alla kategorier)
        public async Task<List<string>> GetSizesAsync(string selectedCategory)
        {
            await using var db = CreateContext();
            var names = await db.EquipmentTypes.AsNoTracking()
                .Select(t => new { t.EquipmentTypeId, t.Name }).ToListAsync();
            var ids = names
                .Where(t => string.IsNullOrEmpty(selectedCategory) || t.Name == selectedCategory)
                .Select(t => t.EquipmentTypeId).ToArray();
            return await db.EquipmentItems.AsNoTracking()
                .Where(i => ids.Contains(i.EquipmentTypeId) && i.Size != null && i.Size != "")
                .Select(i => i.Size).Distinct().ToListAsync();
        }
    }

    // Resultat för en sida i utrustningsregistret
    public class SkiShopEquipmentPage
    {
        public List<string> CategoryNames { get; set; } = new();
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public List<SkiShopEquipmentItem> Items { get; set; } = new();
    }

    public class SkiShopEquipmentItem
    {
        public int EquipmentItemId { get; set; }
        public string ItemNumber { get; set; } = "";
        public string Category { get; set; } = "";
        public string Brand { get; set; } = "";
        public string Model { get; set; } = "";
        public string Size { get; set; } = "";
        public string Status { get; set; } = "";
    }

    public class SkiShopRentalItem
    {
        public int RentalId { get; set; }
        public string Number { get; set; } = "";
        public string CustomerName { get; set; } = "";
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public string Status { get; set; } = "";
        public decimal TotalPrice { get; set; }
        public int? BookingId { get; set; }
    }

    public class SkiShopRentalStatistics
    {
        public int Reserved { get; set; }
        public int Active { get; set; }
        public int DueToday { get; set; }
        public int Late { get; set; }
    }
}