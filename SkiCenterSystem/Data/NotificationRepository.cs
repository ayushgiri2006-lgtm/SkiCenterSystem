using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Data
{
    public class NotificationRepository
    {
        private readonly SkiCenterDbContextFactory _contextFactory;

        public NotificationRepository()
        {
            _contextFactory = new SkiCenterDbContextFactory();
        }

        // Skapa och spara en ny notis.
        public async Task AddNotificationAsync(Notification notification)
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            context.Notifications.Add(notification);

            await context.SaveChangesAsync();
        }

        // Hämta alla olästa notiser för en viss användare.
        public async Task<List<Notification>> GetUnreadNotificationsAsync(
            int userId)
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            return await context.Notifications
                .AsNoTracking()
                .Where(n =>
                    n.UserId == userId &&
                    !n.IsRead)
                .OrderByDescending(n => n.CreatedAt)
                .ToListAsync();
        }

        // Hämta olästa notiser för en viss kategori.
        // Exempel: Arrivals, Departures eller Cleaning.
        public async Task<List<Notification>>
            GetUnreadNotificationsByCategoryAsync(
                int userId,
                string category)
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            return await context.Notifications
                .AsNoTracking()
                .Where(n =>
                    n.UserId == userId &&
                    !n.IsRead &&
                    n.Category == category)
                .OrderByDescending(n => n.CreatedAt)
                .ToListAsync();
        }

        // Räkna olästa notiser i en kategori.
        // Det här talet kommer senare visas i den röda cirkeln.
        public async Task<int> GetUnreadCountAsync(
            int userId,
            string category)
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            return await context.Notifications
                .CountAsync(n =>
                    n.UserId == userId &&
                    !n.IsRead &&
                    n.Category == category);
        }

        // Markera alla notiser i en kategori som lästa.
        // När användaren öppnar exempelvis Städning
        // kommer den röda notisen då att försvinna.
        public async Task MarkCategoryAsReadAsync(
            int userId,
            string category)
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            List<Notification> notifications =
                await context.Notifications
                    .Where(n =>
                        n.UserId == userId &&
                        !n.IsRead &&
                        n.Category == category)
                    .ToListAsync();

            if (notifications.Count == 0)
                return;

            DateTime readAt = DateTime.Now;

            foreach (Notification notification in notifications)
            {
                notification.IsRead = true;
                notification.ReadAt = readAt;
            }

            await context.SaveChangesAsync();
        }

        // Markera en enskild notis som läst.
        public async Task MarkAsReadAsync(
            int notificationId,
            int userId)
        {
            await using var context =
                _contextFactory.CreateDbContext(Array.Empty<string>());

            Notification? notification =
                await context.Notifications
                    .FirstOrDefaultAsync(n =>
                        n.NotificationId == notificationId &&
                        n.UserId == userId);

            if (notification == null || notification.IsRead)
                return;

            notification.IsRead = true;
            notification.ReadAt = DateTime.Now;

            await context.SaveChangesAsync();
        }
    }
}