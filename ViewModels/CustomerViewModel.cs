using System;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.Sqlite;
using AracKiralama.Models;

namespace AracKiralama.ViewModels;

public partial class CustomerViewModel : ViewModelBase
{
    private readonly User _currentUser;
    private readonly Action _onLogout;

    public string WelcomeText => $"Hoş geldin, {_currentUser.FullName}";

    // Filtreler
    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private string _selectedCategory = "Tümü";
    [ObservableProperty] private string _selectedFuel = "Tümü";
    [ObservableProperty] private string _selectedTransmission = "Tümü";
    [ObservableProperty] private string _maxDailyPrice = string.Empty;

    public ObservableCollection<string> Categories { get; } = new() { "Tümü", "Hatchback", "Sedan", "SUV" };
    public ObservableCollection<string> FuelTypes { get; } = new() { "Tümü", "Benzin", "Dizel", "Hibrit", "Elektrik" };
    public ObservableCollection<string> Transmissions { get; } = new() { "Tümü", "Manuel", "Otomatik" };

    // Listeler
    public ObservableCollection<Vehicle> Vehicles { get; } = new();
    public ObservableCollection<Rental> MyRentals { get; } = new();

    // Seçili araç ve tarihler
    [ObservableProperty] private Vehicle? _selectedVehicle;
    [ObservableProperty] private DateTimeOffset? _startDate = DateTimeOffset.Now.Date;
    [ObservableProperty] private DateTimeOffset? _endDate = DateTimeOffset.Now.Date.AddDays(2);
    [ObservableProperty] private int _rentalDays;
    [ObservableProperty] private decimal _estimatedTotal;
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private bool _isError;

    // Buton durumu
    [ObservableProperty] private string _requestButtonText = "Kiralama Talebi Gönder";
    [ObservableProperty] private bool _canSendRequest = true;

    // İptal için seçili kiralama
    [ObservableProperty] private Rental? _selectedRental;

    public CustomerViewModel(User user, Action onLogout)
    {
        _currentUser = user;
        _onLogout = onLogout;
        LoadVehicles();
        LoadMyRentals();
        CalculateTotal();
    }

    partial void OnSelectedVehicleChanged(Vehicle? value) => CalculateTotal();
    partial void OnStartDateChanged(DateTimeOffset? value) => CalculateTotal();
    partial void OnEndDateChanged(DateTimeOffset? value) => CalculateTotal();

    partial void OnSearchTextChanged(string value) => LoadVehicles();
    partial void OnSelectedCategoryChanged(string value) => LoadVehicles();
    partial void OnSelectedFuelChanged(string value) => LoadVehicles();
    partial void OnSelectedTransmissionChanged(string value) => LoadVehicles();
    partial void OnMaxDailyPriceChanged(string value) => LoadVehicles();

    private void CalculateTotal()
    {
        if (SelectedVehicle == null || StartDate == null || EndDate == null)
        {
            RentalDays = 0;
            EstimatedTotal = 0;
        }
        else
        {
            var days = (EndDate.Value.Date - StartDate.Value.Date).Days;
            RentalDays = days > 0 ? days : 0;
            EstimatedTotal = RentalDays * SelectedVehicle.DailyPrice;
        }

        UpdateRequestButtonState();
    }

    private void UpdateRequestButtonState()
    {
        if (SelectedVehicle == null || StartDate == null || EndDate == null)
        {
            RequestButtonText = "Kiralama Talebi Gönder";
            CanSendRequest = true;
            return;
        }

        var alreadyRequested = MyRentals.Any(r =>
            r.VehicleId == SelectedVehicle.Id &&
            (r.Status == "Beklemede" || r.Status == "Onaylandı") &&
            r.StartDate.Date == StartDate.Value.Date &&
            r.EndDate.Date == EndDate.Value.Date);

        if (alreadyRequested)
        {
            RequestButtonText = "Talep Gönderildi";
            CanSendRequest = false;
        }
        else
        {
            RequestButtonText = "Kiralama Talebi Gönder";
            CanSendRequest = true;
        }
    }

    [RelayCommand]
    private void LoadVehicles()
    {
        Vehicles.Clear();
        using var conn = DatabaseService.GetConnection();
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, Plate, Brand, Model, Year, Category, FuelType, Transmission, Mileage, DailyPrice, ImagePath, Status
            FROM Vehicles
            WHERE Status = 'Available'
            ORDER BY Brand, Model;
        """;

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var v = new Vehicle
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
            };

            if (!string.IsNullOrWhiteSpace(SearchText) &&
                !$"{v.Brand} {v.Model} {v.Plate}".Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase))
                continue;

            if (SelectedCategory != "Tümü" && v.Category != SelectedCategory)
                continue;

            if (SelectedFuel != "Tümü" && v.FuelType != SelectedFuel)
                continue;

            if (SelectedTransmission != "Tümü" && v.Transmission != SelectedTransmission)
                continue;

            if (!string.IsNullOrWhiteSpace(MaxDailyPrice))
            {
                var priceFilter = MaxDailyPrice.Trim();
                var priceText = v.DailyPrice.ToString("0");

                if (priceFilter.Length <= 2 && decimal.TryParse(priceFilter, out _))
                {
                    if (!priceText.StartsWith(priceFilter, StringComparison.OrdinalIgnoreCase))
                        continue;
                }
                else if (decimal.TryParse(priceFilter, out var maxPrice) && maxPrice > 0)
                {
                    if (v.DailyPrice > maxPrice && !priceText.StartsWith(priceFilter, StringComparison.OrdinalIgnoreCase))
                        continue;
                }
            }

            Vehicles.Add(v);
        }
    }

    [RelayCommand]
    private void LoadMyRentals()
    {
        MyRentals.Clear();
        using var conn = DatabaseService.GetConnection();
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT r.Id, r.UserId, r.VehicleId, r.StartDate, r.EndDate, r.DailyPriceSnapshot, r.TotalPrice, r.Status, r.CreatedAt,
                   v.Brand || ' ' || v.Model || ' (' || v.Year || ')' AS VehicleInfo, v.Plate
            FROM Rentals r
            JOIN Vehicles v ON v.Id = r.VehicleId
            WHERE r.UserId = $userId
            ORDER BY r.Id DESC;
        """;
        cmd.Parameters.AddWithValue("$userId", _currentUser.Id);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            MyRentals.Add(new Rental
            {
                Id = reader.GetInt32(0),
                UserId = reader.GetInt32(1),
                VehicleId = reader.GetInt32(2),
                StartDate = DateTime.Parse(reader.GetString(3)),
                EndDate = DateTime.Parse(reader.GetString(4)),
                DailyPriceSnapshot = reader.GetDecimal(5),
                TotalPrice = reader.GetDecimal(6),
                Status = reader.GetString(7),
                CreatedAt = DateTime.Parse(reader.GetString(8)),
                VehicleInfo = reader.GetString(9),
                Plate = reader.GetString(10)
            });
        }

        UpdateRequestButtonState();
    }

    [RelayCommand]
    private void CreateRentalRequest()
    {
        IsError = false;
        StatusMessage = string.Empty;

        if (SelectedVehicle == null)
        {
            IsError = true;
            StatusMessage = "Lütfen önce listeden bir araç seçiniz.";
            return;
        }
        if (StartDate == null || EndDate == null)
        {
            IsError = true;
            StatusMessage = "Lütfen başlangıç ve bitiş tarihlerini seçiniz.";
            return;
        }
        if (StartDate.Value.Date < DateTime.Today)
        {
            IsError = true;
            StatusMessage = "Başlangıç tarihi bugünden önce olamaz.";
            return;
        }
        var days = (EndDate.Value.Date - StartDate.Value.Date).Days;
        if (days <= 0)
        {
            IsError = true;
            StatusMessage = "Bitiş tarihi başlangıç tarihinden sonra olmalıdır.";
            return;
        }

        var startStr = StartDate.Value.Date.ToString("yyyy-MM-dd");
        var endStr = EndDate.Value.Date.ToString("yyyy-MM-dd");

        using var conn = DatabaseService.GetConnection();
        conn.Open();

        // 1) Araç hâlâ müsait mi? (Bakımda veya pasif olanlar kiralanamaz)
        using (var statusCmd = conn.CreateCommand())
        {
            statusCmd.CommandText = "SELECT Status FROM Vehicles WHERE Id = $vehicleId;";
            statusCmd.Parameters.AddWithValue("$vehicleId", SelectedVehicle.Id);
            var vehicleStatus = statusCmd.ExecuteScalar()?.ToString();
            if (vehicleStatus != "Available")
            {
                IsError = true;
                StatusMessage = "Bu araç seçilen tarih aralığında müsait değildir.";
                LoadVehicles();
                return;
            }
        }

        // 2) Onaylanmış veya aktif kiralamalarla tarih çakışması var mı?
        using (var conflictCmd = conn.CreateCommand())
        {
            conflictCmd.CommandText = """
                SELECT COUNT(*) FROM Rentals
                WHERE VehicleId = $vehicleId
                  AND Status IN ('Onaylandı', 'Kiralandı')
                  AND StartDate < $end
                  AND EndDate > $start;
            """;
            conflictCmd.Parameters.AddWithValue("$vehicleId", SelectedVehicle.Id);
            conflictCmd.Parameters.AddWithValue("$start", startStr);
            conflictCmd.Parameters.AddWithValue("$end", endStr);

            if (Convert.ToInt32(conflictCmd.ExecuteScalar()) > 0)
            {
                IsError = true;
                StatusMessage = "Bu araç seçilen tarih aralığında müsait değildir.";
                return;
            }
        }

        // 3) Aynı müşteri aynı araç ve tarihler için zaten bekleyen talep oluşturmuş mu?
        using (var checkCmd = conn.CreateCommand())
        {
            checkCmd.CommandText = """
                SELECT COUNT(*) FROM Rentals
                WHERE UserId = $userId
                  AND VehicleId = $vehicleId
                  AND StartDate = $start
                  AND EndDate = $end
                  AND Status IN ('Beklemede', 'Onaylandı');
            """;
            checkCmd.Parameters.AddWithValue("$userId", _currentUser.Id);
            checkCmd.Parameters.AddWithValue("$vehicleId", SelectedVehicle.Id);
            checkCmd.Parameters.AddWithValue("$start", startStr);
            checkCmd.Parameters.AddWithValue("$end", endStr);

            if (Convert.ToInt32(checkCmd.ExecuteScalar()) > 0)
            {
                IsError = true;
                StatusMessage = "Bu araç ve tarih aralığı için zaten bir kiralama talebiniz mevcut.";
                RequestButtonText = "Talep Gönderildi";
                CanSendRequest = false;
                return;
            }
        }

        var total = days * SelectedVehicle.DailyPrice;

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                INSERT INTO Rentals (UserId, VehicleId, StartDate, EndDate, DailyPriceSnapshot, TotalPrice, Status, CreatedAt)
                VALUES ($userId, $vehicleId, $start, $end, $daily, $total, 'Beklemede', $created);
            """;
            cmd.Parameters.AddWithValue("$userId", _currentUser.Id);
            cmd.Parameters.AddWithValue("$vehicleId", SelectedVehicle.Id);
            cmd.Parameters.AddWithValue("$start", startStr);
            cmd.Parameters.AddWithValue("$end", endStr);
            cmd.Parameters.AddWithValue("$daily", SelectedVehicle.DailyPrice);
            cmd.Parameters.AddWithValue("$total", total);
            cmd.Parameters.AddWithValue("$created", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            cmd.ExecuteNonQuery();
        }

        StatusMessage = $"{SelectedVehicle.DisplayName} için {days} günlük ({total:N0} ₺) kiralama talebiniz oluşturuldu!";
        RequestButtonText = "Talep Gönderildi";
        CanSendRequest = false;
        LoadMyRentals();
    }

    [RelayCommand]
    private void CancelRental()
    {
        IsError = false;
        StatusMessage = string.Empty;

        if (SelectedRental == null)
        {
            IsError = true;
            StatusMessage = "İptal etmek için geçmişten bir talep seçiniz.";
            return;
        }
        if (SelectedRental.Status != "Beklemede")
        {
            IsError = true;
            StatusMessage = "Sadece 'Beklemede' durumundaki talepler iptal edilebilir.";
            return;
        }

        using var conn = DatabaseService.GetConnection();
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Rentals SET Status = 'İptal Edildi' WHERE Id = $id AND UserId = $userId;";
        cmd.Parameters.AddWithValue("$id", SelectedRental.Id);
        cmd.Parameters.AddWithValue("$userId", _currentUser.Id);
        cmd.ExecuteNonQuery();

        StatusMessage = "Kiralama talebiniz iptal edildi.";
        LoadMyRentals();
    }

    [RelayCommand]
    private void Logout() => _onLogout();
}