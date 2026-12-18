using System.Security.Cryptography;
using ClothingInventory.Data;
namespace ClothingInventory.Services

{
    public static class Session
    {
        public static UserRecord? CurrentUser { get; set; }
    }

    public static class Roles
    {
        public const string Staff = "Staff";
        public const string Customer = "Customer";

        public static bool IsValid(string role) => role is Staff or Customer;
    }

    public class AuthService
    {
        private const int Iterations = 600_000;

        private static readonly Lazy<string> DummyHash = new(() => HashPassword(Guid.NewGuid().ToString()));

        private static readonly HashSet<string> CommonPasswords = new()
        {
            "password", "password1", "password123", "12345678", "123456789", "1234567890",
            "qwerty123", "qwertyuiop", "iloveyou", "letmein1", "admin123", "welcome1",
            "abc12345", "passw0rd", "changeme"
        };

        public bool HasUsers() => UserStore.Any();

        public static string Normalize(string username) => username.Trim().ToLowerInvariant();

        public static string? CheckUsername(string username)
        {
            string u = Normalize(username);
            if (u.Length < 3 || u.Length > 50) return "Use 3 to 50 characters";
            if (!u.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-'))
                return "Use letters, digits, . _ or - only";
            return null;
        }

        public static string? CheckPassword(string password, string username)
        {
            if (password.Length < 8) return "Use at least 8 characters";
            if (password.Length > 128) return "Use 128 characters or fewer";
            if (password.Distinct().Count() == 1) return "Don't repeat one character";

            string u = Normalize(username);
            if (u.Length > 0 && password.Contains(u, StringComparison.OrdinalIgnoreCase))
                return "Don't include your username";

            if (CommonPasswords.Contains(password.ToLowerInvariant())) return "That password is too common";
            return null;
        }

        public (bool Success, string Message) CreateUser(string username, string password, string role)
        {
            if (!Roles.IsValid(role)) return (false, "Role must be Staff or Customer");

            string? problem = CheckUsername(username) ?? CheckPassword(password, username);
            if (problem != null) return (false, problem);

            return UserStore.Add(Normalize(username), HashPassword(password), role)
                ? (true, "Account created.")
                : (false, "That username is already taken");
        }

        public (bool Success, string Message) ChangePassword(string username, string currentPassword, string newPassword)
        {
            if (Verify(username, currentPassword) == null) return (false, "Current password is wrong");

            string? problem = CheckPassword(newPassword, username);
            if (problem != null) return (false, problem);
            if (newPassword == currentPassword) return (false, "Choose a different password");

            UserStore.SetPassword(Normalize(username), HashPassword(newPassword));
            return (true, "Password changed.");
        }

        public (bool Success, string Message) ResetPassword(string username, string newPassword)
        {
            string? problem = CheckPassword(newPassword, username);
            if (problem != null) return (false, problem);

            return UserStore.SetPassword(Normalize(username), HashPassword(newPassword))
                ? (true, "Password reset.")
                : (false, "No such user");
        }

        public UserRecord? Verify(string username, string password)
        {
            var user = UserStore.Find(Normalize(username));

            if (user == null || !user.IsActive)
            {
                Matches(password, DummyHash.Value);
                return null;
            }

            if (!Matches(password, user.PasswordHash)) return null;

            if (NeedsUpgrade(user.PasswordHash))
                UserStore.SetPassword(user.Username, HashPassword(password));

            UserStore.SetLastLogin(user.Id, DateTime.UtcNow);
            return user;
        }

        public static string HashPassword(string password)
        {
            byte[] salt = RandomNumberGenerator.GetBytes(16);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
            return $"v1.{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
        }
        private const int LegacyIterations = 100_000;
        private static bool NeedsUpgrade(string stored) =>
            !stored.StartsWith($"v1.{Iterations}.", StringComparison.Ordinal);

        private static bool Matches(string password, string stored)
        {
            string[] parts = stored.Split('.');
            string saltText, hashText;
            int iterations;

            if (parts.Length == 4 && parts[0] == "v1" && int.TryParse(parts[1], out iterations))
            {
                saltText = parts[2];
                hashText = parts[3];
            }
            else if (parts.Length == 2)
            {
                saltText = parts[0];
                hashText = parts[1];
                iterations = LegacyIterations;
            }
            else return false;

            try
            {
                byte[] salt = Convert.FromBase64String(saltText);
                byte[] expected = Convert.FromBase64String(hashText);
                byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
                return CryptographicOperations.FixedTimeEquals(actual, expected);
            }
            catch
            {
                return false;
            }
        }
    }
}