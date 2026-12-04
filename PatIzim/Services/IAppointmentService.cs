using PatIzim.DTOs;

namespace PatIzim.Services;

public interface IAppointmentService
{
    Task<List<AvailableSlotDto>> GetAvailableSlotsAsync(int serviceId, DateOnly date, int? veterinarianId = null);
    Task<ServiceResult<AppointmentDto>> CreateAppointmentAsync(CreateAppointmentRequest request, string currentUserId, bool isAdmin = false);
    Task<ServiceResult> ApproveOrRejectAsync(int appointmentId, bool approve, string currentUserId, bool isAdmin);
    Task<ServiceResult> CompleteAppointmentAsync(int appointmentId, string examinationNotes, string currentUserId, bool isAdmin);
    Task<ServiceResult> CancelAppointmentAsync(int appointmentId, string currentUserId, bool isAdmin);
    Task<List<AppointmentDto>> GetAppointmentsForUserAsync(string currentUserId, string role);
}