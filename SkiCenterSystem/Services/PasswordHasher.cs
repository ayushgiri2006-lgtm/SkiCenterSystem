using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Security.Cryptography;

namespace SkiCenterSystem.Services
{
    // Hashar lösenord med PBKDF2 (inbyggt i .NET, inga extra paket).
    // Format: PBKDF2-SHA256$iterationer$salt$hash
    public static class PasswordHasher
    {
        private const string Prefix = "PBKDF2-SHA256";
        private const int Iterations = 100_000;
        private const int SaltSize = 16;
        private const int HashSize = 32;

        public const int MinimumPasswordLength = 6;

        public static string Hash(string password)
        {
            if (string.IsNullOrEmpty(password))
                throw new ArgumentException("Lösenordet får inte vara tomt.", nameof(password));

            byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
                password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);

            return $"{Prefix}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
        }

        public static bool Verify(string password, string storedHash)
        {
            if (string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(storedHash))
                return false;

            string[] parts = storedHash.Split('$');
            if (parts.Length != 4 || parts[0] != Prefix)
                return false;

            if (!int.TryParse(parts[1], out int iterations) || iterations <= 0)
                return false;

            try
            {
                byte[] salt = Convert.FromBase64String(parts[2]);
                byte[] expected = Convert.FromBase64String(parts[3]);
                byte[] actual = Rfc2898DeriveBytes.Pbkdf2(
                    password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);

                return CryptographicOperations.FixedTimeEquals(actual, expected);
            }
            catch (FormatException)
            {
                return false;
            }
        }

        // Regel för nya lösenord. null = godkänt, annars felmeddelande.
        public static string? ValidateNewPassword(string password)
        {
            if (string.IsNullOrWhiteSpace(password))
                return "Ange ett lösenord.";
            if (password.Length < MinimumPasswordLength)
                return $"Lösenordet måste ha minst {MinimumPasswordLength} tecken.";
            if (password.Trim() != password)
                return "Lösenordet får inte börja eller sluta med mellanslag.";
            return null;
        }
    }
}