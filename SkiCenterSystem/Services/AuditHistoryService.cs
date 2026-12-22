using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Services
{
    // Hämtar ändringshistoriken (AuditLogs) för Chef och Administratör.
    // Flyttad från DashboardView.AuditHistory så att vyn inte känner till datalagret.
    public class AuditHistoryService
    {
        public async Task<List<AuditHistoryEntry>> GetLatestAsync(int limit)
        {
            await using var db = new SkiCenterDbContextFactory().CreateDbContext(Array.Empty<string>());

            // Hämtar de senaste händelserna, nyast först
            var logs = await db.AuditLogs.AsNoTracking()
                .OrderByDescending(x => x.AuditLogId)
                .Take(limit)
                .ToListAsync();

            // Slår upp användarnamn för varje UserId
            var userRepo = new UserRepository();
            var usernames = Enum.GetValues<UserRole>()
                .SelectMany(role => userRepo.GetUsersByRole(role))
                .GroupBy(u => u.UserId)
                .ToDictionary(g => g.Key, g => g.First().Username);

            return logs.Select(x => new AuditHistoryEntry
            {
                CreatedAt = x.CreatedAt,
                Account = x.UserId.HasValue && usernames.TryGetValue(x.UserId.Value, out var username)
                    ? username : "System/okänt",
                Action = x.Action,
                EntityType = x.EntityType,
                EntityId = x.EntityId,
                Description = x.Description
            }).ToList();
        }
    }

    // En rad i ändringshistoriken, färdig att visa i vyn
    public class AuditHistoryEntry
    {
        public DateTime CreatedAt { get; set; }
        public string Account { get; set; } = "";
        public string Action { get; set; } = "";
        public string EntityType { get; set; } = "";
        public int? EntityId { get; set; }
        public string Description { get; set; } = "";
    }
}