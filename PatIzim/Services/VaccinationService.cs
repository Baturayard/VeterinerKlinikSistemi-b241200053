using Microsoft.EntityFrameworkCore;
using PatIzim.Data;
using PatIzim.DTOs;
using PatIzim.Models.Entities;

namespace PatIzim.Services;

public class VaccinationService : IVaccinationService
{
    private readonly ApplicationDbContext _context;

    public VaccinationService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<ServiceResult<PetVaccinationSummaryDto>> GetPetVaccinationScheduleAsync(
        int petId,
        string currentUserId,
        bool isAdminOrVet)
    {
        var pet = await _context.Pets
            .AsNoTracking()
            .Include(p => p.Vaccinations)
                .ThenInclude(v => v.Veterinarian)
            .FirstOrDefaultAsync(p => p.Id == petId);

        if (pet is null)
            return ServiceResult<PetVaccinationSummaryDto>.Fail("Evcil hayvan bulunamadı.");

        if (!isAdminOrVet && pet.OwnerId != currentUserId)
            return ServiceResult<PetVaccinationSummaryDto>.Fail("Bu evcil hayvanın aşı kayıtlarını görüntüleme yetkiniz yok.");

        return ServiceResult<PetVaccinationSummaryDto>.Ok(BuildSummary(pet));
    }

    public async Task<ServiceResult<PetVaccinationSummaryDto>> GetPetVaccinationScheduleByNameAsync(
        string petName,
        string ownerId)
    {
        if (string.IsNullOrWhiteSpace(petName))
            return ServiceResult<PetVaccinationSummaryDto>.Fail("Evcil hayvan adı boş olamaz.");

        var normalized = petName.Trim().ToLower();

        var pet = await _context.Pets
            .AsNoTracking()
            .Include(p => p.Vaccinations)
                .ThenInclude(v => v.Veterinarian)
            .FirstOrDefaultAsync(p => p.OwnerId == ownerId && p.Name.ToLower() == normalized);

        if (pet is null)
            return ServiceResult<PetVaccinationSummaryDto>.Fail($"Sahip olduğunuz '{petName}' isimli bir evcil hayvan bulunamadı.");

        return ServiceResult<PetVaccinationSummaryDto>.Ok(BuildSummary(pet));
    }

    private static PetVaccinationSummaryDto BuildSummary(Pet pet)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);

        var items = pet.Vaccinations
            .OrderByDescending(v => v.AdministeredDate)
            .Select(v => new VaccinationDto
            {
                Id = v.Id,
                VaccineName = v.VaccineName,
                AdministeredDate = v.AdministeredDate,
                NextDueDate = v.NextDueDate,
                VeterinarianName = v.Veterinarian?.FullName,
                Notes = v.Notes,
                IsUpcoming = v.NextDueDate.HasValue && v.NextDueDate.Value >= today
            })
            .ToList();

        return new PetVaccinationSummaryDto
        {
            PetId = pet.Id,
            PetName = pet.Name,
            Species = pet.Species,
            PastVaccinations = items,
            UpcomingVaccinations = items
                .Where(v => v.IsUpcoming)
                .OrderBy(v => v.NextDueDate)
                .ToList()
        };
    }
}