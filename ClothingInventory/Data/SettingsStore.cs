using Microsoft.Data.SqlClient;

namespace ClothingInventory.Data
{
    public record UserRecord(
        int Id,
        string Username,
        string PasswordHash,
        string Role,
        bool IsActive,
        DateTime? LastLoginUtc);

    public static class UserStore
    {
        private static SqlConnection Open()
        {
            var conn = new SqlConnection(DbSettings.ConnectionString);
            conn.Open();
            return conn;
        }

        public static bool Any()
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.Users) THEN 1 ELSE 0 END;";
            return (int)cmd.ExecuteScalar()! == 1;
        }

        public static UserRecord? Find(string username)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT Id, Username, PasswordHash, Role, IsActive, LastLogin
                FROM dbo.Users WHERE Username = @u;";
            cmd.Parameters.AddWithValue("@u", username);

            using var r = cmd.ExecuteReader();
            if (!r.Read()) return null;

            return new UserRecord(
                r.GetInt32(0),
                r.GetString(1),
                r.GetString(2),
                r.GetString(3),
                r.GetBoolean(4),
                r.IsDBNull(5) ? null : DateTime.SpecifyKind(r.GetDateTime(5), DateTimeKind.Utc));
        }

        public static bool Add(string username, string passwordHash, string role)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "INSERT INTO dbo.Users (Username, PasswordHash, Role) VALUES (@u, @h, @r);";
            cmd.Parameters.AddWithValue("@u", username);
            cmd.Parameters.AddWithValue("@h", passwordHash);
            cmd.Parameters.AddWithValue("@r", role);

            try
            {
                cmd.ExecuteNonQuery();
                return true;
            }
            catch (SqlException ex) when (ex.Number is 2627 or 2601) 
            {
                return false;
            }
        }

        public static bool SetPassword(string username, string passwordHash)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE dbo.Users SET PasswordHash = @h WHERE Username = @u;";
            cmd.Parameters.AddWithValue("@u", username);
            cmd.Parameters.AddWithValue("@h", passwordHash);
            return cmd.ExecuteNonQuery() == 1;
        }

        public static bool SetActive(string username, bool active)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE dbo.Users SET IsActive = @a WHERE Username = @u;";
            cmd.Parameters.AddWithValue("@u", username);
            cmd.Parameters.AddWithValue("@a", active);
            return cmd.ExecuteNonQuery() == 1;
        }

        public static void SetLastLogin(int id, DateTime utc)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE dbo.Users SET LastLogin = @t WHERE Id = @id;";
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@t", utc);
            cmd.ExecuteNonQuery();
        }
    }
}