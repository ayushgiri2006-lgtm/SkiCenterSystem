using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SkiCenterSystem.Database;
using SkiCenterSystem.Models;

namespace SkiCenterSystem.Services
{
    // Läser användarkonton från tabellen Users.
    // Saknas tabellen (migrationen inte körd) används de fem gamla kontona.
    public class UserRepository
    {
        // Endast reserv tills migrationen är körd. Samma konton som förut.
        private static readonly (int Id, string Username, UserRole Role)[] LegacyAccounts =
        {
            (1, "reception1", UserRole.Reception),
            (2, "skishop1", UserRole.Skidshop),
            (3, "ekonomi1", UserRole.Ekonomi),
            (4, "chef1", UserRole.Chef),
            (5, "admin1", UserRole.Administrator)
        };

        private const string LegacyPassword = "1234";

        public User? FindUser(
            string username,
            string password)
        {
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
                return null;

            string normalized = username.Trim();

            try
            {
                using SkiCenterDbContext db = CreateContext();

                User? user = db.Users
                    .FirstOrDefault(u => u.Username == normalized);

                if (user == null || !user.IsActive)
                    return null;

                if (!PasswordHasher.Verify(password, user.PasswordHash))
                    return null;

                user.LastLoginAt = DateTime.Now;
                db.SaveChanges();

                return user;
            }
            catch (SqlException ex) when (IsMissingUsersTable(ex))
            {
                Debug.WriteLine("[SKICENTER-USERS] Users-tabellen saknas. Kör Update-Database. Använder standardkonton.");

                if (password != LegacyPassword)
                    return null;

                return GetLegacyUsers()
                    .FirstOrDefault(u => u.Username == normalized);
            }
        }

        public List<User> GetUsersByRole(
            UserRole role)
        {
            try
            {
                using SkiCenterDbContext db = CreateContext();

                return db.Users
                    .AsNoTracking()
                    .Where(u => u.Role == role)
                    .OrderBy(u => u.Username)
                    .ToList();
            }
            catch (SqlException ex) when (IsMissingUsersTable(ex))
            {
                return GetLegacyUsers()
                    .Where(u => u.Role == role)
                    .ToList();
            }
        }

        // Aktiva konton till inloggningsrutan. Tom lista om databasen inte kan läsas.
        public List<User> GetActiveUsersForLogin()
        {
            try
            {
                using SkiCenterDbContext db = CreateContext();

                return db.Users
                    .AsNoTracking()
                    .Where(u => u.IsActive)
                    .ToList()
                    .OrderBy(u => u.Role)
                    .ThenBy(u => u.Username)
                    .ToList();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[SKICENTER-USERS] Kunde inte läsa användare för inloggning: " + ex.Message);
                return new List<User>();
            }
        }

        private static SkiCenterDbContext CreateContext()
            => new SkiCenterDbContextFactory().CreateDbContext(Array.Empty<string>());

        // SQL Server-fel 208 = tabellen finns inte.
        private static bool IsMissingUsersTable(SqlException ex)
            => ex.Number == 208 &&
               ex.Message.Contains("Users", StringComparison.OrdinalIgnoreCase);

        private static IEnumerable<User> GetLegacyUsers()
            => LegacyAccounts.Select(a => new User
            {
                UserId = a.Id,
                Username = a.Username,
                Role = a.Role,
                IsActive = true
            });
    }
}