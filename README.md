# BBC Araç Kiralama Yönetim Sistemi

**BBC Araç Kiralama**, **.NET (C#)**, **Avalonia UI** ve **SQLite** kullanılarak geliştirilmiş, çapraz platform (macOS & Windows) destekli bir masaüstü araç kiralama yönetim uygulamasıdır.

Proje **MVVM (Model-View-ViewModel)** mimarisi ve `CommunityToolkit.Mvvm` kütüphanesi ile yapılandırılmış olup **Müşteri**, **Personel** ve **Yönetici** olmak üzere üç farklı kullanıcı rolünü destekler.

---

## Özellikler

### 1. Giriş ve Kayıt Ekranı
* E-posta ve parola ile güvenli giriş (büyük/küçük harf duyarsız e-posta kontrolü).
* Yeni müşteri kaydı (ad-soyad, telefon, e-posta ve parola doğrulamaları).
* Parola güçlülüğü kontrolü (en az 8 karakter, büyük harf, küçük harf ve rakam zorunluluğu).

### 2. Müşteri Paneli
* Araç listeleme ve gelişmiş filtreleme (marka/model/plaka arama, kategori, yakıt, vites, akıllı günlük ücret filtresi).
* Seçili araç için fotoğraf, kilometre, yakıt, vites, kategori ve durum bilgilerini gösteren **Araç Detay** kartı.
* Tarih seçimine göre otomatik gün ve tahmini toplam ücret hesaplama (`gün × günlük ücret`).
* Tarih çakışması ve tekrarlı talep engeli; bakımda veya pasif araçların kiralanmasının önlenmesi.
* **Kiralama Geçmişim** sekmesi üzerinden talep takibi ve `Beklemede` durumundaki talepleri iptal etme.

### 3. Personel Paneli
* Üst bölümde **Günlük İşlem Özeti** kartları (Bugün Teslim Edilen, Bugün İade Edilen, Teslimi Beklenen, İadesi Geciken).
* Duruma ve özete göre filtreleme seçenekleri.
* Talep yönetimi: `Beklemede` → `Onaylandı` / `Reddedildi` / `İptal Edildi`.
* Onay sırasında aracın müsaitlik ve tarih çakışması durumunun veritabanından yeniden kontrol edilmesi.
* Araç teslim (`Onaylandı` → `Kiralandı`) ve iade (`Kiralandı` → `İade Edildi`) sırasında kilometre ve hasar notu kaydı.
* İade kilometresinin teslim kilometresinden düşük girilmesinin engellenmesi ve gecikmiş iadelerin uyarı olarak gösterilmesi.

### 4. Yönetici Paneli
* **Araç Filosu Yönetimi:** Yeni araç ekleme (bilgisayardan fotoğraf seçme dahil), mevcut araç bilgilerini/ücretlerini düzenleme, silme, pasifleştirme veya bakım durumunu güncelleme.
* **Kullanıcı Yönetimi:** Kayıtlı kullanıcıları listeleme, yeni personel/kullanıcı ekleme, rol atama (`Müşteri` / `Personel` / `Yönetici`) ve kullanıcı kaldırma.
* **Raporlar ve Analizler:** Günlük, haftalık (son 7 gün) ve aylık (son 30 gün) kiralama sayıları ve toplam gelir kartları; en çok kiralanan araçlar ve kategoriler.

---

## Kullanılan Teknolojiler

* **Platform:** .NET 8 (macOS / Windows)
* **Arayüz (UI):** Avalonia UI
* **Mimari:** MVVM (`CommunityToolkit.Mvvm`)
* **Veritabanı:** SQLite (`Microsoft.Data.Sqlite`)

---

## Proje Yapısı

```text
├── Assets/              # Uygulama ikon ve görsel kaynakları
├── Models/              # Veri modelleri (User, Vehicle, Rental)
├── ViewModels/          # İş mantığı ve komutlar (Admin, Staff, Customer, Login, Main)
├── Views/               # Avalonia XAML arayüz dosyaları ve code-behind
├── App.axaml(.cs)       # Uygulama başlangıç ayarları
├── AracKiralama.csproj  # Proje yapılandırma dosyası
├── DatabaseService.cs   # SQLite bağlantı ve tablo yönetimi
├── Program.cs           # Giriş noktası
└── ViewLocator.cs       # MVVM View-ViewModel eşleştirici
```

---

## Kurulum ve Çalıştırma

### Gereksinimler
* [.NET SDK](https://dotnet.microsoft.com/download) (8.0 veya uyumlu sürüm)
* Visual Studio Code veya Visual Studio

### Adımlar
1. Repoyu bilgisayarınıza klonlayın veya ZIP olarak indirip çıkartın:
   ```bash
   git clone [https://github.com/bennudal07/bbc-car-rental.git](https://github.com/bennudal07/bbc-car-rental.git)
   cd bbc-car-rental
   ```
2. Uygulamayı başlatın:
   ```bash
   dotnet run
   ```

### Tek Dosya Olarak Derleme (Publish)
* **macOS (Apple Silicon):**
  ```bash
  dotnet publish -c Release -r osx-arm64 --self-contained true -p:PublishSingleFile=true
  ```
* **Windows (64-bit):**
  ```bash
  dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
  ```
