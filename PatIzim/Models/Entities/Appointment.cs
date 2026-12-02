using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PatIzim.Models.Entities;

public class Appointment
{
    public int Id { get; set; }

    public int PetId { get; set; }
    public int VeterinarianId { get; set; }
    public int ServiceId { get; set; }

    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }

    // Randevu anındaki hizmet süresi ve ücreti burada sabitlenir
    public int ServiceDurationMinutes { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal ServicePrice { get; set; }

    public AppointmentStatus Status { get; set; } = AppointmentStatus.Pending;

    [StringLength(500)]
    public string? OwnerNotes { get; set; }

    // Tamamlanan randevular için hekimin girdiği muayene notu
    [StringLength(1000)]
    public string? ExaminationNotes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public Pet? Pet { get; set; }
    public Veterinarian? Veterinarian { get; set; }
    public Service? Service { get; set; }
}