using PatIzim.DTOs;

namespace PatIzim.Services;

public interface IVaccinationService
{
    Task<ServiceResult<PetVaccinationSummaryDto>> GetPetVaccinationScheduleAsync(int petId, string currentUserId, bool isAdminOrVet);
    Task<ServiceResult<PetVaccinationSummaryDto>> GetPetVaccinationScheduleByNameAsync(string petName, string ownerId);
}