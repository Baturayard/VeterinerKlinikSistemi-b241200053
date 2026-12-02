using System.ComponentModel.DataAnnotations;

namespace PatIzim.Models.Entities;

public class Veterinarian
{
    public int Id { get; set; }

    public int ClinicId { get; set; }

    // Veteriner rolündeki kullanıcı hesabıyla eşleşme (kendi randevularını yönetmesi için)
    public string? ApplicationUserId { get; set; }

    [Required]
    [StringLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [StringLength(150)]
    public string Specialty { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Bio { get; set; }

    [StringLength(300)]
    public string? PhotoUrl { get; set; }

    // Geçmiş randevu/aşı kaydı olan hekim silinmek yerine pasife alınır
    public bool IsActive { get; set; } = true;

    // Navigation properties
    public Clinic? Clinic { get; set; }
    public ApplicationUser? ApplicationUser { get; set; }
    public ICollection<VeterinarianService> VeterinarianServices { get; set; } = new List<VeterinarianService>();
    public ICollection<VetAvailability> Availabilities { get; set; } = new List<VetAvailability>();
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
    public ICollection<Vaccination> Vaccinations { get; set; } = new List<Vaccination>();
}