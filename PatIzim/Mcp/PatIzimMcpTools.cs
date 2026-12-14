using System.ComponentModel;
using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using PatIzim.Data;
using PatIzim.DTOs;
using PatIzim.Services;

namespace PatIzim.Mcp;

[McpServerToolType]
public class PatIzimMcpTools
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly ApplicationDbContext _context;
    private readonly IAppointmentService _appointmentService;
    private readonly IVaccinationService _vaccinationService;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public PatIzimMcpTools(
        ApplicationDbContext context,
        IAppointmentService appointmentService,
        IVaccinationService vaccinationService,
        IHttpContextAccessor httpContextAccessor)
    {
        _context = context;
        _appointmentService = appointmentService;
        _vaccinationService = vaccinationService;
        _httpContextAccessor = httpContextAccessor;
    }

    private string? GetCurrentUserId() =>
        _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);

    [McpServerTool(Name = "uygun_saatler")] //hizmet ve tarih için boş olan aralıklar
    [Description("Belirli bir hizmet ve tarih için boş olan veteriner hekim ve randevu saatlerini listeler.")]
    public async Task<string> GetAvailableSlotsAsync(
        [Description("Hizmet kimliği (ör. 1: Genel Muayene, 2: Karma Aşı)")] int hizmetId,
        [Description("Randevu tarihi (yyyy-MM-dd formatında, ör. 2026-12-15)")] string tarih,
        [Description("İsteğe bağlı veteriner hekim kimliği")] int? veterinerId = null)
    {
        if (hizmetId <= 0)
            return Serialize(new { basarili = false, mesaj = "Geçerli bir hizmetId girilmelidir." });

        if (!DateOnly.TryParseExact(tarih, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
            return Serialize(new { basarili = false, mesaj = "Tarih formatı yyyy-MM-dd olmalıdır (ör. 2026-12-15)." });

        var slots = await _appointmentService.GetAvailableSlotsAsync(hizmetId, parsedDate, veterinerId);

        return Serialize(new
        {
            basarili = true,
            hizmetId,
            tarih = parsedDate.ToString("yyyy-MM-dd"),
            uygunSaatSayisi = slots.Count,
            saatler = slots.Select(s => new
            {
                veterinerId = s.VeterinarianId,
                veteriner = s.VeterinarianName,
                uzmanlik = s.Specialty,
                baslangic = s.StartTime.ToString("yyyy-MM-dd HH:mm"),
                bitis = s.EndTime.ToString("yyyy-MM-dd HH:mm"),
                aralik = s.TimeLabel
            })
        });
    }

    [McpServerTool(Name = "asi_takvimi")] //Evcil hayvanin gecmis ve yaklasan asilari
    [Description("Giriş yapmış kullanıcının belirttiği evcil hayvanının geçmiş ve yaklaşan aşı takvimini döner.")]
    public async Task<string> GetVaccinationScheduleAsync(
        [Description("Kullanıcıya ait evcil hayvanın adı (ör. Pamuk)")] string hayvanAdi)
    {
        var currentUserId = GetCurrentUserId();
        if (string.IsNullOrEmpty(currentUserId))
            return Serialize(new { basarili = false, mesaj = "Kimlik doğrulaması başarısız." });

        var result = await _vaccinationService.GetPetVaccinationScheduleByNameAsync(hayvanAdi, currentUserId);
        if (!result.Succeeded || result.Data is null)
            return Serialize(new { basarili = false, mesaj = result.Message });

        return Serialize(new
        {
            basarili = true,
            evcilHayvan = result.Data.PetName,
            tur = result.Data.Species,
            yaklasanAsilar = result.Data.UpcomingVaccinations.Select(v => new
            {
                asiAdi = v.VaccineName,
                sonrakiDozTarihi = v.NextDueDate?.ToString("yyyy-MM-dd"),
                yapildigiTarih = v.AdministeredDate.ToString("yyyy-MM-dd"),
                veteriner = v.VeterinarianName,
                notlar = v.Notes
            }),
            gecmisAsilar = result.Data.PastVaccinations.Select(v => new
            {
                asiAdi = v.VaccineName,
                yapildigiTarih = v.AdministeredDate.ToString("yyyy-MM-dd"),
                sonrakiDozTarihi = v.NextDueDate?.ToString("yyyy-MM-dd"),
                veteriner = v.VeterinarianName,
                notlar = v.Notes
            })
        });
    }

    [McpServerTool(Name = "randevu_olustur")] //Bekliyor durumu randevusu oluşturur.
    [Description("Giriş yapmış kullanıcının evcil hayvanı için 'Bekliyor' durumunda randevu oluşturur; çakışma veya kural ihlali varsa nedenini açıklar.")]
    public async Task<string> CreateAppointmentAsync(
        [Description("Kullanıcıya ait evcil hayvanın adı (ör. Pamuk)")] string hayvanAdi,
        [Description("Hizmet kimliği (ör. 1)")] int hizmetId,
        [Description("Veteriner hekim kimliği (ör. 1)")] int veterinerId,
        [Description("Başlangıç tarih ve saati (yyyy-MM-dd HH:mm veya yyyy-MM-ddTHH:mm, ör. 2026-12-15 10:00)")] string baslangicTarihSaat,
        [Description("Hayvan sahibinin hekime iletmek istediği not (isteğe bağlı)")] string? notlar = null)
    {
        var currentUserId = GetCurrentUserId();
        if (string.IsNullOrEmpty(currentUserId))
            return Serialize(new { basarili = false, mesaj = "Kimlik doğrulaması başarısız." });

        if (string.IsNullOrWhiteSpace(hayvanAdi))
            return Serialize(new { basarili = false, mesaj = "Evcil hayvan adı boş olamaz." });

        if (!DateTime.TryParse(baslangicTarihSaat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var startTime)
            && !DateTime.TryParse(baslangicTarihSaat, out startTime))
        {
            return Serialize(new { basarili = false, mesaj = "Geçersiz tarih/saat formatı. Örnek: 2026-12-15 10:00" });
        }

        var normalizedName = hayvanAdi.Trim().ToLower();
        var pet = await _context.Pets
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.OwnerId == currentUserId && p.Name.ToLower() == normalizedName);

        if (pet is null)
            return Serialize(new { basarili = false, mesaj = $"Hesabınıza kayıtlı '{hayvanAdi}' isimli bir evcil hayvan bulunamadı." });

        var request = new CreateAppointmentRequest
        {
            PetId = pet.Id,
            ServiceId = hizmetId,
            VeterinarianId = veterinerId,
            StartTime = startTime,
            OwnerNotes = notlar
        };

        var result = await _appointmentService.CreateAppointmentAsync(request, currentUserId, isAdmin: false);
        if (!result.Succeeded || result.Data is null)
            return Serialize(new { basarili = false, mesaj = result.Message });

        return Serialize(new
        {
            basarili = true,
            mesaj = result.Message,
            randevu = new
            {
                id = result.Data.Id,
                evcilHayvan = result.Data.PetName,
                hizmet = result.Data.ServiceName,
                veteriner = result.Data.VeterinarianName,
                baslangic = result.Data.StartTime.ToString("yyyy-MM-dd HH:mm"),
                bitis = result.Data.EndTime.ToString("yyyy-MM-dd HH:mm"),
                sureDakika = result.Data.ServiceDurationMinutes,
                ucretTL = result.Data.ServicePrice,
                durum = "Bekliyor"
            }
        });
    }

    private static string Serialize(object payload) =>
        JsonSerializer.Serialize(payload, JsonOptions);
}