using System.IO;
using Avalonia.Media.Imaging;

namespace AracKiralama.Models;

public class Vehicle
{
    public int Id { get; set; }
    public string Plate { get; set; } = string.Empty;
    public string Brand { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public int Year { get; set; }
    public string Category { get; set; } = string.Empty;
    public string FuelType { get; set; } = string.Empty;
    public string Transmission { get; set; } = string.Empty;
    public int Mileage { get; set; }
    public decimal DailyPrice { get; set; }
    public string ImagePath { get; set; } = string.Empty;
    public string Status { get; set; } = "Available";

    public string DisplayName => $"{Brand} {Model} ({Year}) - {Plate}";

    public string StatusDisplay => Status switch
    {
        "Available" => "Müsait",
        "Maintenance" => "Bakımda",
        "Rented" => "Kirada",
        "Inactive" => "Pasif",
        _ => Status
    };

    public bool HasImage => !string.IsNullOrWhiteSpace(ImagePath) && File.Exists(ImagePath);

    public Bitmap? ImageBitmap
    {
        get
        {
            if (!HasImage) return null;
            try
            {
                using var stream = File.OpenRead(ImagePath);
                return new Bitmap(stream);
            }
            catch
            {
                return null;
            }
        }
    }
}