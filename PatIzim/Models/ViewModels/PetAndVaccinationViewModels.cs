using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using PatIzim.DTOs;
using PatIzim.Models.Entities;

namespace PatIzim.Models.ViewModels;

public class PetFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Evcil hayvan adı zorunludur.")]
    [StringLength(80, ErrorMessage = "Ad en fazla 80 karakter olabilir.")]
    [Display(Name = "Adı")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tür bilgisi zorunludur.")]
    [StringLength(50)]
    [Display(Name = "Tür (Kedi, Köpek, Kuş vb.)")]
    public string Species { get; set; } = string.Empty;

    [StringLength(80)]
    [Display(Name = "Irk")]
    public string? Breed { get; set; }

    [Display(Name = "Doğum Tarihi")]
    public DateOnly? BirthDate { get; set; }

    [Required(ErrorMessage = "Kilo zorunludur.")]
    [Range(0.01, 200, ErrorMessage = "Kilo 0.01 ile 200 kg arasında olmalıdır.")]
    [Display(Name = "Kilo (kg)")]
    public decimal WeightKg { get; set; }

    [Display(Name = "Fotoğraf (İsteğe Bağlı - JPG/PNG/WEBP, maks. 2 MB)")]
    public IFormFile? Photo { get; set; }

    public string? ExistingPhotoUrl { get; set; }
}

public class PetDetailsViewModel
{
    public Pet Pet { get; set; } = null!;
    public PetVaccinationSummaryDto VaccinationSummary { get; set; } = new();
    public List<Appointment> Appointments { get; set; } = new();
    public bool CanManageVaccinations { get; set; }
}

public class VaccinationFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Evcil hayvan seçimi zorunludur.")]
    [Display(Name = "Evcil Hayvan")]
    public int PetId { get; set; }

    [Display(Name = "Uygulayan Veteriner (İsteğe Bağlı)")]
    public int? VeterinarianId { get; set; }

    [Required(ErrorMessage = "Aşı adı zorunludur.")]
    [StringLength(120)]
    [Display(Name = "Aşı Adı")]
    public string VaccineName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Uygulama tarihi zorunludur.")]
    [Display(Name = "Yapıldığı Tarih")]
    public DateOnly AdministeredDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [Display(Name = "Bir Sonraki Doz Tarihi")]
    public DateOnly? NextDueDate { get; set; }

    [StringLength(400)]
    [Display(Name = "Notlar")]
    public string? Notes { get; set; }

    public List<SelectListItem> PetOptions { get; set; } = new();
    public List<SelectListItem> VeterinarianOptions { get; set; } = new();
}