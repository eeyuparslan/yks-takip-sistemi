# 🎓 YKS Takip Sistemi, Koçluk ve Öğrenci Yönetimi

![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![ASP.NET Core MVC](https://img.shields.io/badge/ASP.NET%20Core-MVC-512BD4)
![EF Core](https://img.shields.io/badge/EF%20Core-8.0-512BD4)
![SQL Server](https://img.shields.io/badge/SQL%20Server-Database-CC2927?logo=microsoftsqlserver&logoColor=white)
![Identity](https://img.shields.io/badge/ASP.NET-Identity-blue)
![Tailwind CSS](https://img.shields.io/badge/Tailwind%20CSS-3.4-06B6D4?logo=tailwindcss&logoColor=white)

YKS'ye hazırlanan öğrencilerin soru çözümü, konu ilerlemesi, deneme ve ödevlerini tek yerde toplayan ASP.NET Core MVC uygulaması. Yönetici, öğretmen ve öğrenci için ayrı paneller sunar.

## 📑 İçindekiler

- [Ekran Görüntüleri](#-ekran-görüntüleri)
- [Özellikler](#-özellikler)
- [Teknolojiler](#-teknolojiler)
- [Mimari](#-mimari)
- [Güvenlik](#-güvenlik)
- [Kurulum](#-kurulum)
- [Sayfalar](#-sayfalar)
- [Yol Haritası](#-yol-haritası)

## 📸 Ekran Görüntüleri

### Yönetici Paneli

![Yönetici paneli](Screenshots/admin.png)

### Öğretmen Paneli

![Öğretmen paneli](Screenshots/%C3%B6gretmen.png)

### Öğrenci Paneli

![Öğrenci paneli](Screenshots/%C3%B6grenci.png)

## ✨ Özellikler

| Modül | Açıklama |
|---|---|
| Yönetici Paneli | Kullanıcı, ders, konu ve öğretmen-öğrenci eşleştirme ekranları |
| Soru Girişi | Doğru, yanlış, boş, süre, zorluk ve hata nedeni ile günlük soru takibi |
| Konu Takibi | Öğrencinin konu durumu ve öğretmen onayı |
| Deneme Yönetimi | TYT, AYT ve YDT şablonları, katılım, sonuç ve net hesabı |
| Ödevler | Atama, şablon, dosya eki, teslim ve değerlendirme |
| Bildirim ve Duyuru | Duyurular, mesajlar ve otomatik ödev hatırlatmaları |
| Raporlar | Kurum özeti, CSV dışa aktarma ve denetim kaydı |
| Toplu Aktarma | CSV dosyasından öğrenci hesabı oluşturma |

## 🛠 Teknolojiler

| Katman | Kullanılan |
|---|---|
| Backend | .NET 8, ASP.NET Core MVC, BackgroundService |
| Veri | Entity Framework Core 8, SQL Server |
| Kimlik | ASP.NET Core Identity (rol bazlı yetkilendirme) |
| Arayüz | Razor, Tailwind CSS |

## 🏗 Mimari

Proje dört katmandan oluşur. Controller'lar sorgular için `DbContext`'i doğrudan da kullanır.

```mermaid
flowchart TD
    Web["CoreYKS (Web)"] --> Business[BusinessLayer]
    Web --> Data[DataAccessLayer]
    Web --> Entity[EntityLayer]
    Business --> Data
    Business --> Entity
    Data --> Entity
```

### Veri Modeli

```mermaid
erDiagram
    ApplicationUser ||--o{ TeacherStudent : eslesir
    ApplicationUser ||--o{ QuestionEntry : girer
    ApplicationUser ||--o{ StudentTopicStatus : takip_eder
    Course ||--o{ Topic : icerir
    Topic ||--o{ QuestionEntry : konu
    Topic ||--o{ StudentTopicStatus : durum
    Exam ||--o{ ExamSection : bolum
    ExamSection ||--o{ ExamResult : sonuc
    Exam ||--o{ ExamAttendance : katilim
    Homework ||--o{ HomeworkAssignment : atanir
    HomeworkAssignment ||--o| HomeworkSubmission : teslim
```

### Proje Yapısı

```
├── CoreYKS/            Web katmanı
│   ├── Controllers/    MVC controller'ları
│   ├── Infrastructure/ Dosya deposu, menü, hatırlatma servisi
│   ├── Models/         View modelleri
│   ├── Views/          Razor sayfaları
│   └── wwwroot/        Statik dosyalar
├── BusinessLayer/      İş servisleri ve şablonlar
├── DataAccessLayer/    DbContext ve migration'lar
└── EntityLayer/        Varlıklar ve enum'lar
```

## 🔒 Güvenlik

- 5 hatalı girişte hesap 15 dakika kilitlenir.
- Oturum 30 dakika hareketsizlikte kapanır.
- POST isteklerinde anti-forgery doğrulaması yapılır.
- Güvenlik başlıkları gönderilir. CSP varsayılan olarak yalnızca raporlama modundadır.
- Yüklenen dosyalar `wwwroot` dışında tutulur; yalnızca PDF, PNG ve JPG kabul edilir (en fazla 5 MB).

## 🚀 Kurulum

**Gereksinimler:** .NET 8 SDK, SQL Server (Express yeterli)

**1. Depoyu klonlayın**

```bash
git clone https://github.com/eeyuparslan/yks-takip-sistemi.git
cd yks-takip-sistemi/CoreYKS
```

**2. Veritabanı bağlantısını ayarlayın**

`appsettings.json` içindeki `DefaultConnection` değerini kendi SQL Server'ınıza göre düzenleyin.

**3. İlk yönetici hesabını tanımlayın**

Şifre en az 8 karakter olmalı, küçük harf ve rakam içermelidir.

```bash
dotnet user-secrets init
dotnet user-secrets set "SeedAdmin:Email" "admin@ornek.com"
dotnet user-secrets set "SeedAdmin:Password" "GUCLU_BIR_SIFRE_123"
```

**4. Veritabanını oluşturmayı açın**

```bash
dotnet user-secrets set "Veritabani:OtomatikMigrasyon" "true"
```

**5. Çalıştırın**

```bash
dotnet run
```

İlk girişte şifre değiştirmeniz istenir.

## 🧭 Sayfalar

| Adres | İçerik | Rol |
|---|---|---|
| `/Account/Login` | Giriş | Herkes |
| `/Admin` | Yönetim paneli | Yönetici |
| `/TeacherStudents` | Eşleştirme | Yönetici |
| `/Curriculum` | Konu listesi | Yönetici |
| `/Exams` | Deneme yönetimi | Yönetici |
| `/Reports` | Raporlar | Yönetici |
| `/Import` | Toplu aktarma | Yönetici |
| `/Teacher` | Genel bakış | Öğretmen |
| `/TeacherHomework` | Ödev yönetimi | Öğretmen |
| `/Student` | Genel bakış | Öğrenci |
| `/Student/Entry` | Soru girişi | Öğrenci |
| `/Student/Topics` | Konu takibi | Öğrenci |
| `/StudentHomework` | Ödevlerim | Öğrenci |

## 🗺 Yol Haritası

- [ ] Örnek veri
- [ ] Birim testleri
- [ ] CSP'nin engelleme moduna alınması

## 👤 Geliştirici

[@eeyuparslan](https://github.com/eeyuparslan)
