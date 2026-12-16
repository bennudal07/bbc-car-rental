using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.Sqlite;
using AracKiralama.Models;

namespace AracKiralama.ViewModels;

public partial class StaffViewModel : ViewModelBase
{
    private readonly User _currentUser;
    private readonly Action _onLogout;
    private List<Rental> _allRentals = new();

    public string WelcomeText => $"Personel Paneli - {_currentUser.FullName}";

    // Günlük İşlem Özeti Kartları
    [ObservableProperty] private int _deliveredTodayCount;
    [ObservableProperty] private int _returnedTodayCount;
    [ObservableProperty] private int _pendingDeliveryCount;
    [ObservableProperty] private int _overdueCount;

    // Filtre
    [ObservableProperty] private string _selectedFilter = "Tümü";
    public ObservableCollection<string> Filters { get; } = new()
    {
        "Tümü",
        "Beklemede",
        "Teslimi Beklenen",
        "İadesi Geciken",
        "Bugün Teslim Edilen",
        "Bugün İade Edilen"
    };

    public ObservableCollection<Rental> Rentals { get; } = new();

    [ObservableProperty] private Rental? _selectedRental;
    [ObservableProperty] private string _mileageInput = string.Empty;
    [ObservableProperty] private string _damageNoteInput = string.Empty;
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private bool _isError;

    public StaffViewModel(User user, Action onLogout)
    {
        _currentUser = user;
        _onLogout = onLogout;
        LoadRentals();
    }

    partial void OnSelectedFilterChanged(string value) => ApplyFilter();

    partial void OnSelectedRentalChanged(Rental? value)
    {
        StatusMessage = string.Empty;
        IsError = false;
        if (value == null)
        {
            MileageInput = string.Empty;
            DamageNoteInput = string.Empty;
            return;
        }

        DamageNoteInput = value.Status == "Kiralandı"
            ? value.ReturnDamageNote
            : value.DeliveryDamageNote;
    }

    [RelayCommand]
    private void LoadRentals()
    {
        _allRentals.Clear();
        using var conn = DatabaseService.GetConnection();
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT r.Id, r.UserId, r.VehicleId, r.StartDate, r.EndDate,
                   r.DailyPriceSnapshot, r.TotalPrice, r.Status,
                   r.DeliveryMileage, r.ReturnMileage,
                   COALESCE(r.DeliveryDamageNote, ''), COALESCE(r.ReturnDamageNote, ''),
                   r.CreatedAt,
                   u.FullName, u.Email,
                   v.Brand || ' ' || v.Model || ' (' || v.Year || ')' AS VehicleInfo, v.Plate
            FROM Rentals r
            JOIN Users u ON u.Id = r.UserId
            JOIN Vehicles v ON v.Id = r.VehicleId
            ORDER BY r.Id DESC;
        """;

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            _allRentals.Add(new Rental
            {
                Id = reader.GetInt32(0),
                UserId = reader.GetInt32(1),
                VehicleId = reader.GetInt32(2),
                StartDate = DateTime.Parse(reader.GetString(3)),
                EndDate = DateTime.Parse(reader.GetString(4)),
                DailyPriceSnapshot = reader.GetDecimal(5),
                TotalPrice = reader.GetDecimal(6),
                Status = reader.GetString(7),
                DeliveryMileage = reader.IsDBNull(8) ? null : reader.GetInt32(8),
                ReturnMileage = reader.IsDBNull(9) ? null : reader.GetInt32(9),
                DeliveryDamageNote = reader.GetString(10),
                ReturnDamageNote = reader.GetString(11),
                CreatedAt = DateTime.Parse(reader.GetString(12)),
                UserName = reader.GetString(13),
                UserEmail = reader.GetString(14),
                VehicleInfo = reader.GetString(15),
                Plate = reader.GetString(16)
            });
        }

        CalculateDailySummary();
        ApplyFilter();
    }

    private void CalculateDailySummary()
    {
        var today = DateTime.Today;

        DeliveredTodayCount = _allRentals.Count(r =>
            r.Status == "Kiralandı");

        ReturnedTodayCount = _allRentals.Count(r =>
            r.Status == "İade Edildi");

        PendingDeliveryCount = _allRentals.Count(r =>
            r.Status == "Onaylandı");

        OverdueCount = _allRentals.Count(r =>
            r.Status == "Kiralandı" && r.EndDate.Date < today);
    }

    private void ApplyFilter()
    {
        Rentals.Clear();
        var today = DateTime.Today;

        IEnumerable<Rental> filtered = SelectedFilter switch
        {
            "Beklemede" => _allRentals.Where(r => r.Status == "Beklemede"),
            "Teslimi Beklenen" => _allRentals.Where(r => r.Status == "Onaylandı"),
            "İadesi Geciken" => _allRentals.Where(r => r.Status == "Kiralandı" && r.EndDate.Date < today),
            "Bugün Teslim Edilen" => _allRentals.Where(r => r.Status == "Kiralandı"),
            "Bugün İade Edilen" => _allRentals.Where(r => r.Status == "İade Edildi"),
            _ => _allRentals
        };

        foreach (var item in filtered)
            Rentals.Add(item);
    }

    [RelayCommand]
    private void ApproveRental()
    {
        if (!ValidateSelection("Beklemede", "Sadece 'Beklemede' durumundaki talepler onaylanabilir."))
            return;

        using (var conn = DatabaseService.GetConnection())
        {
            conn.Open();

            // Onay sırasında aracın müsaitliğini yeniden kontrol et
            using (var statusCmd = conn.CreateCommand())
            {
                statusCmd.CommandText = "SELECT Status FROM Vehicles WHERE Id = $vehicleId;";
                statusCmd.Parameters.AddWithValue("$vehicleId", SelectedRental!.VehicleId);
                var vehicleStatus = statusCmd.ExecuteScalar()?.ToString();
                if (vehicleStatus != "Available")
                {
                    ShowError("Bu araç seçilen tarih aralığında müsait değildir.");
                    return;
                }
            }

            // Onay sırasında tarih çakışmasını yeniden kontrol et
            using (var conflictCmd = conn.CreateCommand())
            {
                conflictCmd.CommandText = """
                    SELECT COUNT(*) FROM Rentals
                    WHERE VehicleId = $vehicleId
                      AND Id <> $rentalId
                      AND Status IN ('Onaylandı', 'Kiralandı')
                      AND StartDate < $end
                      AND EndDate > $start;
                """;
                conflictCmd.Parameters.AddWithValue("$vehicleId", SelectedRental.VehicleId);
                conflictCmd.Parameters.AddWithValue("$rentalId", SelectedRental.Id);
                conflictCmd.Parameters.AddWithValue("$start", SelectedRental.StartDate.ToString("yyyy-MM-dd"));
                conflictCmd.Parameters.AddWithValue("$end", SelectedRental.EndDate.ToString("yyyy-MM-dd"));

                if (Convert.ToInt32(conflictCmd.ExecuteScalar()) > 0)
                {
                    ShowError("Bu araç seçilen tarih aralığında müsait değildir.");
                    return;
                }
            }
        }

        UpdateStatus(SelectedRental!.Id, "Onaylandı");
        UpdateVehicleStatus(SelectedRental.VehicleId, "Rented");
        ShowSuccess($"#{SelectedRental.Id} numaralı talep onaylandı ve araç müşterilere kapatıldı.");
        LoadRentals();
    }

    [RelayCommand]
    private void RejectRental()
    {
        if (!ValidateSelection("Beklemede", "Sadece 'Beklemede' durumundaki talepler reddedilebilir."))
            return;

        UpdateStatus(SelectedRental!.Id, "Reddedildi");
        ShowSuccess($"#{SelectedRental.Id} numaralı talep reddedildi.");
        LoadRentals();
    }

    [RelayCommand]
    private void CancelRental()
    {
        if (!ValidateSelection("Beklemede", "Sadece 'Beklemede' durumundaki talepler iptal edilebilir."))
            return;

        UpdateStatus(SelectedRental!.Id, "İptal Edildi");
        ShowSuccess($"#{SelectedRental.Id} numaralı talep iptal edildi.");
        LoadRentals();
    }

    [RelayCommand]
    private void DeliverVehicle()
    {
        if (!ValidateSelection("Onaylandı", "Teslim etmek için 'Onaylandı' durumunda bir talep seçiniz."))
            return;

        if (!int.TryParse(MileageInput, out var km) || km < 0)
        {
            ShowError("Geçerli bir teslim kilometresi giriniz.");
            return;
        }

        using var conn = DatabaseService.GetConnection();
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE Rentals
            SET Status = 'Kiralandı',
                DeliveryMileage = $km,
                DeliveryDamageNote = $note
            WHERE Id = $id;
        """;
        cmd.Parameters.AddWithValue("$km", km);
        cmd.Parameters.AddWithValue("$note", DamageNoteInput ?? string.Empty);
        cmd.Parameters.AddWithValue("$id", SelectedRental!.Id);
        cmd.ExecuteNonQuery();

        ShowSuccess($"Araç teslim edildi (KM: {km:N0}).");
        MileageInput = string.Empty;
        DamageNoteInput = string.Empty;
        LoadRentals();
    }

    [RelayCommand]
    private void ReturnVehicle()
    {
        if (!ValidateSelection("Kiralandı", "İade almak için 'Kiralandı' durumunda bir kayıt seçiniz."))
            return;

        if (!int.TryParse(MileageInput, out var km) || km < 0)
        {
            ShowError("Geçerli bir iade kilometresi giriniz.");
            return;
        }

        if (SelectedRental!.DeliveryMileage.HasValue && km < SelectedRental.DeliveryMileage.Value)
        {
            ShowError($"İade kilometresi teslim kilometresinden ({SelectedRental.DeliveryMileage.Value:N0}) küçük olamaz.");
            return;
        }

        using var conn = DatabaseService.GetConnection();
        conn.Open();

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                UPDATE Rentals
                SET Status = 'İade Edildi',
                    ReturnMileage = $km,
                    ReturnDamageNote = $note
                WHERE Id = $id;
            """;
            cmd.Parameters.AddWithValue("$km", km);
            cmd.Parameters.AddWithValue("$note", DamageNoteInput ?? string.Empty);
            cmd.Parameters.AddWithValue("$id", SelectedRental.Id);
            cmd.ExecuteNonQuery();
        }

        using (var updateVehicle = conn.CreateCommand())
        {
            updateVehicle.CommandText = "UPDATE Vehicles SET Mileage = $km, Status = 'Available' WHERE Id = $vehicleId;";
            updateVehicle.Parameters.AddWithValue("$km", km);
            updateVehicle.Parameters.AddWithValue("$vehicleId", SelectedRental.VehicleId);
            updateVehicle.ExecuteNonQuery();
        }

        ShowSuccess($"Araç iade alındı ve araç kilometresi {km:N0} olarak güncellendi.");
        MileageInput = string.Empty;
        DamageNoteInput = string.Empty;
        LoadRentals();
    }

    private bool ValidateSelection(string requiredStatus, string errorMsg)
    {
        if (SelectedRental == null)
        {
            ShowError("Lütfen listeden bir kiralama kaydı seçiniz.");
            return false;
        }
        if (SelectedRental.Status != requiredStatus)
        {
            ShowError(errorMsg);
            return false;
        }
        return true;
    }

    private void UpdateStatus(int rentalId, string newStatus)
    {
        using var conn = DatabaseService.GetConnection();
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Rentals SET Status = $status WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$status", newStatus);
        cmd.Parameters.AddWithValue("$id", rentalId);
        cmd.ExecuteNonQuery();
    }

    private void UpdateVehicleStatus(int vehicleId, string newStatus)
    {
        using var conn = DatabaseService.GetConnection();
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Vehicles SET Status = $status WHERE Id = $vehicleId;";
        cmd.Parameters.AddWithValue("$status", newStatus);
        cmd.Parameters.AddWithValue("$vehicleId", vehicleId);
        cmd.ExecuteNonQuery();
    }

    private void ShowError(string msg)
    {
        IsError = true;
        StatusMessage = msg;
    }

    private void ShowSuccess(string msg)
    {
        IsError = false;
        StatusMessage = msg;
    }

    [RelayCommand]
    private void Logout() => _onLogout();
}