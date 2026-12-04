using PatIzim.Models.Entities;

namespace PatIzim.DTOs;

public class AvailableSlotDto
{
    public int VeterinarianId { get; set; }
    public string VeterinarianName { get; set; } = string.Empty;
    public string Specialty { get; set; } = string.Empty;
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public string TimeLabel => $"{StartTime:HH:mm} - {EndTime:HH:mm}";
}

public class CreateAppointmentRequest
{
    public int PetId { get; set; }
    public int VeterinarianId { get; set; }
    public int ServiceId { get; set; }
    public DateTime StartTime { get; set; }
    public string? OwnerNotes { get; set; }
}

public class AppointmentDto
{
    public int Id { get; set; }
    public int PetId { get; set; }
    public string PetName { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public int VeterinarianId { get; set; }
    public string VeterinarianName { get; set; } = string.Empty;
    public int ServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public int ServiceDurationMinutes { get; set; }
    public decimal ServicePrice { get; set; }
    public AppointmentStatus Status { get; set; }
    public string? OwnerNotes { get; set; }
    public string? ExaminationNotes { get; set; }
}