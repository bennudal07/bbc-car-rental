using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.Sqlite;
using AracKiralama.Models;

namespace AracKiralama.ViewModels;

public class StatItem
{
    public string Name { get; set; } = string.Empty;
    public int Count { get; set; }
    public decimal Revenue { get; set; }
    public string SummaryText => $"{Count} kiralama • {Revenue:N0} ₺";
}

public class AdminUserRow
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = "Customer";
    public string RoleDisplay => Role switch
    {
        "Admin" => "Yönetici",
        "Staff" => "Personel",
        "Customer" => "Müşteri",
        _ => Role
    };
}

public partial class AdminViewModel : ViewModelBase
{
    private readonly User _currentUser;
    private readonly Action _onLogout;

    public string WelcomeText => $"Yönetici Paneli - {_currentUser.FullName}";

    // ==================== 1. ARAÇ FİLOSU ====================
    [ObservableProperty] private int _totalVehicles;
    [ObservableProperty] private int _availableVehicles;
    [ObservableProperty] private int _maintenanceVehicles;
    [ObservableProperty] private decimal _totalRevenue;

    public ObservableCollection<Vehicle> Vehicles { get; } = new();
    public ObservableCollection<string> Categories { get; } = new() { "Hatchback", "Sedan", "SUV" };
    public ObservableCollection<string> FuelTypes { get; } = new() { "Benzin", "Dizel", "Hibrit", "Elektrik" };
    public ObservableCollection<string> Transmissions { get; } = new() { "Manuel", "Otomatik" };
    public ObservableCollection<string> StatusOptions { get; } = new() { "Müsait", "Bakımda", "Kirada", "Pasif" };

    [ObservableProperty] private Vehicle? _selectedVehicle;
    [ObservableProperty] private string _plate = string.Empty;
    [ObservableProperty] private string _brand = string.Empty;
    [ObservableProperty] private string _model = string.Empty;
    [ObservableProperty] private string _yearInput = "2024";
    [ObservableProperty] private string _selectedCategory = "Sedan";
    [ObservableProperty] private string _selectedFuel = "Benzin";
    [ObservableProperty] private string _selectedTransmission = "Otomatik";
    [ObservableProperty] private string _mileageInput = "0";
    [ObservableProperty] private string _dailyPriceInput = "1500";
    [ObservableProperty] private string _selectedStatus = "Müsait";
    [ObservableProperty] private string _imagePath = string.Empty;
    [ObservableProperty] private string _imageFileName = "Fotoğraf seçilmedi";

    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private bool _isError;

    // ==================== 2. KULLANICI YÖNETİMİ ====================
    public ObservableCollection<AdminUserRow> Users { get; } = new();
    public ObservableCollection<string> RoleOptions { get; } = new() { "Müşteri", "Personel", "Yönetici" };

    [ObservableProperty] private AdminUserRow? _selectedUser;
    [ObservableProperty] private string _newUserFullName = string.Empty;
    [ObservableProperty] private string _newUserEmail = string.Empty;
    [ObservableProperty] private string _newUserPassword = string.Empty;
    [ObservableProperty] private string _selectedNewUserRole = "Personel";
    [ObservableProperty] private string _selectedAssignRole = "Personel";

    [ObservableProperty] private string _userStatusMessage = string.Empty;
    [ObservableProperty] private bool _isUserError;

    // ==================== 3. RAPORLAR VE ANALİZLER ====================
    [ObservableProperty] private int _dailyRentalsCount;
    [ObservableProperty] private decimal _dailyRevenue;
    [ObservableProperty] private int _weeklyRentalsCount;
    [ObservableProperty] private decimal _weeklyRevenue;
    [ObservableProperty] private int _monthlyRentalsCount;
    [ObservableProperty] private decimal _monthlyRevenue;

    public ObservableCollection<StatItem> TopVehicles { get; } = new();
    public ObservableCollection<StatItem> TopCategories { get; } = new();

    public AdminViewModel(User user, Action onLogout)
    {
        _currentUser = user;
        _onLogout = onLogout;
        LoadData();
    }

    partial void OnSelectedVehicleChanged(Vehicle? value)
    {
        if (value == null) return;
        Plate = value.Plate;
        Brand = value.Brand;
        Model = value.Model;
        YearInput = value.Year.ToString();
        SelectedCategory = value.Category;
        SelectedFuel = value.FuelType;
        SelectedTransmission = value.Transmission;
        MileageInput = value.Mileage.ToString();
        DailyPriceInput = value.DailyPrice.ToString("0");
        SelectedStatus = ToDisplayStatus(value.Status);
        ImagePath = value.ImagePath ?? string.Empty;
        ImageFileName = string.IsNullOrWhiteSpace(ImagePath) ? "Fotoğraf seçilmedi" : Path.GetFileName(ImagePath);
    }

    partial void OnSelectedUserChanged(AdminUserRow? value)
    {
        if (value == null) return;
        SelectedAssignRole = value.RoleDisplay;
    }

    [RelayCommand]
    private void LoadData()
    {
        LoadVehiclesAndSummary();
        LoadUsers();
        LoadReports();
    }

    private void LoadVehiclesAndSummary()
    {
        Vehicles.Clear();
        using var conn = DatabaseService.GetConnection();
        conn.Open();

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT Id, Plate, Brand, Model, Year, Category, FuelType, Transmission, Mileage, DailyPrice, ImagePath, Status
                FROM Vehicles
                ORDER BY Id DESC;
            """;

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                Vehicles.Add(new Vehicle
                {
                    Id = reader.GetInt32(0),
                    Plate = reader.GetString(1),
                    Brand = reader.GetString(2),
                    Model = reader.GetString(3),
                    Year = reader.GetInt32(4),
                    Category = reader.GetString(5),
                    FuelType = reader.GetString(6),
                    Transmission = reader.GetString(7),
                    Mileage = reader.GetInt32(8),
                    DailyPrice = reader.GetDecimal(9),
                    ImagePath = reader.GetString(10),
                    Status = reader.GetString(11)
                });
            }
        }

        TotalVehicles = Vehicles.Count;
        AvailableVehicles = Vehicles.Count(v => v.Status == "Available");
        MaintenanceVehicles = Vehicles.Count(v => v.Status == "Maintenance");

        using (var revCmd = conn.CreateCommand())
        {
            revCmd.CommandText = "SELECT COALESCE(SUM(TotalPrice), 0) FROM Rentals WHERE Status IN ('Onaylandı', 'Kiralandı', 'İade Edildi');";
            var res = revCmd.ExecuteScalar();
            TotalRevenue = res != null ? Convert.ToDecimal(res) : 0;
        }
    }

    [RelayCommand]
    private void LoadUsers()
    {
        Users.Clear();
        using var conn = DatabaseService.GetConnection();
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, FullName, Email, Role FROM Users ORDER BY Role, FullName;";

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            Users.Add(new AdminUserRow
            {
                Id = reader.GetInt32(0),
                FullName = reader.GetString(1),
                Email = reader.GetString(2),
                Role = reader.GetString(3)
            });
        }
    }

    [RelayCommand]
    private void LoadReports()
    {
        TopVehicles.Clear();
        TopCategories.Clear();

        using var conn = DatabaseService.GetConnection();
        conn.Open();

        // Günlük / Haftalık / Aylık istatistikler
        var today = DateTime.Today;
        var weekStart = today.AddDays(-6);
        var monthStart = today.AddDays(-29);

        DailyRentalsCount = 0; DailyRevenue = 0;
        WeeklyRentalsCount = 0; WeeklyRevenue = 0;
        MonthlyRentalsCount = 0; MonthlyRevenue = 0;

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT CreatedAt, TotalPrice
                FROM Rentals
                WHERE Status IN ('Onaylandı', 'Kiralandı', 'İade Edildi');
            """;

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var created = DateTime.Parse(reader.GetString(0)).Date;
                var total = reader.GetDecimal(1);

                if (created == today)
                {
                    DailyRentalsCount++;
                    DailyRevenue += total;
                }
                if (created >= weekStart)
                {
                    WeeklyRentalsCount++;
                    WeeklyRevenue += total;
                }
                if (created >= monthStart)
                {
                    MonthlyRentalsCount++;
                    MonthlyRevenue += total;
                }
            }
        }

        // En çok kiralanan araçlar
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT v.Brand || ' ' || v.Model || ' (' || v.Plate || ')' AS Name,
                       COUNT(r.Id) AS Cnt,
                       COALESCE(SUM(r.TotalPrice), 0) AS Rev
                FROM Rentals r
                JOIN Vehicles v ON v.Id = r.VehicleId
                WHERE r.Status IN ('Onaylandı', 'Kiralandı', 'İade Edildi')
                GROUP BY v.Id
                ORDER BY Cnt DESC, Rev DESC
                LIMIT 10;
            """;

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                TopVehicles.Add(new StatItem
                {
                    Name = reader.GetString(0),
                    Count = reader.GetInt32(1),
                    Revenue = reader.GetDecimal(2)
                });
            }
        }

        // En çok kiralanan kategoriler
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT v.Category,
                       COUNT(r.Id) AS Cnt,
                       COALESCE(SUM(r.TotalPrice), 0) AS Rev
                FROM Rentals r
                JOIN Vehicles v ON v.Id = r.VehicleId
                WHERE r.Status IN ('Onaylandı', 'Kiralandı', 'İade Edildi')
                GROUP BY v.Category
                ORDER BY Cnt DESC, Rev DESC;
            """;

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                TopCategories.Add(new StatItem
                {
                    Name = reader.GetString(0),
                    Count = reader.GetInt32(1),
                    Revenue = reader.GetDecimal(2)
                });
            }
        }
    }

    // ==================== KULLANICI İŞLEMLERİ ====================
    [RelayCommand]
    private void AddUser()
    {
        if (string.IsNullOrWhiteSpace(NewUserFullName) ||
            string.IsNullOrWhiteSpace(NewUserEmail) ||
            string.IsNullOrWhiteSpace(NewUserPassword))
        {
            ShowUserError("Ad Soyad, E-posta ve Şifre alanları boş bırakılamaz.");
            return;
        }

        try
        {
            using var conn = DatabaseService.GetConnection();
            conn.Open();

            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO Users (FullName, Email, Password, Role)
                VALUES ($name,$email, $pass,$role);
            """;
            cmd.Parameters.AddWithValue("$name", NewUserFullName.Trim());
            cmd.Parameters.AddWithValue("$email", NewUserEmail.Trim().ToLower());
            cmd.Parameters.AddWithValue("$pass", NewUserPassword.Trim());
            cmd.Parameters.AddWithValue("$role", ToDbRole(SelectedNewUserRole));
            cmd.ExecuteNonQuery();

            ShowUserSuccess($"{NewUserFullName.Trim()} ({SelectedNewUserRole}) eklendi.");
            NewUserFullName = string.Empty;
            NewUserEmail = string.Empty;
            NewUserPassword = string.Empty;
            LoadUsers();
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            ShowUserError("Bu e-posta adresi zaten kayıtlı.");
        }
    }

    [RelayCommand]
    private void AssignRole()
    {
        if (SelectedUser == null)
        {
            ShowUserError("Rol atamak için listeden bir kullanıcı seçiniz.");
            return;
        }
        if (SelectedUser.Id == _currentUser.Id && ToDbRole(SelectedAssignRole) != "Admin")
        {
            ShowUserError("Kendi yönetici yetkinizi düşüremezsiniz.");
            return;
        }

        using var conn = DatabaseService.GetConnection();
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Users SET Role = $role WHERE Id =$id;";
        cmd.Parameters.AddWithValue("$role", ToDbRole(SelectedAssignRole));
        cmd.Parameters.AddWithValue("$id", SelectedUser.Id);
        cmd.ExecuteNonQuery();

        ShowUserSuccess($"{SelectedUser.FullName} rolü '{SelectedAssignRole}' olarak güncellendi.");
        LoadUsers();
    }

    [RelayCommand]
    private void DeleteUser()
    {
        if (SelectedUser == null)
        {
            ShowUserError("Silmek için listeden bir kullanıcı seçiniz.");
            return;
        }
        if (SelectedUser.Id == _currentUser.Id)
        {
            ShowUserError("Aktif oturum açtığınız kendi hesabınızı silemezsiniz.");
            return;
        }

        try
        {
            using var conn = DatabaseService.GetConnection();
            conn.Open();

            using var pragma = conn.CreateCommand();
            pragma.CommandText = "PRAGMA foreign_keys = ON;";
            pragma.ExecuteNonQuery();

            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM Users WHERE Id = $id;";
            cmd.Parameters.AddWithValue("$id", SelectedUser.Id);
            cmd.ExecuteNonQuery();

            ShowUserSuccess($"{SelectedUser.FullName} kaldırıldı.");
            LoadUsers();
        }
        catch (SqliteException)
        {
            ShowUserError("Bu kullanıcının geçmiş kiralama kaydı olduğu için silinemez.");
        }
    }

    // ==================== ARAÇ İŞLEMLERİ ====================
    [RelayCommand]
    private async Task SelectImage()
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop ||
            desktop.MainWindow == null)
            return;

        var files = await desktop.MainWindow.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Araç Fotoğrafı Seç",
            AllowMultiple = false,
            FileTypeFilter = new[] { FilePickerFileTypes.ImageAll }
        });

        if (files.Count == 0) return;

        var sourcePath = files[0].Path.LocalPath;
        var imagesDir = Path.Combine(AppContext.BaseDirectory, "Images");
        Directory.CreateDirectory(imagesDir);

        var destFileName = $"{Guid.NewGuid():N}{Path.GetExtension(sourcePath)}";
        var destPath = Path.Combine(imagesDir, destFileName);
        File.Copy(sourcePath, destPath, true);

        ImagePath = destPath;
        ImageFileName = Path.GetFileName(sourcePath);
    }

    [RelayCommand]
    private void AddVehicle()
    {
        if (!ValidateForm(out var year, out var km, out var price)) return;

        try
        {
            using var conn = DatabaseService.GetConnection();
            conn.Open();

            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO Vehicles (Plate, Brand, Model, Year, Category, FuelType, Transmission, Mileage, DailyPrice, ImagePath, Status)
                VALUES ($plate, $brand,$model, $year,$cat, $fuel,$trans, $km,$price, $imagePath,$status);
            """;
            cmd.Parameters.AddWithValue("$plate", Plate.Trim().ToUpper());
            cmd.Parameters.AddWithValue("$brand", Brand.Trim());
            cmd.Parameters.AddWithValue("$model", Model.Trim());
            cmd.Parameters.AddWithValue("$year", year);
            cmd.Parameters.AddWithValue("$cat", SelectedCategory);
            cmd.Parameters.AddWithValue("$fuel", SelectedFuel);
            cmd.Parameters.AddWithValue("$trans", SelectedTransmission);
            cmd.Parameters.AddWithValue("$km", km);
            cmd.Parameters.AddWithValue("$price", price);
            cmd.Parameters.AddWithValue("$imagePath", ImagePath ?? string.Empty);
            cmd.Parameters.AddWithValue("$status", ToDbStatus(SelectedStatus));
            cmd.ExecuteNonQuery();

            ShowSuccess("Yeni araç başarıyla eklendi.");
            ClearForm();
            LoadVehiclesAndSummary();
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            ShowError("Bu plaka ile kayıtlı başka bir araç zaten mevcut.");
        }
    }

    [RelayCommand]
    private void UpdateVehicle()
    {
        if (SelectedVehicle == null)
        {
            ShowError("Güncellemek için soldan bir araç seçiniz.");
            return;
        }
        if (!ValidateForm(out var year, out var km, out var price)) return;

        try
        {
            using var conn = DatabaseService.GetConnection();
            conn.Open();

            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                UPDATE Vehicles
                SET Plate = $plate, Brand =$brand, Model = $model, Year =$year,
                    Category = $cat, FuelType = $fuel, Transmission =$trans,
                    Mileage = $km, DailyPrice =$price, ImagePath = $imagePath, Status =$status
                WHERE Id = $id;
            """;
            cmd.Parameters.AddWithValue("$id", SelectedVehicle.Id);
            cmd.Parameters.AddWithValue("$plate", Plate.Trim().ToUpper());
            cmd.Parameters.AddWithValue("$brand", Brand.Trim());
            cmd.Parameters.AddWithValue("$model", Model.Trim());
            cmd.Parameters.AddWithValue("$year", year);
            cmd.Parameters.AddWithValue("$cat", SelectedCategory);
            cmd.Parameters.AddWithValue("$fuel", SelectedFuel);
            cmd.Parameters.AddWithValue("$trans", SelectedTransmission);
            cmd.Parameters.AddWithValue("$km", km);
            cmd.Parameters.AddWithValue("$price", price);
            cmd.Parameters.AddWithValue("$imagePath", ImagePath ?? string.Empty);
            cmd.Parameters.AddWithValue("$status", ToDbStatus(SelectedStatus));
            cmd.ExecuteNonQuery();

            ShowSuccess("Araç bilgileri güncellendi.");
            LoadVehiclesAndSummary();
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            ShowError("Bu plaka başka bir araca ait.");
        }
    }

    [RelayCommand]
    private void DeleteVehicle()
    {
        if (SelectedVehicle == null)
        {
            ShowError("Silmek için soldan bir araç seçiniz.");
            return;
        }

        try
        {
            using var conn = DatabaseService.GetConnection();
            conn.Open();

            using var pragma = conn.CreateCommand();
            pragma.CommandText = "PRAGMA foreign_keys = ON;";
            pragma.ExecuteNonQuery();

            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM Vehicles WHERE Id = $id;";
            cmd.Parameters.AddWithValue("$id", SelectedVehicle.Id);
            cmd.ExecuteNonQuery();

            ShowSuccess("Araç silindi.");
            ClearForm();
            LoadVehiclesAndSummary();
        }
        catch (SqliteException)
        {
            ShowError("Bu araca ait kiralama kaydı olduğu için silinemez. Bunun yerine durumunu 'Pasif' yapabilirsiniz.");
        }
    }

    [RelayCommand]
    private void ClearForm()
    {
        SelectedVehicle = null;
        Plate = string.Empty;
        Brand = string.Empty;
        Model = string.Empty;
        YearInput = "2024";
        MileageInput = "0";
        DailyPriceInput = "1500";
        SelectedCategory = "Sedan";
        SelectedFuel = "Benzin";
        SelectedTransmission = "Otomatik";
        SelectedStatus = "Müsait";
        ImagePath = string.Empty;
        ImageFileName = "Fotoğraf seçilmedi";
    }

    private bool ValidateForm(out int year, out int km, out decimal price)
    {
        year = 0; km = 0; price = 0;
        if (string.IsNullOrWhiteSpace(Plate) || string.IsNullOrWhiteSpace(Brand) || string.IsNullOrWhiteSpace(Model))
        {
            ShowError("Plaka, Marka ve Model alanları boş bırakılamaz.");
            return false;
        }
        if (!int.TryParse(YearInput, out year) || year < 1990 || year > DateTime.Now.Year + 1)
        {
            ShowError("Geçerli bir model yılı giriniz.");
            return false;
        }
        if (!int.TryParse(MileageInput, out km) || km < 0)
        {
            ShowError("Geçerli bir kilometre giriniz.");
            return false;
        }
        if (!decimal.TryParse(DailyPriceInput, out price) || price <= 0)
        {
            ShowError("Günlük ücret 0'dan büyük olmalıdır.");
            return false;
        }
        return true;
    }

    private static string ToDisplayStatus(string dbStatus) => dbStatus switch
    {
        "Available" => "Müsait",
        "Maintenance" => "Bakımda",
        "Rented" => "Kirada",
        "Inactive" => "Pasif",
        _ => dbStatus
    };

    private static string ToDbStatus(string displayStatus) => displayStatus switch
    {
        "Müsait" => "Available",
        "Bakımda" => "Maintenance",
        "Kirada" => "Rented",
        "Pasif" => "Inactive",
        _ => displayStatus
    };

    private static string ToDbRole(string displayRole) => displayRole switch
    {
        "Yönetici" => "Admin",
        "Personel" => "Staff",
        "Müşteri" => "Customer",
        _ => "Customer"
    };

    private void ShowError(string msg) { IsError = true; StatusMessage = msg; }
    private void ShowSuccess(string msg) { IsError = false; StatusMessage = msg; }
    private void ShowUserError(string msg) { IsUserError = true; UserStatusMessage = msg; }
    private void ShowUserSuccess(string msg) { IsUserError = false; UserStatusMessage = msg; }

    [RelayCommand]
    private void Logout() => _onLogout();
}