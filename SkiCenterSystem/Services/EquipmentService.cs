using System.Collections.Generic;
using System.Threading.Tasks;
using SkiCenterSystem.Data;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Services
{
    // Service för utrustning i skidshopen.
    // Vyerna anropar denna klass i stället för EquipmentRepository,
    // så att vyerna inte känner till datalagret.
    public class EquipmentService
    {
        private readonly EquipmentRepository equipmentRepository;

        public EquipmentService()
        {
            equipmentRepository = new EquipmentRepository();
        }

        public Task<List<EquipmentItem>> GetAllEquipmentAsync()
            => equipmentRepository.GetAllEquipmentAsync();

        public Task<EquipmentItem?> GetEquipmentByIdAsync(int equipmentItemId)
            => equipmentRepository.GetEquipmentByIdAsync(equipmentItemId);

        public Task<EquipmentItem?> GetEquipmentByItemNumberAsync(string itemNumber)
            => equipmentRepository.GetEquipmentByItemNumberAsync(itemNumber);

        public Task<List<EquipmentItem>> GetEquipmentByStatusAsync(string status)
            => equipmentRepository.GetEquipmentByStatusAsync(status);

        public Task<List<EquipmentItem>> GetEquipmentByTypeAsync(int equipmentTypeId)
            => equipmentRepository.GetEquipmentByTypeAsync(equipmentTypeId);

        public Task<List<EquipmentItem>> SearchEquipmentAsync(string searchText)
            => equipmentRepository.SearchEquipmentAsync(searchText);

        public Task<List<EquipmentType>> GetEquipmentTypesAsync()
            => equipmentRepository.GetEquipmentTypesAsync();

        // Ändrar status. Blockeras om exemplaret har en aktiv eller kommande uthyrning.
        public Task<bool> UpdateEquipmentStatusAsync(int equipmentItemId, string newStatus)
            => equipmentRepository.UpdateEquipmentStatusAsync(equipmentItemId, newStatus);

        // Sparar ändringar på ett exemplar (märke, modell, storlek, status och aktiv).
        public Task<bool> UpdateEquipmentAsync(EquipmentItem updatedEquipment)
            => equipmentRepository.UpdateEquipmentAsync(updatedEquipment);
    }
}