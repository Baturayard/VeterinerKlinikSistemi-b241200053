namespace PatIzim.DTOs;

public class VeterinarianDto
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Specialty { get; set; } = string.Empty;
    public string? Bio { get; set; }
    public bool IsActive { get; set; }
    public List<string> Services { get; set; } = new();
}

public class VaccinationDto
{
    public int Id { get; set; }
    public string VaccineName { get; set; } = string.Empty;
    public DateOnly AdministeredDate { get; set; }
    public DateOnly? NextDueDate { get; set; }
    public string? VeterinarianName { get; set; }
    public string? Notes { get; set; }
    public bool IsUpcoming { get; set; }
}

public class PetVaccinationSummaryDto
{
    public int PetId { get; set; }
    public string PetName { get; set; } = string.Empty;
    public string Species { get; set; } = string.Empty;
    public List<VaccinationDto> PastVaccinations { get; set; } = new();
    public List<VaccinationDto> UpcomingVaccinations { get; set; } = new();
}

public class ServiceReportDto
{
    public int ServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public int AppointmentCount { get; set; }
    public int CompletedCount { get; set; }
    public decimal TotalRevenue { get; set; }
}