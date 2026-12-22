using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using SkiCenterSystem.Database;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Services
{
    /// <summary>
    /// PB19: Lägger till en rad i den befintliga tabellen AuditLogs
    /// för Administratörens ändringar. Visas i sidan Ändringshistorik.
    /// </summary>
    internal static class AdminAuditLogger
    {
        public static void Add(
            SkiCenterDbContext db,
            string action,
            string entityType,
            int? entityId,
            string description)
        {
            db.AuditLogs.Add(new AuditLog
            {
                UserId = CurrentUserService.UserId,
                Action = action,
                EntityType = entityType,
                EntityId = entityId,
                Description = description.Length > 1000
                    ? description.Substring(0, 1000)
                    : description,
                CreatedAt = DateTime.Now
            });
        }
    }
}