using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Data
{
    public class EquipmentRepository
    {
        private readonly SkiCenterDbContextFactory _contextFactory = new();

        // Dessa metoder används av andra delar av projektet. Signaturerna behålls.
        public async Task<List<EquipmentItem>> GetAllEquipmentAsync()
        {
            await using var context = _contextFactory.CreateDbContext(Array.Empty<string>());
            return await context.EquipmentItems.AsNoTracking()
                .Include(item => item.EquipmentType)
                .Where(item => item.IsActive)
                .OrderBy(item => item.EquipmentItemId)
                .ToListAsync();
        }

        public async Task<EquipmentItem?> GetEquipmentByIdAsync(int equipmentItemId)
        {
            await using var context = _contextFactory.CreateDbContext(Array.Empty<string>());
            return await context.EquipmentItems.AsNoTracking()
                .Include(item => item.EquipmentType)
                .FirstOrDefaultAsync(item => item.EquipmentItemId == equipmentItemId && item.IsActive);
        }

        public async Task<EquipmentItem?> GetEquipmentByItemNumberAsync(string itemNumber)
        {
            if (string.IsNullOrWhiteSpace(itemNumber)) return null;
            string normalized = itemNumber.Trim();
            await using var context = _contextFactory.CreateDbContext(Array.Empty<string>());
            return await context.EquipmentItems.AsNoTracking()
                .Include(item => item.EquipmentType)
                .FirstOrDefaultAsync(item => item.ItemNumber == normalized && item.IsActive);
        }

        public async Task<List<EquipmentItem>> GetEquipmentByStatusAsync(string status)
        {
            if (string.IsNullOrWhiteSpace(status)) return await GetAllEquipmentAsync();
            string normalized = status.Trim();
            await using var context = _contextFactory.CreateDbContext(Array.Empty<string>());
            return await context.EquipmentItems.AsNoTracking()
                .Include(item => item.EquipmentType)
                .Where(item => item.IsActive && item.Status == normalized)
                .OrderBy(item => item.EquipmentItemId)
                .ToListAsync();
        }

        public async Task<List<EquipmentItem>> GetEquipmentByTypeAsync(int equipmentTypeId)
        {
            await using var context = _contextFactory.CreateDbContext(Array.Empty<string>());
            return await context.EquipmentItems.AsNoTracking()
                .Include(item => item.EquipmentType)
                .Where(item => item.IsActive && item.EquipmentTypeId == equipmentTypeId)
                .OrderBy(item => item.EquipmentItemId)
                .ToListAsync();
        }

        public async Task<List<EquipmentItem>> SearchEquipmentAsync(string searchText)
        {
            if (string.IsNullOrWhiteSpace(searchText)) return await GetAllEquipmentAsync();
            string search = searchText.Trim();
            await using var context = _contextFactory.CreateDbContext(Array.Empty<string>());
            return await context.EquipmentItems.AsNoTracking()
                .Include(item => item.EquipmentType)
                .Where(item => item.IsActive &&
                    (item.ItemNumber.Contains(search) ||
                     item.Brand.Contains(search) ||
                     item.Model.Contains(search) ||
                     item.Size.Contains(search) ||
                     item.Status.Contains(search) ||
                     (item.EquipmentType != null && item.EquipmentType.Name.Contains(search))))
                .OrderBy(item => item.EquipmentItemId)
                .ToListAsync();
        }

        public async Task<List<EquipmentType>> GetEquipmentTypesAsync()
        {
            await using var context = _contextFactory.CreateDbContext(Array.Empty<string>());
            return await context.EquipmentTypes.AsNoTracking()
                .Where(type => type.IsActive)
                .OrderBy(type => type.Name)
                .ToListAsync();
        }

        // Förhindrar olämpliga statusbyten medan ett exemplar har en
        // pågående eller framtida reservation. Avslutade historiska hyror blockerar inte.
        private static async Task<bool> HasOpenRentalAsync(SkiCenterDbContext context, int id)
        {
            DateTime today = DateTime.Today;
            return await context.RentalItems.AsNoTracking().AnyAsync(ri =>
                ri.EquipmentItemId == id &&
                ri.Rental != null &&
                ri.Rental.EndDate > today &&
                ri.Rental.Status != "Avbokad" &&
                ri.Rental.Status != "Återlämnad" &&
                ri.Status != "Återlämnad" &&
                ri.Status != "Avbokad");
        }

        public async Task<bool> UpdateEquipmentStatusAsync(int equipmentItemId, string newStatus)
        {
            if (string.IsNullOrWhiteSpace(newStatus)) return false;
            string status = newStatus.Trim();
            await using var context = _contextFactory.CreateDbContext(Array.Empty<string>());
            var item = await context.EquipmentItems
                .FirstOrDefaultAsync(e => e.EquipmentItemId == equipmentItemId && e.IsActive);
            if (item == null) return false;

            if (!string.Equals(item.Status, status, StringComparison.OrdinalIgnoreCase) &&
                await HasOpenRentalAsync(context, equipmentItemId))
            {
                throw new InvalidOperationException(
                    "Utrustningen har en aktiv eller kommande uthyrning. Hantera uthyrningen innan status ändras.");
            }
            item.Status = status;
            await context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> UpdateEquipmentAsync(EquipmentItem updatedEquipment)
        {
            if (updatedEquipment == null) throw new ArgumentNullException(nameof(updatedEquipment));

            await using var context = _contextFactory.CreateDbContext(Array.Empty<string>());
            var item = await context.EquipmentItems
                .FirstOrDefaultAsync(e => e.EquipmentItemId == updatedEquipment.EquipmentItemId);
            if (item == null) return false;

            string newStatus = (updatedEquipment.Status ?? "Tillgänglig").Trim();
            bool changesAvailability = item.IsActive != updatedEquipment.IsActive ||
                !string.Equals(item.Status, newStatus, StringComparison.OrdinalIgnoreCase);
            if (changesAvailability && await HasOpenRentalAsync(context, item.EquipmentItemId))
            {
                throw new InvalidOperationException(
                    "Exemplaret är reserverat eller uthyrt. Du kan ändra storlek och modell, men inte status eller aktivering innan uthyrningen hanterats.");
            }

            item.Brand = (updatedEquipment.Brand ?? "").Trim();
            item.Model = (updatedEquipment.Model ?? "").Trim();
            item.Size = (updatedEquipment.Size ?? "").Trim();
            item.Status = newStatus;
            item.Comment = (updatedEquipment.Comment ?? "").Trim();
            item.IsActive = updatedEquipment.IsActive;
            await context.SaveChangesAsync();
            return true;
        }
    }
}
