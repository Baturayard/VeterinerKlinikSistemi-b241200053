using System.ComponentModel.DataAnnotations;

namespace PatIzim.Models.Entities;

public class Vaccination
{
    public int Id { get; set; }

    public int PetId { get; set; }

    // Aşıyı uygulayan hekim (opsiyonel; varsa hekim silme korumasında kontrol edilir)
    public int? VeterinarianId { get; set; }

    [Required]
    [StringLength(120)]
    public string VaccineName { get; set; } = string.Empty;

    public DateOnly AdministeredDate { get; set; }

    public DateOnly? NextDueDate { get; set; }

    [StringLength(400)]
    public string? Notes { get; set; }

    // Navigation properties
    public Pet? Pet { get; set; }
    public Veterinarian? Veterinarian { get; set; }
}