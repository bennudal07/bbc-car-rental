using System;
using System.IO;
using Microsoft.Data.Sqlite;

namespace AracKiralama;

public static class DatabaseService
{
    private static readonly string DbPath = Path.Combine(AppContext.BaseDirectory, "arac_kiralama.db");
    public static string ConnectionString => $"Data Source={DbPath}";

    public static SqliteConnection GetConnection()
    {
        return new SqliteConnection(ConnectionString);
    }

    public static void InitializeDatabase()
    {
        using var conn = GetConnection();
        conn.Open();

        using var pragma = conn.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON;";
        pragma.ExecuteNonQuery();

        // Tabloları oluştur
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Users (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                FullName TEXT NOT NULL,
                Email TEXT NOT NULL UNIQUE,
                PasswordHash TEXT NOT NULL,
                Phone TEXT NOT NULL,
                Role TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS Vehicles (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Plate TEXT NOT NULL UNIQUE,
                Brand TEXT NOT NULL,
                Model TEXT NOT NULL,
                Year INTEGER NOT NULL,
                Category TEXT NOT NULL,
                FuelType TEXT NOT NULL,
                Transmission TEXT NOT NULL,
                Mileage INTEGER NOT NULL,
                DailyPrice REAL NOT NULL,
                ImagePath TEXT NOT NULL DEFAULT '',
                Status TEXT NOT NULL DEFAULT 'Available'
            );

            CREATE TABLE IF NOT EXISTS Rentals (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                UserId INTEGER NOT NULL,
                VehicleId INTEGER NOT NULL,
                StartDate TEXT NOT NULL,
                EndDate TEXT NOT NULL,
                DailyPriceSnapshot REAL NOT NULL,
                TotalPrice REAL NOT NULL,
                Status TEXT NOT NULL DEFAULT 'Beklemede',
                DeliveryMileage INTEGER,
                ReturnMileage INTEGER,
                DeliveryDamageNote TEXT DEFAULT '',
                ReturnDamageNote TEXT DEFAULT '',
                CreatedAt TEXT NOT NULL,
                FOREIGN KEY (UserId) REFERENCES Users(Id),
                FOREIGN KEY (VehicleId) REFERENCES Vehicles(Id)
            );
        """;
        cmd.ExecuteNonQuery();

        SeedData(conn);
    }

    private static void SeedData(SqliteConnection conn)
    {
        // Örnek kullanıcılar yoksa ekle
        using (var checkUsers = conn.CreateCommand())
        {
            checkUsers.CommandText = "SELECT COUNT(*) FROM Users;";
            var count = Convert.ToInt32(checkUsers.ExecuteScalar());
            if (count == 0)
            {
                using var insert = conn.CreateCommand();
                insert.CommandText = """
                    INSERT INTO Users (FullName, Email, PasswordHash, Phone, Role) VALUES
                    ('Sistem Yöneticisi', 'admin@klu.edu.tr', 'Admin123', '05001112233', 'Admin'),
                    ('Kiralama Personeli', 'personel@klu.edu.tr', 'Personel123', '05002223344', 'Staff'),
                    ('Örnek Müşteri', 'musteri@klu.edu.tr', 'Musteri123', '05003334455', 'Customer');
                """;
                insert.ExecuteNonQuery();
            }
        }

        // Örnek araçlar yoksa ekle
        using (var checkVehicles = conn.CreateCommand())
        {
            checkVehicles.CommandText = "SELECT COUNT(*) FROM Vehicles;";
            var count = Convert.ToInt32(checkVehicles.ExecuteScalar());
            if (count == 0)
            {
                using var insert = conn.CreateCommand();
                insert.CommandText = """
                    INSERT INTO Vehicles (Plate, Brand, Model, Year, Category, FuelType, Transmission, Mileage, DailyPrice, ImagePath, Status) VALUES
                    ('39 ABC 101', 'Renault', 'Clio', 2023, 'Hatchback', 'Benzin', 'Otomatik', 18500, 1450, '', 'Available'),
                    ('39 DEF 202', 'Fiat', 'Egea', 2022, 'Sedan', 'Dizel', 'Manuel', 42000, 1200, '', 'Available'),
                    ('34 GHI 303', 'Toyota', 'Corolla', 2024, 'Sedan', 'Hibrit', 'Otomatik', 9200, 2100, '', 'Available'),
                    ('39 JKL 404', 'Peugeot', '3008', 2023, 'SUV', 'Dizel', 'Otomatik', 27400, 2750, '', 'Available'),
                    ('34 MNO 505', 'Tesla', 'Model Y', 2024, 'SUV', 'Elektrik', 'Otomatik', 11000, 3500, '', 'Maintenance');
                """;
                insert.ExecuteNonQuery();
            }
        }
    }
}