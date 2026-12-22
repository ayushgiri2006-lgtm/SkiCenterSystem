using SkiCenterSystem.Data;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Services
{
    public class NotificationService
    {
        private readonly NotificationRepository notificationRepository;

        public NotificationService()
        {
            notificationRepository = new NotificationRepository();
        }

        // Skapa en ny notis.
        public async Task CreateNotificationAsync(
            int userId,
            string category,
            string title,
            string message,
            int? relatedEntityId = null)
        {
            Notification notification = new Notification
            {
                UserId = userId,
                Category = category,
                Title = title,
                Message = message,
                RelatedEntityId = relatedEntityId,
                IsRead = false,
                CreatedAt = DateTime.Now
            };

            await notificationRepository.AddNotificationAsync(notification);
        }

        // Hämta alla olästa notiser för användaren.
        public async Task<List<Notification>> GetUnreadNotificationsAsync(
            int userId)
        {
            return await notificationRepository
                .GetUnreadNotificationsAsync(userId);
        }

        // Hämta olästa notiser inom en viss kategori.
        public async Task<List<Notification>>
            GetUnreadNotificationsByCategoryAsync(
                int userId,
                string category)
        {
            return await notificationRepository
                .GetUnreadNotificationsByCategoryAsync(
                    userId,
                    category);
        }

        // Hämta antalet olästa notiser.
        // Det här används senare till den röda badge-siffran.
        public async Task<int> GetUnreadCountAsync(
            int userId,
            string category)
        {
            return await notificationRepository
                .GetUnreadCountAsync(
                    userId,
                    category);
        }

        // När användaren öppnar ett område
        // markeras alla notiser där som lästa.
        public async Task MarkCategoryAsReadAsync(
            int userId,
            string category)
        {
            await notificationRepository
                .MarkCategoryAsReadAsync(
                    userId,
                    category);
        }

        // Markera en enda notis som läst.
        public async Task MarkAsReadAsync(
            int notificationId,
            int userId)
        {
            await notificationRepository
                .MarkAsReadAsync(
                    notificationId,
                    userId);
        }
    }
}