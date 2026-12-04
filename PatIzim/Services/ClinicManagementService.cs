using Microsoft.EntityFrameworkCore;
using PatIzim.Data;
using PatIzim.DTOs;
using PatIzim.Models.Entities;

namespace PatIzim.Services;

public class ClinicManagementService : IClinicManagementService
{
    private readonly ApplicationDbContext _context;

    public ClinicManagementService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<ServiceResult> DeleteOrDeactivateServiceAsync(int serviceId)
    {
        var service = await _context.Services.FindAsync(serviceId);
        if (service is null)
            return ServiceResult.Fail("Hizmet bulunamadı.");

        var hasAppointments = await _context.Appointments.AnyAsync(a => a.ServiceId == serviceId);
        if (hasAppointments)
        {
            service.IsActive = false;
            await _context.SaveChangesAsync();
            return ServiceResult.Ok("Geçmiş randevu kaydı bulunduğu için hizmet silinmedi, pasife alındı.");
        }

        var links = await _context.VeterinarianServices
            .Where(vs => vs.ServiceId == serviceId)
            .ToListAsync();

        _context.VeterinarianServices.RemoveRange(links);
        _context.Services.Remove(service);
        await _context.SaveChangesAsync();

        return ServiceResult.Ok("Hizmet kalıcı olarak silindi.");
    }

    public async Task<ServiceResult> DeleteOrDeactivateVeterinarianAsync(int veterinarianId)
    {
        var vet = await _context.Veterinarians.FindAsync(veterinarianId);
        if (vet is null)
            return ServiceResult.Fail("Veteriner hekim bulunamadı.");

        var hasHistory = await _context.Appointments.AnyAsync(a => a.VeterinarianId == veterinarianId)
            || await _context.Vaccinations.AnyAsync(v => v.VeterinarianId == veterinarianId);

        if (hasHistory)
        {
            vet.IsActive = false;
            await _context.SaveChangesAsync();
            return ServiceResult.Ok("Geçmiş randevu veya aşı kaydı bulunduğu için hekim silinmedi, pasife alındı.");
        }

        var links = await _context.VeterinarianServices
            .Where(vs => vs.VeterinarianId == veterinarianId)
            .ToListAsync();

        _context.VeterinarianServices.RemoveRange(links);
        _context.Veterinarians.Remove(vet);
        await _context.SaveChangesAsync();

        return ServiceResult.Ok("Veteriner hekim hesabı kalıcı olarak silindi.");
    }

    public async Task<List<VeterinarianDto>> GetActiveVeterinariansAsync(int? serviceId = null)
    {
        var query = _context.Veterinarians
            .AsNoTracking()
            .Where(v => v.IsActive)
            .Include(v => v.VeterinarianServices)
                .ThenInclude(vs => vs.Service)
            .AsQueryable();

        if (serviceId.HasValue)
            query = query.Where(v => v.VeterinarianServices.Any(vs => vs.ServiceId == serviceId.Value));

        return await query
            .OrderBy(v => v.FullName)
            .Select(v => new VeterinarianDto
            {
                Id = v.Id,
                FullName = v.FullName,
                Specialty = v.Specialty,
                Bio = v.Bio,
                IsActive = v.IsActive,
                Services = v.VeterinarianServices
                    .Where(vs => vs.Service != null && vs.Service.IsActive)
                    .Select(vs => vs.Service!.Name)
                    .ToList()
            })
            .ToListAsync();
    }

    public async Task<List<ServiceReportDto>> GetServiceRevenueReportAsync(DateOnly? startDate = null, DateOnly? endDate = null)
    {
        var query = _context.Appointments
            .AsNoTracking()
            .Where(a => a.Status != AppointmentStatus.Rejected && a.Status != AppointmentStatus.Cancelled)
            .AsQueryable();

        if (startDate.HasValue)
        {
            var start = startDate.Value.ToDateTime(TimeOnly.MinValue);
            query = query.Where(a => a.StartTime >= start);
        }

        if (endDate.HasValue)
        {
            var end = endDate.Value.ToDateTime(TimeOnly.MinValue).AddDays(1);
            query = query.Where(a => a.StartTime < end);
        }

        return await query
            .GroupBy(a => new { a.ServiceId, ServiceName = a.Service!.Name })
            .Select(g => new ServiceReportDto
            {
                ServiceId = g.Key.ServiceId,
                ServiceName = g.Key.ServiceName,
                AppointmentCount = g.Count(),
                CompletedCount = g.Count(a => a.Status == AppointmentStatus.Completed),
                TotalRevenue = g.Sum(a => a.ServicePrice)
            })
            .OrderByDescending(r => r.TotalRevenue)
            .ToListAsync();
    }
}