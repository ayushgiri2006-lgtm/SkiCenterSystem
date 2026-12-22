using SkiCenterSystem.Models;

namespace SkiCenterSystem.Services
{
    /// <summary>
    /// Inloggat konto för den aktuella programinstansen.
    /// Gemensamma konton som reception1 stöds utan ändringar i inloggningen.
    /// </summary>
    public static class CurrentUserService
    {
        public static int? UserId { get; private set; }
        public static string Username { get; private set; } = "";

        public static void SetCurrentUser(User user)
        {
            ArgumentNullException.ThrowIfNull(user);
            UserId = user.UserId;
            Username = user.Username;
        }

        public static void Clear()
        {
            UserId = null;
            Username = "";
        }
    }
}
