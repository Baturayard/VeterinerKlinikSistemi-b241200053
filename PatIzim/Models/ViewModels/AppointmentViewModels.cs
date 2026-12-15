using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using PatIzim.DTOs;
using PatIzim.Models.Entities;

namespace PatIzim.Models.ViewModels;

public class AppointmentListViewModel
{
    public AppointmentStatus? SelectedStatus { get; set; }
    public List<AppointmentDto> Appointments { get; set; } = new();
}

public class CreateAppointmentViewModel
{
    [Required(ErrorMessage = "Lütfen bir evcil hayvan seçiniz.")]
    [Display(Name = "Evcil Hayvan")]
    public int? PetId { get; set; }

    [Required(ErrorMessage = "Lütfen bir hizmet seçiniz.")]
    [Display(Name = "Hizmet")]
    public int? ServiceId { get; set; }

    [Required(ErrorMessage = "Lütfen bir tarih seçiniz.")]
    [Display(Name = "Randevu Tarihi")]
    public DateOnly Date { get; set; } = GetDefaultAppointmentDate();

    [Display(Name = "Veteriner Hekim Filtresi (İsteğe Bağlı)")]
    public int? FilterVeterinarianId { get; set; }

    [Required(ErrorMessage = "Lütfen uygun saatlerden birini seçiniz.")]
    public int? VeterinarianId { get; set; }

    [Required(ErrorMessage = "Lütfen uygun saatlerden birini seçiniz.")]
    public DateTime? StartTime { get; set; }

    [StringLength(500, ErrorMessage = "Not en fazla 500 karakter olabilir.")]
    [Display(Name = "Hayvan Sahibi Notu (İsteğe Bağlı)")]
    public string? OwnerNotes { get; set; }

    public List<SelectListItem> PetOptions { get; set; } = new();
    public List<SelectListItem> ServiceOptions { get; set; } = new();
    public List<SelectListItem> VeterinarianOptions { get; set; } = new();

    private static DateOnly GetDefaultAppointmentDate()
    {
        var date = DateOnly.FromDateTime(DateTime.Today.AddDays(1));
        while (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            date = date.AddDays(1);
        return date;
    }
}

public class AppointmentDetailsViewModel
{
    public Appointment Appointment { get; set; } = null!;
    public bool CanApprove { get; set; }
    public bool CanReject { get; set; }
    public bool CanComplete { get; set; }
    public bool CanCancel { get; set; }
    public bool CanDelete { get; set; }
    public bool IsExpiredPending { get; set; }
}

public static class AppointmentStatusHelper
{
    public static string ToTurkish(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Pending => "Bekliyor",
        AppointmentStatus.Approved => "Onaylandı",
        AppointmentStatus.Rejected => "Reddedildi",
        AppointmentStatus.Completed => "Tamamlandı",
        AppointmentStatus.Cancelled => "İptal Edildi",
        _ => status.ToString()
    };

    public static string ToBadgeClass(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Pending => "bg-warning text-dark",
        AppointmentStatus.Approved => "bg-primary",
        AppointmentStatus.Rejected => "bg-danger",
        AppointmentStatus.Completed => "bg-success",
        AppointmentStatus.Cancelled => "bg-secondary",
        _ => "bg-light text-dark"
    };
}