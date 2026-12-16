using System;

namespace AracKiralama.Models;

public class Rental
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int VehicleId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public decimal DailyPriceSnapshot { get; set; }
    public decimal TotalPrice { get; set; }
    // Beklemede, Onaylandı, Kiralandı, İade Edildi, Reddedildi, İptal Edildi
    public string Status { get; set; } = "Beklemede";
    public int? DeliveryMileage { get; set; }
    public int? ReturnMileage { get; set; }
    public string DeliveryDamageNote { get; set; } = string.Empty;
    public string ReturnDamageNote { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    // Arayüzde JOIN ile göstereceğimiz yardımcı alanlar
    public string UserName { get; set; } = string.Empty;
    public string UserEmail { get; set; } = string.Empty;
    public string VehicleInfo { get; set; } = string.Empty;
    public string Plate { get; set; } = string.Empty;

    public bool IsOverdue => Status == "Kiralandı" && EndDate.Date < DateTime.Today;
}