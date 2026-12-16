# Patİzim - Veteriner Kliniği Randevu ve Hasta Takip Sistemi

* **Proje Başlığı:** Patİzim - Veteriner Kliniği Randevu ve Hasta Takip Sistemi
* **Öğrenci Numarası:** B241200053
* **Adı Soyadı:** Baturay Arda
* **Ders Grubu:** Yok
* **GitHub Bağlantısı:** https://github.com/Baturayard/VeterinerKlinikSistemi-b241200053

---

## 1. Proje Hakkında

**Patİzim**, ASP.NET Core MVC (.NET 10 LTS) kullanılarak geliştirilmiş tek klinik odaklı bir Veteriner Kliniği Randevu ve Hasta Takip Sistemidir. Uygulama; klinik bilgilerinin, sunulan hizmetlerin, veteriner hekimlerin uzmanlık ve müsaitlik saatlerinin, evcil hayvan profillerinin, aşı takvimlerinin ve randevu süreçlerinin tek merkezden yönetilmesini sağlar.

Tüm iş kuralları ortak bir **Servis Katmanı** (`PatIzim/Services/`) üzerinde toplanmıştır. MVC arayüzleri, DTO döndüren REST API uçları ve yapay zekâ asistanlarının bağlanabildiği **MCP (Model Context Protocol)** sunucusu aynı iş kurallarını ve servisleri kullanır.

### Temel Özellikler ve İş Kuralları
* **Rol Bazlı Yetkilendirme ve Arayüz Temaları (3 Rol):**
  * **Ziyaretçi / Üye:** Klinik tanıtımı, hizmetler ve hekim vitrini, *Hakkımızda & Neredeyiz?* (Google Maps konumlu iletişim) sayfası, evcil hayvan ekleme/düzenleme, aşı karnesi görüntüleme, dinamik saat seçimiyle randevu alma ve yaklaşan randevuları iptal etme.
  * **Veteriner:** Kendisine atanan randevuları onaylama/reddetme, muayene notu girerek randevuyu tamamlama ve aşı kayıtlarını yönetme.
  * **Admin:** Klinik bilgileri, hizmetler, veteriner hekimler ve haftalık müsaitlik saatleri, üyeler (görüntüleme, askıya alma, silme), evcil hayvanlar, aşı kayıtları, tüm randevular ve hizmet bazlı ciro raporu.
* **Sahiplik Koruması:** Bir üye adres çubuğundan ID değiştirerek başka bir üyenin evcil hayvanını, aşı kaydını veya randevusunu görüntüleyemez (`403 Forbidden`). Aynı şekilde bir veteriner başka bir hekime atanmış randevu üzerinde işlem yapamaz.
* **Çift Yönlü Çakışma ve Zamansal Durum Kontrolü:** Hizmet süresi hesaba katılarak (`yeniBaşlangıç < mevcutBitiş && yeniBitiş > mevcutBaşlangıç`) hem hekimin müsaitliği/randevuları hem de aynı hayvanın başka bir hekimdeki aktif randevuları denetlenir. Başlangıç saati gelmiş veya geçmiş randevular iptal edilemez; süresi geçmiş `Bekliyor` talepleri onaylanamaz.
* **Tarihsel Veri Koruma:** Randevu oluşturulduğu anda hizmet süresi ve ücreti `Appointment` tablosuna sabitlenir. Geçmiş randevu veya aşı kaydı bulunan hizmet ve veterinerler silinmek yerine `IsActive = false` ile pasife alınır; geçmiş randevusu olan üyeler ise veritabanı bütünlüğünü korumak adına silinmek yerine `Lockout` ile askıya alınır.
* **Dinamik Saat Seçimi:** Randevu alma ekranında hizmet ve tarih seçildiğinde uygun hekim ve saat aralıkları sayfa yenilenmeden `fetch` ile REST API üzerinden çekilir.

### Kullanılan Teknolojiler
* ASP.NET Core MVC (.NET 10 LTS), C#
* SQL Server, Entity Framework Core (Code First, Migration), LINQ
* ASP.NET Core Identity (Cookie Authentication) & JWT Bearer Authentication
* ModelContextProtocol.AspNetCore (MCP C# SDK — Streamable HTTP)
* Bootstrap 5, HTML5, CSS3, JavaScript (Fetch API), jQuery Validation

---

## 2. Veritabanı Modeli (ER Diyagramı)

Veritabanı SQL Server üzerinde Entity Framework Core Code First yaklaşımıyla 9 temel tablo (`ApplicationUser`, `Clinic`, `Service`, `Veterinarian`, `VeterinarianService`, `VetAvailability`, `Pet`, `Vaccination`, `Appointment`) ve ASP.NET Core Identity tabloları ile modellenmiştir.

```mermaid
erDiagram
    ApplicationUser ||--o{ Pet : "sahip olur"
    ApplicationUser |o--o| Veterinarian : "hesap eslesmesi"
    Clinic ||--o{ Service : "sunar"
    Clinic ||--o{ Veterinarian : "calistirir"
    Veterinarian ||--o{ VeterinarianService : "verir"
    Service ||--o{ VeterinarianService : "kapsar"
    Veterinarian ||--o{ VetAvailability : "musaitlik"
    Pet ||--o{ Vaccination : "asi gecmisi"
    Veterinarian |o--o{ Vaccination : "uygular"
    Pet ||--o{ Appointment : "randevu alir"
    Veterinarian ||--o{ Appointment : "muayene eder"
    Service ||--o{ Appointment : "hizmet turu"

    ApplicationUser {
        string Id PK
        string FullName
        string Email
        datetime CreatedAt
    }

    Clinic {
        int Id PK
        string Name
        string Address
        string Phone
        string Email
        time OpeningTime
        time ClosingTime
        string Description
    }

    Service {
        int Id PK
        int ClinicId FK
        string Name
        string Description
        int DurationMinutes
        decimal Price
        bool IsActive
    }

    Veterinarian {
        int Id PK
        int ClinicId FK
        string ApplicationUserId FK
        string FullName
        string Specialty
        string Bio
        string PhotoUrl
        bool IsActive
    }

    VeterinarianService {
        int VeterinarianId PK,FK
        int ServiceId PK,FK
    }

    VetAvailability {
        int Id PK
        int VeterinarianId FK
        int DayOfWeek
        time StartTime
        time EndTime
        bool IsActive
    }

    Pet {
        int Id PK
        string OwnerId FK
        string Name
        string Species
        string Breed
        date BirthDate
        decimal WeightKg
        string PhotoUrl
        datetime CreatedAt
    }

    Vaccination {
        int Id PK
        int PetId FK
        int VeterinarianId FK
        string VaccineName
        date AdministeredDate
        date NextDueDate
        string Notes
    }

    Appointment {
        int Id PK
        int PetId FK
        int VeterinarianId FK
        int ServiceId FK
        datetime StartTime
        datetime EndTime
        int ServiceDurationMinutes
        decimal ServicePrice
        int Status
        string OwnerNotes
        string ExaminationNotes
        datetime CreatedAt
    }
```

---

## 3. Uygulama Ekran Görüntüleri

### Ana Sayfa (Ziyaretçi / Üye Görünümü)
![Ana Sayfa Üst Bölüm](docs/screenshots/anasayfa.png)
![Sunulan Hizmetler ve Veteriner Hekimler](docs/screenshots/anasayfa2.png)

### Hakkımızda ve Neredeyiz?
![Hakkımızda](docs/screenshots/hakkimizda.png)
![Neredeyiz ve Harita](docs/screenshots/neredeyiz.png)

### Üye İşlemleri (Randevu Alma ve Aşı Karnesi)
![Dinamik Saat Seçimi ile Randevu Alma](docs/screenshots/uyeRandevu.png)
![Evcil Hayvan Detayı ve Aşı Karnesi](docs/screenshots/asiKarnesi.png)

### Veteriner Arayüzü (Kırmızı Klinik Teması)
![Veteriner Ana Sayfa](docs/screenshots/vetAnasayfa.png)
![Randevu Detayı ve Muayene Bilgisi](docs/screenshots/muayeneBilgi.png)

### Admin Arayüzü (Turuncu Klinik Teması)
![Admin Ana Sayfa](docs/screenshots/adminAnasayfa.png)
![Admin Paneli ve Ciro Özeti](docs/screenshots/adminPanel.png)
![Admin Randevu Yönetimi](docs/screenshots/adminRandevu.png)

---

## 4. REST API Uçları

Tüm REST API uçları doğrudan entity yerine DTO döndürür, LINQ sorguları ile filtreleme yapar ve uygun HTTP durum kodlarını üretir.

| Metot | Uç Nokta | Yetki | Açıklama |
| :--- | :--- | :--- | :--- |
| `POST` | `/api/auth/token` | Herkese Açık | E-posta ve şifre ile JWT Bearer token üretir (askıdaki hesapta `403`) |
| `GET` | `/api/veterinarians` | Herkese Açık | Aktif veterinerleri listeler (`?serviceId=` ile filtrelenebilir) |
| `GET` | `/api/veterinarians/{id}` | Herkese Açık | Belirli bir aktif veterinerin detaylarını döner |
| `GET` | `/api/appointments/available-slots` | Herkese Açık | `serviceId`, `date` ve opsiyonel `veterinarianId` için boş saatleri listeler |
| `GET` | `/api/appointments/my` | Bearer / Cookie | Giriş yapan kullanıcının rolüne göre randevularını listeler |
| `GET` | `/api/appointments/{id}` | Bearer / Cookie | Yetkili kullanıcının randevu detayını döner (yetkisizde `403`) |
| `POST` | `/api/appointments` | Üye / Admin | Yeni randevu oluşturur (`201 Created` veya çakışmada `400 Bad Request`) |
| `GET` | `/api/vaccinations/pet/{petId}` | Bearer / Cookie | Evcil hayvanın geçmiş ve yaklaşan aşılarını döner (yetkisizde `403`) |
| `GET` | `/api/reports/services` | Admin | Hizmet türüne göre randevu sayısı ve ciro raporu (`startDate`, `endDate`) |

### Örnek İstek ve Cevaplar

#### 1) JWT Token Alma
**İstek:**
```http
POST /api/auth/token HTTP/1.1
Content-Type: application/json

{
  "email": "uye@patizim.com",
  "password": "uye123"
}
```

**Cevap (`200 OK`):**
```json
{
  "accessToken": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
  "tokenType": "Bearer",
  "expiresAtUtc": "2026-12-16T21:00:00Z",
  "email": "uye@patizim.com",
  "fullName": "Zeynep Demir",
  "roles": ["Member"]
}
```

#### 2) Uygun Saatleri Sorgulama
**İstek:**
```http
GET /api/appointments/available-slots?serviceId=1&date=2026-12-17 HTTP/1.1
```

**Cevap (`200 OK`):**
```json
[
  {
    "veterinarianId": 1,
    "veterinarianName": "Dr. Ayşe Yılmaz",
    "specialty": "Küçük Hayvan & İç Hastalıkları",
    "startTime": "2026-12-17T09:00:00",
    "endTime": "2026-12-17T09:30:00",
    "timeLabel": "09:00 - 09:30"
  }
]
```

#### 3) Evcil Hayvan Aşı Takvimi
**İstek:**
```http
GET /api/vaccinations/pet/1 HTTP/1.1
Authorization: Bearer <ACCESS_TOKEN>
```

**Cevap (`200 OK`):**
```json
{
  "petId": 1,
  "petName": "Pamuk",
  "species": "Kedi",
  "pastVaccinations": [
    {
      "id": 2,
      "vaccineName": "Karma Aşı",
      "administeredDate": "2026-01-03",
      "nextDueDate": "2026-12-23",
      "veterinarianName": "Dr. Ayşe Yılmaz",
      "notes": "Yaklaşan tekrar dozu için randevu alınmalı.",
      "isUpcoming": true
    }
  ],
  "upcomingVaccinations": [
    {
      "id": 2,
      "vaccineName": "Karma Aşı",
      "administeredDate": "2026-01-03",
      "nextDueDate": "2026-12-23",
      "veterinarianName": "Dr. Ayşe Yılmaz",
      "notes": "Yaklaşan tekrar dozu için randevu alınmalı.",
      "isUpcoming": true
    }
  ]
}
```

---

## 5. Yapay Zekâ Entegrasyonu - MCP (Model Context Protocol)

Uygulama `ModelContextProtocol.AspNetCore` paketi ile `/mcp` adresinde Streamable HTTP tabanlı bir MCP sunucusu barındırır. Uç nokta `McpBearer` yetkilendirme politikası ile korunur ve araçlar yalnızca token sahibine ait veriler üzerinde işlem yapar.

### Sunulan MCP Araçları

| Araç Adı | Tür | Parametreler | Açıklama |
| :--- | :--- | :--- | :--- |
| `uygun_saatler` | Okuma | `hizmetId`, `tarih` (`yyyy-MM-dd`), `veterinerId` *(opsiyonel)* | Seçilen hizmet ve gün için boş hekim ve saat aralıklarını döner. |
| `asi_takvimi` | Okuma | `hayvanAdi` | Token sahibine kayıtlı evcil hayvanın geçmiş ve yaklaşan aşılarını döner. |
| `randevu_olustur` | Yazma | `hayvanAdi`, `hizmetId`, `veterinerId`, `baslangicTarihSaat`, `notlar` *(opsiyonel)* | Ortak `IAppointmentService` üzerinden `Bekliyor` durumunda randevu oluşturur; çakışma veya kural ihlali varsa nedenini açıklar. |

### MCP Inspector Test Ekran Görüntüleri
![MCP Inspector Bağlantı ve Araç Listesi](docs/screenshots/mcpgoruntu.png)
![MCP Inspector Araç Çağrısı ve Çıktı](docs/screenshots/mcpgoruntu2.png)

---

## 6. Yerel Kurulum ve Çalıştırma

Bağlantı dizesi ve JWT imzalama anahtarı güvenlik gereği depoda saklanmamaktadır. Projeyi yerel ortamda çalıştırmak için:

1. Depoyu klonlayın ve **`PatIzim/`** klasörü içinde `appsettings.Development.json` dosyası oluşturun *(yerel SQL Server kurulumunuza göre `Server=.` veya `Server=(localdb)\\mssqllocaldb` kullanabilirsiniz)*:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=.;Database=PatIzimDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
  },
  "Jwt": {
    "Key": "PatIzim-Baturay-2005-OrnkJWTKey-241200053!",
    "Issuer": "PatIzim",
    "Audience": "PatIzimClients",
    "ExpireMinutes": 120
  },
}
```
2. `PatIzim` klasörüne geçip veritabanı migration'larını uygulayın *(uygulama ilk çalıştırmada da bekleyen migration ve başlangıç verilerini otomatik yükler)*:
```bash
cd PatIzim
dotnet ef database update
dotnet run
```

### Varsayılan Test Hesapları
* **Admin:** `b241200053@sakarya.edu.tr` veya `b241200053@ogr.sakarya.edu.tr` / `sau`
* **Veteriner:** `dr.ayse@patizim.com` / `vet123`
* **Üye:** `uye@patizim.com` / `uye123`