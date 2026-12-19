using System.Data;
using Microsoft.Data.SqlClient;
using ClothingInventory.Models;
using ClothingInventory.Services;
namespace ClothingInventory.Data
{
    public enum RestockOutcome { Done, NotFound, OverLimit }

    public class ProductRepository
    {
        private static readonly object InitLock = new();
        private static bool _ready;

        private static SqlConnection Open()
        {
            var conn = new SqlConnection(DbSettings.ConnectionString);
            conn.Open();
            return conn;
        }

        public void Initialize()
        {
            lock (InitLock)
            {
                if (_ready) return;

                CreateDatabaseIfMissing();

                using var conn = Open();

                Run(conn, @"
                    IF OBJECT_ID('dbo.Products', 'U') IS NULL
                    CREATE TABLE dbo.Products (
                        Id INT IDENTITY(1,1) PRIMARY KEY,
                        Name NVARCHAR(MAX) NOT NULL,
                        Category NVARCHAR(50) NOT NULL DEFAULT '',
                        Size NVARCHAR(20) NOT NULL DEFAULT '',
                        Color NVARCHAR(30) NOT NULL DEFAULT '',
                        Location NVARCHAR(50) NOT NULL DEFAULT '',
                        Price DECIMAL(10,2) NOT NULL CHECK (Price >= 0),
                        Quantity INT NOT NULL DEFAULT 0 CHECK (Quantity >= 0),
                        ImagePath NVARCHAR(100) NOT NULL DEFAULT '',
                        IsActive BIT NOT NULL DEFAULT 1
                    );");

                Run(conn, @"
                    IF OBJECT_ID('dbo.Sales', 'U') IS NULL
                    CREATE TABLE dbo.Sales (
                        Id INT IDENTITY(1,1) PRIMARY KEY,
                        ProductId INT NOT NULL REFERENCES dbo.Products(Id),
                        Quantity INT NOT NULL,
                        UnitPrice DECIMAL(10,2) NOT NULL,
                        SoldAt DATETIME2(0) NOT NULL

                    );"); Run(conn, @"
                        IF OBJECT_ID('dbo.Users', 'U') IS NULL
                        CREATE TABLE dbo.Users (
                        Id INT IDENTITY(1,1) PRIMARY KEY,
                        Username NVARCHAR(50) NOT NULL UNIQUE,
                        PasswordHash NVARCHAR(200) NOT NULL,
                        Role NVARCHAR(20) NOT NULL CHECK (Role IN ('Staff','Customer')),
                        IsActive BIT NOT NULL DEFAULT 1
                       );");

                Run(conn, @"
                      IF COL_LENGTH('dbo.Users', 'LastLogin') IS NULL
                      ALTER TABLE dbo.Users ADD LastLogin DATETIME2 NULL;");
                Run(conn, @"
                      IF COL_LENGTH('dbo.Sales', 'UserId') IS NULL
                      ALTER TABLE dbo.Sales ADD UserId INT NULL;");

                SeedUser(conn, "staff", "staff123", "Staff");
                SeedUser(conn, "customer", "customer123", "Customer");

               
                bool oldFile = File.Exists(Path.Combine(AppContext.BaseDirectory, "clothing.db"));
                if (!oldFile)
                {
                    Run(conn, @"
                        IF NOT EXISTS (SELECT 1 FROM dbo.Products)
         

                        INSERT INTO dbo.Products (Name, Category, Size, Color, Location, Price, Quantity) VALUES
                        ('Classic T-Shirt', 'Tops', 'M', 'White', 'Aisle 1', 19.99, 25),
                        ('Classic T-Shirt', 'Tops', 'L', 'Black', 'Aisle 1', 19.99, 15),
                        ('Slim Fit Jeans', 'Bottoms', '32', 'Blue', 'Aisle 2', 59.99, 10),
                        ('Hoodie', 'Outerwear', 'L', 'Grey', 'Aisle 3', 44.50, 8);");
                }

                _ready = true;
            }
        }

        private static void CreateDatabaseIfMissing()
        {
            var builder = new SqlConnectionStringBuilder(DbSettings.ConnectionString);
            string name = builder.InitialCatalog;
            if (string.IsNullOrWhiteSpace(name))
                throw new InvalidOperationException("The connection string needs a Database name.");

            builder.InitialCatalog = "master";

            try
            {
                using var conn = new SqlConnection(builder.ConnectionString);
                conn.Open();

                using var cmd = conn.CreateCommand();
                cmd.CommandText =
                    "IF DB_ID(@n) IS NULL EXEC('CREATE DATABASE [' + REPLACE(@n, ']', ']]') + ']');";
                cmd.Parameters.AddWithValue("@n", name);
                cmd.ExecuteNonQuery();
            }
            catch (SqlException)
            {
                
                using var probe = new SqlConnection(DbSettings.ConnectionString);
                probe.Open();
            }
        }

        private static void Run(SqlConnection conn, string sql)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            cmd.ExecuteNonQuery();
        }

        
        private static string Str(SqlDataReader r, string column)
        {
            int i = r.GetOrdinal(column);
            return r.IsDBNull(i) ? "" : r.GetString(i);
        }

        private static Product ReadProduct(SqlDataReader r) => new Product
        {
            Id = r.GetInt32(r.GetOrdinal("Id")),
            Name = Str(r, "Name"),
            Category = Str(r, "Category"),
            Size = Str(r, "Size"),
            Color = Str(r, "Color"),
            Location = Str(r, "Location"),
            Price = r.GetDecimal(r.GetOrdinal("Price")),
            Quantity = r.GetInt32(r.GetOrdinal("Quantity")),
            ImagePath = Str(r, "ImagePath"),
            IsActive = r.GetBoolean(r.GetOrdinal("IsActive"))
        };

        public List<Product> SearchByName(string name, bool includeDelisted = false)
        {
            var results = new List<Product>();

            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT * FROM dbo.Products
                        WHERE Name LIKE @contains ESCAPE '\' AND (@all = 1 OR IsActive = 1)
                        ORDER BY CASE WHEN Name LIKE @starts ESCAPE '\' THEN 0 ELSE 1 END,
                                 Name, Size;";

            string safe = name.Replace(@"\", @"\\").Replace("%", @"\%")
                              .Replace("_", @"\_").Replace("[", @"\[");
            cmd.Parameters.AddWithValue("@contains", "%" + safe + "%");
            cmd.Parameters.AddWithValue("@starts", safe + "%");
            cmd.Parameters.AddWithValue("@all", includeDelisted ? 1 : 0);

            using var reader = cmd.ExecuteReader();
            while (reader.Read()) results.Add(ReadProduct(reader));
            return results;
        }

        public List<Product> GetAll(bool includeDelisted = false)
        {
            var results = new List<Product>();

            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT * FROM dbo.Products WHERE (@all = 1 OR IsActive = 1) ORDER BY Name, Size;";
            cmd.Parameters.AddWithValue("@all", includeDelisted ? 1 : 0);

            using var reader = cmd.ExecuteReader();
            while (reader.Read()) results.Add(ReadProduct(reader));
            return results;
        }

        
        public List<Product> GetLowStock(int level)
        {
            var results = new List<Product>();

            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT * FROM dbo.Products WHERE Quantity <= @level AND IsActive = 1 ORDER BY Quantity, Name;";
            cmd.Parameters.AddWithValue("@level", level);

            using var reader = cmd.ExecuteReader();
            while (reader.Read()) results.Add(ReadProduct(reader));
            return results;
        }

       
        public bool Exists(string name, string size, string color, int? excludeId = null)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT COUNT(*) FROM dbo.Products
                                WHERE Name  = @name  COLLATE SQL_Latin1_General_CP1_CI_AS
                                  AND Size  = @size  COLLATE SQL_Latin1_General_CP1_CI_AS
                                  AND Color = @color COLLATE SQL_Latin1_General_CP1_CI_AS
                                  AND (@id IS NULL OR Id <> @id);";
            cmd.Parameters.AddWithValue("@name", name);
            cmd.Parameters.AddWithValue("@size", size);
            cmd.Parameters.AddWithValue("@color", color);
            cmd.Parameters.Add("@id", SqlDbType.Int).Value =
                excludeId.HasValue ? (object)excludeId.Value : DBNull.Value;

            return (int)cmd.ExecuteScalar()! > 0;
        }

        private static void AddFields(SqlCommand cmd, Product p)
        {
            cmd.Parameters.Add("@name", SqlDbType.NVarChar, 100).Value = p.Name;
            cmd.Parameters.Add("@cat", SqlDbType.NVarChar, 50).Value = p.Category;
            cmd.Parameters.Add("@size", SqlDbType.NVarChar, 20).Value = p.Size;
            cmd.Parameters.Add("@color", SqlDbType.NVarChar, 30).Value = p.Color;
            cmd.Parameters.Add("@loc", SqlDbType.NVarChar, 50).Value = p.Location;

            var price = cmd.Parameters.Add("@price", SqlDbType.Decimal);
            price.Precision = 10;
            price.Scale = 2;
            price.Value = p.Price;

            cmd.Parameters.Add("@qty", SqlDbType.Int).Value = p.Quantity;
            cmd.Parameters.Add("@img", SqlDbType.NVarChar, 100).Value = p.ImagePath ?? "";
        }

        public int AddProduct(Product p)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"INSERT INTO dbo.Products (Name, Category, Size, Color, Location, Price, Quantity, ImagePath)
                                OUTPUT INSERTED.Id
                                VALUES (@name, @cat, @size, @color, @loc, @price, @qty, @img);";
            AddFields(cmd, p);
            p.Id = (int)cmd.ExecuteScalar()!;
            return p.Id;
        }

        public bool UpdateProduct(Product p)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"UPDATE dbo.Products
                                SET Name=@name, Category=@cat, Size=@size, Color=@color,
                                    Location=@loc, Price=@price, Quantity=@qty, ImagePath=@img
                                WHERE Id=@id;";
            AddFields(cmd, p);
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = p.Id;
            return cmd.ExecuteNonQuery() > 0;
        }

        public RestockOutcome Restock(int productId, int amount, int maxStock)
        {
            using var conn = Open();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"UPDATE dbo.Products SET Quantity = Quantity + @amt
                                    WHERE Id = @id AND Quantity + @amt <= @max;";
                cmd.Parameters.Add("@amt", SqlDbType.Int).Value = amount;
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = productId;
                cmd.Parameters.Add("@max", SqlDbType.Int).Value = maxStock;
                if (cmd.ExecuteNonQuery() > 0) return RestockOutcome.Done;
            }

            using var check = conn.CreateCommand();
            check.CommandText = "SELECT COUNT(*) FROM dbo.Products WHERE Id = @id;";
            check.Parameters.Add("@id", SqlDbType.Int).Value = productId;
            return (int)check.ExecuteScalar()! > 0 ? RestockOutcome.OverLimit : RestockOutcome.NotFound;
        }

        public bool SetActive(int productId, bool active)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE dbo.Products SET IsActive = @a WHERE Id = @id;";
            cmd.Parameters.Add("@a", SqlDbType.Bit).Value = active;
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = productId;
            return cmd.ExecuteNonQuery() > 0;
        }

        public bool HasSales(int productId)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM dbo.Sales WHERE ProductId = @id;";
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = productId;
            return (int)cmd.ExecuteScalar()! > 0;
        }

        public bool Delete(int productId)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"DELETE FROM dbo.Products
                                WHERE Id = @id
                                  AND NOT EXISTS (SELECT 1 FROM dbo.Sales WHERE ProductId = @id);";
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = productId;
            return cmd.ExecuteNonQuery() > 0;
        }

        public bool RecordSale(int productId, int quantity, int? userId = null)
        {
            using var conn = Open();
            using var tx = conn.BeginTransaction();

            using (var update = conn.CreateCommand())
            {
                update.Transaction = tx;
                update.CommandText = @"UPDATE dbo.Products
                               SET Quantity = Quantity - @q
                               WHERE Id = @id AND IsActive = 1 AND Quantity >= @q;";
                update.Parameters.Add("@q", SqlDbType.Int).Value = quantity;
                update.Parameters.Add("@id", SqlDbType.Int).Value = productId;

                if (update.ExecuteNonQuery() == 0)
                {
                    tx.Rollback();
                    return false;
                }
            }

            using (var insert = conn.CreateCommand())
            {
                insert.Transaction = tx;
                insert.CommandText = @"INSERT INTO dbo.Sales (ProductId, Quantity, UnitPrice, SoldAt, UserId)
                               SELECT Id, @q, Price, SYSDATETIME(), @uid FROM dbo.Products WHERE Id = @id;";
                insert.Parameters.Add("@q", SqlDbType.Int).Value = quantity;
                insert.Parameters.Add("@id", SqlDbType.Int).Value = productId;
                insert.Parameters.Add("@uid", SqlDbType.Int).Value =
                    userId.HasValue ? (object)userId.Value : DBNull.Value;
                insert.ExecuteNonQuery();
            }

            tx.Commit();
            return true;
        }

        public List<SaleRecord> GetSales(DateTime? day)
        {
            var results = new List<SaleRecord>();

            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT s.Id, s.SoldAt, p.Name, p.Size, p.Color,
                       s.Quantity, s.UnitPrice, s.Quantity * s.UnitPrice AS Total
                FROM dbo.Sales s
                JOIN dbo.Products p ON p.Id = s.ProductId
                WHERE @day IS NULL OR CAST(s.SoldAt AS date) = @day
                ORDER BY s.SoldAt DESC, s.Id DESC;";
            cmd.Parameters.Add("@day", SqlDbType.Date).Value =
                day.HasValue ? (object)day.Value.Date : DBNull.Value;

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                results.Add(new SaleRecord
                {
                    SaleId = reader.GetInt32(reader.GetOrdinal("Id")),
                    SoldAt = reader.GetDateTime(reader.GetOrdinal("SoldAt")).ToString("yyyy-MM-dd HH:mm:ss"),
                    Item = Str(reader, "Name"),
                    Size = Str(reader, "Size"),
                    Color = Str(reader, "Color"),
                    Quantity = reader.GetInt32(reader.GetOrdinal("Quantity")),
                    UnitPrice = reader.GetDecimal(reader.GetOrdinal("UnitPrice")),
                    Total = reader.GetDecimal(reader.GetOrdinal("Total"))
                });
            }

            return results;
        }
        
        private static void SeedUser(SqlConnection conn, string username, string password, string role)
        {
            using (var check = new SqlCommand("SELECT COUNT(*) FROM dbo.Users WHERE Username = @u", conn))
            {
                check.Parameters.AddWithValue("@u", username);
                if ((int)check.ExecuteScalar()! > 0) return;
            }

            using var cmd = new SqlCommand(
            "INSERT INTO dbo.Users (Username, PasswordHash, Role) VALUES (@u, @h, @r);", conn);
            cmd.Parameters.AddWithValue("@u", username);
            cmd.Parameters.AddWithValue("@h", AuthService.HashPassword(password));
            cmd.Parameters.AddWithValue("@r", role);
            cmd.ExecuteNonQuery();
        }

     
        }
    }
