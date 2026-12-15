using Microsoft.EntityFrameworkCore;
using PatIzim.Data;
using PatIzim.DTOs;
using PatIzim.Models.Entities;

namespace PatIzim.Services;

public class AppointmentService : IAppointmentService
{
    private const int SlotStepMinutes = 30;
    private readonly ApplicationDbContext _context;

    public AppointmentService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<AvailableSlotDto>> GetAvailableSlotsAsync(int serviceId, DateOnly date, int? veterinarianId = null)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (date < today)
            return new List<AvailableSlotDto>();

        var service = await _context.Services
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == serviceId && s.IsActive);

        if (service is null)
            return new List<AvailableSlotDto>();

        var vetQuery = _context.Veterinarians
            .AsNoTracking()
            .Where(v => v.IsActive && v.VeterinarianServices.Any(vs => vs.ServiceId == serviceId))
            .Include(v => v.Availabilities.Where(a => a.IsActive && a.DayOfWeek == date.DayOfWeek))
            .AsQueryable();

        if (veterinarianId.HasValue)
            vetQuery = vetQuery.Where(v => v.Id == veterinarianId.Value);

        var vets = await vetQuery.ToListAsync();
        if (vets.Count == 0)
            return new List<AvailableSlotDto>();

        var vetIds = vets.Select(v => v.Id).ToList();
        var dayStart = date.ToDateTime(TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);

        var existingAppointments = await _context.Appointments
            .AsNoTracking()
            .Where(a => vetIds.Contains(a.VeterinarianId)
                && a.StartTime >= dayStart
                && a.StartTime < dayEnd
                && a.Status != AppointmentStatus.Rejected
                && a.Status != AppointmentStatus.Cancelled)
            .Select(a => new { a.VeterinarianId, a.StartTime, a.EndTime })
            .ToListAsync();

        var now = DateTime.Now;
        var slots = new List<AvailableSlotDto>();

        foreach (var vet in vets)
        {
            var vetAppointments = existingAppointments
                .Where(a => a.VeterinarianId == vet.Id)
                .ToList();

            foreach (var availability in vet.Availabilities.OrderBy(a => a.StartTime))
            {
                var blockStart = date.ToDateTime(availability.StartTime);
                var blockEnd = date.ToDateTime(availability.EndTime);

                for (var slotStart = blockStart;
                     slotStart.AddMinutes(service.DurationMinutes) <= blockEnd;
                     slotStart = slotStart.AddMinutes(SlotStepMinutes))
                {
                    if (slotStart <= now)
                        continue;

                    var slotEnd = slotStart.AddMinutes(service.DurationMinutes);

                    var hasConflict = vetAppointments.Any(a =>
                        slotStart < a.EndTime && slotEnd > a.StartTime);

                    if (!hasConflict)
                    {
                        slots.Add(new AvailableSlotDto
                        {
                            VeterinarianId = vet.Id,
                            VeterinarianName = vet.FullName,
                            Specialty = vet.Specialty,
                            StartTime = slotStart,
                            EndTime = slotEnd
                        });
                    }
                }
            }
        }

        return slots
            .OrderBy(s => s.StartTime)
            .ThenBy(s => s.VeterinarianName)
            .ToList();
    }

    public async Task<ServiceResult<AppointmentDto>> CreateAppointmentAsync(
        CreateAppointmentRequest request,
        string currentUserId,
        bool isAdmin = false)
    {
        if (request.StartTime <= DateTime.Now)
            return ServiceResult<AppointmentDto>.Fail("Geçmiş bir tarih veya saat için randevu oluşturulamaz.");

        var pet = await _context.Pets
            .Include(p => p.Owner)
            .FirstOrDefaultAsync(p => p.Id == request.PetId);

        if (pet is null)
            return ServiceResult<AppointmentDto>.Fail("Seçilen evcil hayvan bulunamadı.");

        if (!isAdmin && pet.OwnerId != currentUserId)
            return ServiceResult<AppointmentDto>.Fail("Yalnızca kendi evcil hayvanlarınız için randevu oluşturabilirsiniz.");

        var service = await _context.Services
            .FirstOrDefaultAsync(s => s.Id == request.ServiceId && s.IsActive);

        if (service is null)
            return ServiceResult<AppointmentDto>.Fail("Seçilen hizmet bulunamadı veya aktif değil.");

        var vet = await _context.Veterinarians
            .FirstOrDefaultAsync(v => v.Id == request.VeterinarianId && v.IsActive);

        if (vet is null)
            return ServiceResult<AppointmentDto>.Fail("Seçilen veteriner hekim bulunamadı veya aktif değil.");

        var vetOffersService = await _context.VeterinarianServices
            .AnyAsync(vs => vs.VeterinarianId == vet.Id && vs.ServiceId == service.Id);

        if (!vetOffersService)
            return ServiceResult<AppointmentDto>.Fail($"{vet.FullName}, '{service.Name}' hizmetini vermemektedir.");

        var endTime = request.StartTime.AddMinutes(service.DurationMinutes);

        if (DateOnly.FromDateTime(request.StartTime) != DateOnly.FromDateTime(endTime))
            return ServiceResult<AppointmentDto>.Fail("Randevu bitiş saati gün sınırını aşamaz.");

        var reqStart = TimeOnly.FromDateTime(request.StartTime);
        var reqEnd = TimeOnly.FromDateTime(endTime);
        var dayOfWeek = request.StartTime.DayOfWeek;

        var isWithinAvailability = await _context.VetAvailabilities.AnyAsync(a =>
            a.VeterinarianId == vet.Id
            && a.IsActive
            && a.DayOfWeek == dayOfWeek
            && a.StartTime <= reqStart
            && a.EndTime >= reqEnd);

        if (!isWithinAvailability)
            return ServiceResult<AppointmentDto>.Fail($"{vet.FullName} seçilen gün ve saat aralığında müsait değildir.");

        var vetConflict = await _context.Appointments.AnyAsync(a =>
            a.VeterinarianId == vet.Id
            && a.Status != AppointmentStatus.Rejected
            && a.Status != AppointmentStatus.Cancelled
            && request.StartTime < a.EndTime
            && endTime > a.StartTime);

        if (vetConflict)
            return ServiceResult<AppointmentDto>.Fail($"{vet.FullName} için {request.StartTime:HH:mm} - {endTime:HH:mm} aralığında başka bir randevu bulunmaktadır.");

        var petConflict = await _context.Appointments.AnyAsync(a =>
            a.PetId == pet.Id
            && a.Status != AppointmentStatus.Rejected
            && a.Status != AppointmentStatus.Cancelled
            && request.StartTime < a.EndTime
            && endTime > a.StartTime);

        if (petConflict)
            return ServiceResult<AppointmentDto>.Fail($"{pet.Name} için aynı saat aralığında başka bir aktif randevu bulunmaktadır.");

        var appointment = new Appointment
        {
            PetId = pet.Id,
            VeterinarianId = vet.Id,
            ServiceId = service.Id,
            StartTime = request.StartTime,
            EndTime = endTime,
            ServiceDurationMinutes = service.DurationMinutes,
            ServicePrice = service.Price,
            Status = AppointmentStatus.Pending,
            OwnerNotes = request.OwnerNotes?.Trim()
        };

        _context.Appointments.Add(appointment);
        await _context.SaveChangesAsync();

        var dto = new AppointmentDto
        {
            Id = appointment.Id,
            PetId = pet.Id,
            PetName = pet.Name,
            OwnerId = pet.OwnerId,
            OwnerName = pet.Owner?.FullName ?? string.Empty,
            VeterinarianId = vet.Id,
            VeterinarianName = vet.FullName,
            ServiceId = service.Id,
            ServiceName = service.Name,
            StartTime = appointment.StartTime,
            EndTime = appointment.EndTime,
            ServiceDurationMinutes = appointment.ServiceDurationMinutes,
            ServicePrice = appointment.ServicePrice,
            Status = appointment.Status,
            OwnerNotes = appointment.OwnerNotes
        };

        return ServiceResult<AppointmentDto>.Ok(dto, "Randevu talebiniz oluşturuldu ve onay bekliyor.");
    }

    public async Task<ServiceResult> ApproveOrRejectAsync(int appointmentId, bool approve, string currentUserId, bool isAdmin)
    {
        var appointment = await _context.Appointments
            .Include(a => a.Veterinarian)
            .FirstOrDefaultAsync(a => a.Id == appointmentId);

        if (appointment is null)
            return ServiceResult.Fail("Randevu bulunamadı.");

        if (!isAdmin && appointment.Veterinarian?.ApplicationUserId != currentUserId)
            return ServiceResult.Fail("Bu randevu üzerinde işlem yapma yetkiniz yok.");

        if (appointment.Status != AppointmentStatus.Pending)
            return ServiceResult.Fail("Yalnızca 'Bekliyor' durumundaki randevular onaylanabilir veya reddedilebilir.");

        if (approve && appointment.StartTime <= DateTime.Now)
            return ServiceResult.Fail("Başlangıç saati geçmiş bir randevu onaylanamaz.");

        appointment.Status = approve ? AppointmentStatus.Approved : AppointmentStatus.Rejected;
        await _context.SaveChangesAsync();

        return ServiceResult.Ok(approve ? "Randevu onaylandı." : "Randevu reddedildi.");
    }

    public async Task<ServiceResult> CompleteAppointmentAsync(int appointmentId, string examinationNotes, string currentUserId, bool isAdmin)
    {
        var appointment = await _context.Appointments
            .Include(a => a.Veterinarian)
            .FirstOrDefaultAsync(a => a.Id == appointmentId);

        if (appointment is null)
            return ServiceResult.Fail("Randevu bulunamadı.");

        if (!isAdmin && appointment.Veterinarian?.ApplicationUserId != currentUserId)
            return ServiceResult.Fail("Bu randevuyu tamamlama yetkiniz yok.");

        if (appointment.Status != AppointmentStatus.Approved)
            return ServiceResult.Fail("Yalnızca onaylanmış randevular tamamlanabilir.");

        if (string.IsNullOrWhiteSpace(examinationNotes))
            return ServiceResult.Fail("Randevuyu tamamlamak için muayene notu girilmelidir.");

        appointment.ExaminationNotes = examinationNotes.Trim();
        appointment.Status = AppointmentStatus.Completed;
        await _context.SaveChangesAsync();

        return ServiceResult.Ok("Randevu tamamlandı ve muayene notu kaydedildi.");
    }

    public async Task<ServiceResult> CancelAppointmentAsync(int appointmentId, string currentUserId, bool isAdmin)
    {
        var appointment = await _context.Appointments
            .Include(a => a.Pet)
            .FirstOrDefaultAsync(a => a.Id == appointmentId);

        if (appointment is null)
            return ServiceResult.Fail("Randevu bulunamadı.");

        if (!isAdmin && appointment.Pet?.OwnerId != currentUserId)
            return ServiceResult.Fail("Yalnızca kendi randevularınızı iptal edebilirsiniz.");

        if (appointment.Status is not (AppointmentStatus.Pending or AppointmentStatus.Approved))
            return ServiceResult.Fail("Geçerli durumdaki bir randevu iptal edilemez.");
        
        if (appointment.StartTime <= DateTime.Now)
            return ServiceResult.Fail("Başlangıç saati gelmiş veya geçmiş bir randevu iptal edilemez.");

        appointment.Status = AppointmentStatus.Cancelled;
        await _context.SaveChangesAsync();

        return ServiceResult.Ok("Randevu iptal edildi.");
    }

    public async Task<List<AppointmentDto>> GetAppointmentsForUserAsync(string currentUserId, string role)
    {
        var query = _context.Appointments
            .AsNoTracking()
            .Include(a => a.Pet)
                .ThenInclude(p => p!.Owner)
            .Include(a => a.Veterinarian)
            .Include(a => a.Service)
            .AsQueryable();

        if (role == RoleNames.Veterinarian)
        {
            query = query.Where(a => a.Veterinarian != null && a.Veterinarian.ApplicationUserId == currentUserId);
        }
        else if (role != RoleNames.Admin)
        {
            query = query.Where(a => a.Pet != null && a.Pet.OwnerId == currentUserId);
        }

        return await query
            .OrderByDescending(a => a.StartTime)
            .Select(a => new AppointmentDto
            {
                Id = a.Id,
                PetId = a.PetId,
                PetName = a.Pet != null ? a.Pet.Name : string.Empty,
                OwnerId = a.Pet != null ? a.Pet.OwnerId : string.Empty,
                OwnerName = a.Pet != null && a.Pet.Owner != null ? a.Pet.Owner.FullName : string.Empty,
                VeterinarianId = a.VeterinarianId,
                VeterinarianName = a.Veterinarian != null ? a.Veterinarian.FullName : string.Empty,
                ServiceId = a.ServiceId,
                ServiceName = a.Service != null ? a.Service.Name : string.Empty,
                StartTime = a.StartTime,
                EndTime = a.EndTime,
                ServiceDurationMinutes = a.ServiceDurationMinutes,
                ServicePrice = a.ServicePrice,
                Status = a.Status,
                OwnerNotes = a.OwnerNotes,
                ExaminationNotes = a.ExaminationNotes
            })
            .ToListAsync();
    }
}