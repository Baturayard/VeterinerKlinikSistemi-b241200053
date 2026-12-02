using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PatIzim.Models.Entities;

public class Service
{
    public int Id { get; set; }

    public int ClinicId { get; set; }

    [Required]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [StringLength(400)]
    public string? Description { get; set; }

    [Range(5, 480)]
    public int DurationMinutes { get; set; }

    [Range(0, 100000)]
    [Column(TypeName = "decimal(10,2)")]
    public decimal Price { get; set; }

    // Geçmiş randevusu olan hizmet silinmek yerine pasife alınır
    public bool IsActive { get; set; } = true;

    // Navigation properties
    public Clinic? Clinic { get; set; }
    public ICollection<VeterinarianService> VeterinarianServices { get; set; } = new List<VeterinarianService>();
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}
