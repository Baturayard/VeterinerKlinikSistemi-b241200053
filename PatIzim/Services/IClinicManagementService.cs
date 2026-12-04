using PatIzim.DTOs;

namespace PatIzim.Services;

public interface IClinicManagementService
{
    Task<ServiceResult> DeleteOrDeactivateServiceAsync(int serviceId);
    Task<ServiceResult> DeleteOrDeactivateVeterinarianAsync(int veterinarianId);
    Task<List<VeterinarianDto>> GetActiveVeterinariansAsync(int? serviceId = null);
    Task<List<ServiceReportDto>> GetServiceRevenueReportAsync(DateOnly? startDate = null, DateOnly? endDate = null);
}