using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Services
{
    // Komplettering: Användarhantering och behörigheter.
    // Konton raderas aldrig, de inaktiveras (historiken pekar på UserId).
    public class AdminUserService
    {
        private static readonly Regex UsernamePattern =
            new Regex("^[a-zA-Z0-9._-]{3,50}$", RegexOptions.Compiled);

        public sealed class UserRow
        {
            public int UserId { get; init; }
            public string Username { get; init; } = "";
            public string FullName { get; init; } = "";
            public string Email { get; init; } = "";
            public UserRole Role { get; init; }
            public string RoleText => RoleDisplayName(Role);
            public bool IsActive { get; init; }
            public string StatusText => IsActive ? "Aktiv" : "Inaktiv";
            public string CreatedText { get; init; } = "";
            public string LastLoginText { get; init; } = "";
        }

        public static string RoleDisplayName(UserRole role) => role switch
        {
            UserRole.Administrator => "Administratör",
            _ => role.ToString()
        };

        // Vad varje roll får göra (visas vid rollval).
        public static string RoleDescription(UserRole role) => role switch
        {
            UserRole.Reception => "Kunder, bokningar, boende och skidskola.",
            UserRole.Skidshop => "Uthyrning, reservationer, utrustningsregister och skidskola.",
            UserRole.Ekonomi => "Betalningar, fakturaunderlag, bokföringsexport och rapporter.",
            UserRole.Chef => "Översikt, rapporter, ändringshistorik och kundvillkor.",
            UserRole.Administrator => "Användare, behörigheter, prislistor, grundregister och ändringshistorik.",
            _ => ""
        };

        public async Task<List<UserRow>> GetUsersAsync()
        {
            await using SkiCenterDbContext db = CreateContext();

            var users = await db.Users
                .AsNoTracking()
                .OrderBy(u => u.Username)
                .ToListAsync();

            return users
                .OrderByDescending(u => u.IsActive)
                .ThenBy(u => u.Role)
                .ThenBy(u => u.Username)
                .Select(u => new UserRow
                {
                    UserId = u.UserId,
                    Username = u.Username,
                    FullName = u.FullName,
                    Email = u.Email,
                    Role = u.Role,
                    IsActive = u.IsActive,
                    CreatedText = u.CreatedAt.ToString("yyyy-MM-dd"),
                    LastLoginText = u.LastLoginAt?.ToString("yyyy-MM-dd HH:mm") ?? "Aldrig"
                })
                .ToList();
        }

        public async Task<(int Total, int Active, int Administrators)> GetCountsAsync()
        {
            await using SkiCenterDbContext db = CreateContext();
            int total = await db.Users.CountAsync();
            int active = await db.Users.CountAsync(u => u.IsActive);
            int admins = await db.Users.CountAsync(u => u.IsActive && u.Role == UserRole.Administrator);
            return (total, active, admins);
        }

        public async Task<int> CreateUserAsync(
            string username,
            string fullName,
            string email,
            UserRole role,
            string password)
        {
            username = (username ?? "").Trim();
            fullName = (fullName ?? "").Trim();
            email = (email ?? "").Trim();

            ValidateUsername(username);
            ValidateEmail(email);
            ValidateFullName(fullName);

            string? passwordError = PasswordHasher.ValidateNewPassword(password);
            if (passwordError != null)
                throw new InvalidOperationException(passwordError);

            await using SkiCenterDbContext db = CreateContext();

            bool taken = await db.Users.AnyAsync(u => u.Username == username);
            if (taken)
                throw new InvalidOperationException($"Användarnamnet \"{username}\" används redan.");

            var user = new User
            {
                Username = username,
                FullName = fullName,
                Email = email,
                Role = role,
                PasswordHash = PasswordHasher.Hash(password),
                IsActive = true,
                CreatedAt = DateTime.Now
            };

            db.Users.Add(user);
            await db.SaveChangesAsync();

            // Loggen behöver det nya UserId, därför en andra SaveChanges.
            AdminAuditLogger.Add(db, "Create", "User", user.UserId,
                $"Användarkonto {user.Username} skapades med rollen {RoleDisplayName(role)}.");
            await db.SaveChangesAsync();

            return user.UserId;
        }

        public async Task UpdateUserAsync(
            int userId,
            string fullName,
            string email,
            UserRole role)
        {
            fullName = (fullName ?? "").Trim();
            email = (email ?? "").Trim();
            ValidateEmail(email);
            ValidateFullName(fullName);

            await using SkiCenterDbContext db = CreateContext();

            User user = await db.Users.FirstOrDefaultAsync(u => u.UserId == userId)
                ?? throw new InvalidOperationException("Användaren hittades inte. Den kan ha ändrats av någon annan.");

            if (user.Role == UserRole.Administrator && role != UserRole.Administrator && user.IsActive)
                await EnsureAnotherActiveAdministratorAsync(db, userId,
                    "Det måste finnas minst en aktiv administratör. Skapa eller aktivera en annan administratör först.");

            if (user.UserId == CurrentUserService.UserId && role != user.Role)
                throw new InvalidOperationException("Du kan inte ändra rollen på ditt eget konto medan du är inloggad.");

            var changes = new List<string>();
            if (user.FullName != fullName) changes.Add($"namn \"{user.FullName}\" → \"{fullName}\"");
            if (user.Email != email) changes.Add($"e-post \"{user.Email}\" → \"{email}\"");
            if (user.Role != role) changes.Add($"roll {RoleDisplayName(user.Role)} → {RoleDisplayName(role)}");

            if (changes.Count == 0)
                return;

            user.FullName = fullName;
            user.Email = email;
            user.Role = role;
            user.UpdatedAt = DateTime.Now;

            AdminAuditLogger.Add(db, "Update", "User", user.UserId,
                $"Användarkonto {user.Username} ändrades: {string.Join(", ", changes)}.");

            await db.SaveChangesAsync();
        }

        public async Task SetActiveAsync(int userId, bool active)
        {
            await using SkiCenterDbContext db = CreateContext();

            User user = await db.Users.FirstOrDefaultAsync(u => u.UserId == userId)
                ?? throw new InvalidOperationException("Användaren hittades inte.");

            if (user.IsActive == active)
                return;

            if (!active)
            {
                if (user.UserId == CurrentUserService.UserId)
                    throw new InvalidOperationException("Du kan inte inaktivera ditt eget konto medan du är inloggad.");

                if (user.Role == UserRole.Administrator)
                    await EnsureAnotherActiveAdministratorAsync(db, userId,
                        "Det sista aktiva administratörskontot kan inte inaktiveras.");
            }

            user.IsActive = active;
            user.UpdatedAt = DateTime.Now;

            AdminAuditLogger.Add(db, active ? "Activate" : "Deactivate", "User", user.UserId,
                $"Användarkonto {user.Username} {(active ? "aktiverades" : "inaktiverades")}.");

            await db.SaveChangesAsync();
        }

        public async Task ResetPasswordAsync(int userId, string newPassword)
        {
            string? passwordError = PasswordHasher.ValidateNewPassword(newPassword);
            if (passwordError != null)
                throw new InvalidOperationException(passwordError);

            await using SkiCenterDbContext db = CreateContext();

            User user = await db.Users.FirstOrDefaultAsync(u => u.UserId == userId)
                ?? throw new InvalidOperationException("Användaren hittades inte.");

            user.PasswordHash = PasswordHasher.Hash(newPassword);
            user.UpdatedAt = DateTime.Now;

            // Lösenordet loggas aldrig, bara att det byttes.
            AdminAuditLogger.Add(db, "Update", "User", user.UserId,
                $"Lösenordet för {user.Username} återställdes av administratör.");

            await db.SaveChangesAsync();
        }

        // =========================================================
        // VALIDERING
        // =========================================================

        private static void ValidateUsername(string username)
        {
            if (!UsernamePattern.IsMatch(username))
                throw new InvalidOperationException(
                    "Användarnamnet ska vara 3–50 tecken och får bara innehålla " +
                    "bokstäver a–z, siffror, punkt, bindestreck och understreck.");
        }

        private static void ValidateFullName(string fullName)
        {
            if (fullName.Length > 150)
                throw new InvalidOperationException("Namnet får vara högst 150 tecken.");
        }

        private static void ValidateEmail(string email)
        {
            if (email.Length == 0)
                return;
            if (email.Length > 200 || !email.Contains('@') || email.StartsWith('@') || email.EndsWith('@') || email.Contains(' '))
                throw new InvalidOperationException("E-postadressen ser inte giltig ut.");
        }

        private static async Task EnsureAnotherActiveAdministratorAsync(
            SkiCenterDbContext db, int exceptUserId, string message)
        {
            bool another = await db.Users.AnyAsync(u =>
                u.UserId != exceptUserId &&
                u.IsActive &&
                u.Role == UserRole.Administrator);

            if (!another)
                throw new InvalidOperationException(message);
        }

        private static SkiCenterDbContext CreateContext()
            => new SkiCenterDbContextFactory().CreateDbContext(Array.Empty<string>());
    }
}