using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace PatIzim.Models.Entities;

public class ApplicationUser : IdentityUser
{
    [Required]
    [StringLength(100)]
    public string FullName { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public ICollection<Pet> Pets { get; set; } = new List<Pet>();
    public Veterinarian? VeterinarianProfile { get; set; }
}
