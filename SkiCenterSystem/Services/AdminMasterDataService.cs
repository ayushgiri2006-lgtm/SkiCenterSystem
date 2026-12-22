using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Services
{
    /// <summary>
    /// PB19 – Grunduppgifter: läser och sparar grundregistren.
    /// Namn och lokalnummer är låsta eftersom systemet söker på dem.
    /// </summary>
    public class AdminMasterDataService
    {
        public static readonly string[] ConferenceStatuses = { "Tillgänglig", "Ur drift" };

        // En rad i tabellen på sidan Grundregister.
        public sealed class RegisterRow
        {
            public string Register { get; init; } = "";
            public int Id { get; init; }
            public string Name { get; init; } = "";
            public string Detail { get; init; } = "";
            public string Description { get; init; } = "";
            public bool IsActive { get; init; } = true;
            public string StatusText => IsActive ? "Aktiv" : "Inaktiv";
            public int UsageCount { get; init; }

            // Fält för redigering
            public int Capacity { get; init; }
            public string Status { get; init; } = "";
            public string FirstName { get; init; } = "";
            public string LastName { get; init; } = "";
            public string Phone { get; init; } = "";
            public string Email { get; init; } = "";
            public string Specialization { get; init; } = "";
        }

        // =========================================================
        // BOENDETYPER
        // =========================================================

        public async Task<List<RegisterRow>> GetAccommodationTypesAsync()
        {
            await using SkiCenterDbContext db = CreateContext();
            return await db.AccommodationTypes.AsNoTracking()
                .Where(t => t.Accommodations.Any(a => a.IsActive))
                .OrderBy(t => t.Name)
                .Select(t => new RegisterRow
                {
                    Register = "AccommodationType",
                    Id = t.AccommodationTypeId,
                    Name = t.Name,
                    Description = t.Description,
                    Detail = t.Accommodations.Count(a => a.IsActive) + " aktiva boenden",
                    UsageCount = t.Accommodations.Count()
                })
                .ToListAsync();
        }

        public async Task UpdateAccommodationTypeAsync(int id, string description)
        {
            description = Clean(description, 500, "Beskrivningen");

            await using SkiCenterDbContext db = CreateContext();
            AccommodationType type = await db.AccommodationTypes.FirstOrDefaultAsync(t => t.AccommodationTypeId == id)
                ?? throw new InvalidOperationException("Boendetypen hittades inte.");

            if (type.Description == description) return;

            AdminAuditLogger.Add(db, "Update", "AccommodationType", id,
                $"Beskrivning för boendetypen {type.Name} ändrades.");
            type.Description = description;
            await db.SaveChangesAsync();
        }

        // =========================================================
        // UTRUSTNINGSKATEGORIER
        // =========================================================

        public async Task<List<RegisterRow>> GetEquipmentTypesAsync()
        {
            await using SkiCenterDbContext db = CreateContext();
            return await db.EquipmentTypes.AsNoTracking()
                .OrderBy(t => t.Name)
                .Select(t => new RegisterRow
                {
                    Register = "EquipmentType",
                    Id = t.EquipmentTypeId,
                    Name = t.Name,
                    Description = t.Description,
                    IsActive = t.IsActive,
                    Detail = t.EquipmentItems.Count(i => i.IsActive) + " aktiva artiklar",
                    UsageCount = t.EquipmentItems.Count()
                })
                .ToListAsync();
        }

        public async Task UpdateEquipmentTypeAsync(int id, string description, bool isActive)
        {
            description = Clean(description, 500, "Beskrivningen");

            await using SkiCenterDbContext db = CreateContext();
            EquipmentType type = await db.EquipmentTypes.FirstOrDefaultAsync(t => t.EquipmentTypeId == id)
                ?? throw new InvalidOperationException("Utrustningskategorin hittades inte.");

            if (!isActive && type.IsActive)
            {
                // En kategori med utlämnad utrustning ska inte kunna inaktiveras.
                bool inUse = await db.RentalItems.AnyAsync(ri =>
                    ri.EquipmentItem != null &&
                    ri.EquipmentItem.EquipmentTypeId == id &&
                    ri.HandedOutAt != null && ri.ReturnedAt == null);
                if (inUse)
                    throw new InvalidOperationException(
                        "Kategorin har utrustning som är utlämnad just nu och kan inte inaktiveras.");
            }

            var changes = new List<string>();
            if (type.Description != description) changes.Add("beskrivning");
            if (type.IsActive != isActive) changes.Add(isActive ? "aktiverad" : "inaktiverad");
            if (changes.Count == 0) return;

            type.Description = description;
            type.IsActive = isActive;
            AdminAuditLogger.Add(db, "Update", "EquipmentType", id,
                $"Utrustningskategorin {type.Name} ändrades: {string.Join(", ", changes)}.");
            await db.SaveChangesAsync();
        }

        // =========================================================
        // KONFERENSLOKALER
        // =========================================================

        public async Task<List<RegisterRow>> GetConferenceRoomsAsync()
        {
            await using SkiCenterDbContext db = CreateContext();
            return await db.ConferenceRooms.AsNoTracking()
                .OrderBy(r => r.RoomNumber)
                .Select(r => new RegisterRow
                {
                    Register = "ConferenceRoom",
                    Id = r.ConferenceRoomId,
                    Name = r.RoomNumber,
                    Detail = r.RoomType + " · " + r.Capacity + " platser",
                    Description = r.Comment,
                    IsActive = r.IsActive,
                    Capacity = r.Capacity,
                    Status = r.Status
                })
                .ToListAsync();
        }

        public async Task UpdateConferenceRoomAsync(int id, int capacity, string status, string comment, bool isActive)
        {
            if (capacity < 1 || capacity > 1000)
                throw new InvalidOperationException("Kapaciteten måste vara mellan 1 och 1000 platser.");
            status = (status ?? "").Trim();
            if (status.Length == 0 || status.Length > 50)
                throw new InvalidOperationException("Välj en status.");
            comment = Clean(comment, 1000, "Kommentaren");

            await using SkiCenterDbContext db = CreateContext();
            ConferenceRoom room = await db.ConferenceRooms.FirstOrDefaultAsync(r => r.ConferenceRoomId == id)
                ?? throw new InvalidOperationException("Konferenslokalen hittades inte.");

            var changes = new List<string>();
            if (room.Capacity != capacity) changes.Add($"kapacitet {room.Capacity} → {capacity}");
            if (room.Status != status) changes.Add($"status {room.Status} → {status}");
            if (room.Comment != comment) changes.Add("kommentar");
            if (room.IsActive != isActive) changes.Add(isActive ? "aktiverad" : "inaktiverad");
            if (changes.Count == 0) return;

            room.Capacity = capacity;
            room.Status = status;
            room.Comment = comment;
            room.IsActive = isActive;
            AdminAuditLogger.Add(db, "Update", "ConferenceRoom", id,
                $"Konferenslokal {room.RoomNumber} ändrades: {string.Join(", ", changes)}.");
            await db.SaveChangesAsync();
        }

        // =========================================================
        // INSTRUKTÖRER
        // =========================================================

        public async Task<List<RegisterRow>> GetInstructorsAsync()
        {
            await using SkiCenterDbContext db = CreateContext();
            DateTime now = DateTime.Now;
            return await db.Instructors.AsNoTracking()
                .OrderByDescending(i => i.IsActive)
                .ThenBy(i => i.LastName)
                .ThenBy(i => i.FirstName)
                .Select(i => new RegisterRow
                {
                    Register = "Instructor",
                    Id = i.InstructorId,
                    Name = i.FirstName + " " + i.LastName,
                    Detail = i.Specialization,
                    Description = i.Comment,
                    IsActive = i.IsActive,
                    FirstName = i.FirstName,
                    LastName = i.LastName,
                    Phone = i.Phone,
                    Email = i.Email,
                    Specialization = i.Specialization,
                    UsageCount = i.SkiLessonSessions.Count(s => s.StartDateTime >= now)
                })
                .ToListAsync();
        }

        public async Task<int> SaveInstructorAsync(
            int? id, string firstName, string lastName, string phone,
            string email, string specialization, string comment, bool isActive)
        {
            firstName = Clean(firstName, 100, "Förnamnet");
            lastName = Clean(lastName, 100, "Efternamnet");
            phone = Clean(phone, 50, "Telefonnumret");
            email = Clean(email, 200, "E-postadressen");
            specialization = Clean(specialization, 150, "Inriktningen");
            comment = Clean(comment, 1000, "Kommentaren");

            if (firstName.Length == 0 || lastName.Length == 0)
                throw new InvalidOperationException("Ange både för- och efternamn.");
            if (email.Length > 0 && (!email.Contains('@') || email.Contains(' ')))
                throw new InvalidOperationException("E-postadressen ser inte giltig ut.");

            await using SkiCenterDbContext db = CreateContext();

            // Ny instruktör
            if (id == null)
            {
                var created = new Instructor
                {
                    FirstName = firstName,
                    LastName = lastName,
                    Phone = phone,
                    Email = email,
                    Specialization = specialization,
                    Comment = comment,
                    IsActive = true
                };
                db.Instructors.Add(created);
                await db.SaveChangesAsync();
                AdminAuditLogger.Add(db, "Create", "Instructor", created.InstructorId,
                    $"Instruktör {firstName} {lastName} lades till.");
                await db.SaveChangesAsync();
                return created.InstructorId;
            }

            // Ändra befintlig instruktör
            Instructor instructor = await db.Instructors.FirstOrDefaultAsync(i => i.InstructorId == id.Value)
                ?? throw new InvalidOperationException("Instruktören hittades inte.");

            if (!isActive && instructor.IsActive)
            {
                DateTime now = DateTime.Now;
                int upcoming = await db.SkiLessonSessions.CountAsync(s =>
                    s.InstructorId == instructor.InstructorId && s.StartDateTime >= now &&
                    s.Status != "Inställd" && s.Status != "Avbokad");
                if (upcoming > 0)
                    throw new InvalidOperationException(
                        $"Instruktören har {upcoming} kommande lektionstillfällen. " +
                        "Byt instruktör för dem i Skidskolan innan instruktören inaktiveras.");
            }

            instructor.FirstName = firstName;
            instructor.LastName = lastName;
            instructor.Phone = phone;
            instructor.Email = email;
            instructor.Specialization = specialization;
            instructor.Comment = comment;
            bool activeChanged = instructor.IsActive != isActive;
            instructor.IsActive = isActive;

            AdminAuditLogger.Add(db, "Update", "Instructor", instructor.InstructorId,
                $"Instruktör {firstName} {lastName} ändrades" +
                (activeChanged ? (isActive ? " och aktiverades." : " och inaktiverades.") : "."));
            await db.SaveChangesAsync();
            return instructor.InstructorId;
        }

        // =========================================================
        // HJÄLPMETODER
        // =========================================================

        private static string Clean(string? value, int max, string field)
        {
            string v = (value ?? "").Trim();
            if (v.Length > max)
                throw new InvalidOperationException($"{field} får vara högst {max} tecken.");
            return v;
        }

        private static SkiCenterDbContext CreateContext()
            => new SkiCenterDbContextFactory().CreateDbContext(Array.Empty<string>());
    }
}
