using System;
using System.Linq;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.Sqlite;
using AracKiralama.Models;

namespace AracKiralama.ViewModels;

public partial class LoginViewModel : ViewModelBase
{
    private readonly Action<User> _onLoginSuccess;

    public LoginViewModel(Action<User> onLoginSuccess)
    {
        _onLoginSuccess = onLoginSuccess;
    }

    [ObservableProperty] private string _email = string.Empty;
    [ObservableProperty] private string _password = string.Empty;

    [ObservableProperty] private bool _isRegisterMode = false;
    [ObservableProperty] private string _fullName = string.Empty;
    [ObservableProperty] private string _phone = string.Empty;

    [ObservableProperty] private string _errorMessage = string.Empty;
    [ObservableProperty] private string _successMessage = string.Empty;

    [RelayCommand]
    private void ToggleMode()
    {
        IsRegisterMode = !IsRegisterMode;
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;
    }

    [RelayCommand]
    private void Login()
    {
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        var email = (Email ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "E-posta ve parola alanları boş bırakılamaz.";
            return;
        }

        using var conn = DatabaseService.GetConnection();
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, FullName, Email, PasswordHash, Phone, Role FROM Users WHERE LOWER(Email) = $email AND PasswordHash = $pass LIMIT 1;";
        cmd.Parameters.AddWithValue("$email", email);
        cmd.Parameters.AddWithValue("$pass", Password);

        using var reader = cmd.ExecuteReader();
        if (reader.Read())
        {
            var user = new User
            {
                Id = reader.GetInt32(0),
                FullName = reader.GetString(1),
                Email = reader.GetString(2),
                PasswordHash = reader.GetString(3),
                Phone = reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                Role = reader.GetString(5)
            };
            _onLoginSuccess(user);
        }
        else
        {
            ErrorMessage = "E-posta veya parola hatalı.";
        }
    }

    [RelayCommand]
    private void Register()
    {
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        var fullName = (FullName ?? string.Empty).Trim();
        var email = (Email ?? string.Empty).Trim().ToLowerInvariant();
        var phone = (Phone ?? string.Empty).Trim();
        var password = Password ?? string.Empty;

        if (string.IsNullOrWhiteSpace(fullName))
        {
            ErrorMessage = "Ad-soyad alanı boş bırakılamaz.";
            return;
        }
        if (string.IsNullOrWhiteSpace(phone))
        {
            ErrorMessage = "Telefon alanı boş bırakılamaz.";
            return;
        }
        if (string.IsNullOrWhiteSpace(email) || !Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
        {
            ErrorMessage = "Geçerli bir e-posta adresi giriniz.";
            return;
        }
        if (password.Length < 8 ||
            !password.Any(char.IsUpper) ||
            !password.Any(char.IsLower) ||
            !password.Any(char.IsDigit))
        {
            ErrorMessage = "Parola en az 8 karakter olmalı ve bir büyük harf, bir küçük harf ile bir sayı içermelidir.";
            return;
        }

        try
        {
            using var conn = DatabaseService.GetConnection();
            conn.Open();

            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO Users (FullName, Email, PasswordHash, Phone, Role)
                VALUES ($name, $email, $pass, $phone, 'Customer');
            """;
            cmd.Parameters.AddWithValue("$name", fullName);
            cmd.Parameters.AddWithValue("$email", email);
            cmd.Parameters.AddWithValue("$pass", password);
            cmd.Parameters.AddWithValue("$phone", phone);
            cmd.ExecuteNonQuery();

            SuccessMessage = "Kayıt başarılı! Şimdi giriş yapabilirsiniz.";
            IsRegisterMode = false;
            FullName = string.Empty;
            Phone = string.Empty;
            Password = string.Empty;
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            ErrorMessage = "Bu e-posta adresi ile zaten bir kayıt mevcut.";
        }
    }
}