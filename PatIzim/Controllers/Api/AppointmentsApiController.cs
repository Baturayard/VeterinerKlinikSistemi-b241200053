using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using PatIzim.Data;
using PatIzim.DTOs;
using PatIzim.Services;

namespace PatIzim.Controllers.Api;

[ApiController]
[Route("api/appointments")]
public class AppointmentsApiController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly IAppointmentService _appointmentService;

    public AppointmentsApiController(
        ApplicationDbContext context,
        IAppointmentService appointmentService)
    {
        _context = context;
        _appointmentService = appointmentService;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    private bool IsAdmin => User.IsInRole(RoleNames.Admin);
    private bool IsVeterinarian => User.IsInRole(RoleNames.Veterinarian);

    private string CurrentRole =>
        IsAdmin ? RoleNames.Admin :
        IsVeterinarian ? RoleNames.Veterinarian :
        RoleNames.Member;

    [HttpGet("available-slots")]
    public async Task<IActionResult> GetAvailableSlots(
        [FromQuery] int serviceId,
        [FromQuery] DateOnly? date,
        [FromQuery] int? veterinarianId = null)
    {
        if (serviceId <= 0)
            return BadRequest(new { message = "Geçerli bir hizmet seçilmelidir." });

        if (!date.HasValue)
            return BadRequest(new { message = "Tarih parametresi (yyyy-MM-dd) zorunludur." });

        var slots = await _appointmentService.GetAvailableSlotsAsync(serviceId, date.Value, veterinarianId);
        return Ok(slots);
    }

    [HttpGet("my")]
    [Authorize(AuthenticationSchemes = ApiAuthSchemes.BearerOrCookie)]
    public async Task<IActionResult> GetMyAppointments()
    {
        var list = await _appointmentService.GetAppointmentsForUserAsync(CurrentUserId, CurrentRole);
        return Ok(list);
    }

    [HttpGet("{id:int}")]
    [Authorize(AuthenticationSchemes = ApiAuthSchemes.BearerOrCookie)]
    public async Task<IActionResult> GetById(int id)
    {
        var appointment = await _context.Appointments
            .AsNoTracking()
            .Include(a => a.Pet)
                .ThenInclude(p => p!.Owner)
            .Include(a => a.Veterinarian)
            .Include(a => a.Service)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (appointment is null)
            return NotFound(new { message = "Randevu bulunamadı." });

        var isOwner = appointment.Pet?.OwnerId == CurrentUserId;
        var isAssignedVet = appointment.Veterinarian?.ApplicationUserId == CurrentUserId;

        if (!IsAdmin && !isOwner && !isAssignedVet)
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "Bu randevuyu görüntüleme yetkiniz yok." });

        var dto = new AppointmentDto
        {
            Id = appointment.Id,
            PetId = appointment.PetId,
            PetName = appointment.Pet?.Name ?? string.Empty,
            OwnerId = appointment.Pet?.OwnerId ?? string.Empty,
            OwnerName = appointment.Pet?.Owner?.FullName ?? string.Empty,
            VeterinarianId = appointment.VeterinarianId,
            VeterinarianName = appointment.Veterinarian?.FullName ?? string.Empty,
            ServiceId = appointment.ServiceId,
            ServiceName = appointment.Service?.Name ?? string.Empty,
            StartTime = appointment.StartTime,
            EndTime = appointment.EndTime,
            ServiceDurationMinutes = appointment.ServiceDurationMinutes,
            ServicePrice = appointment.ServicePrice,
            Status = appointment.Status,
            OwnerNotes = appointment.OwnerNotes,
            ExaminationNotes = appointment.ExaminationNotes
        };

        return Ok(dto);
    }

    [HttpPost]
    [Authorize(AuthenticationSchemes = ApiAuthSchemes.BearerOrCookie, Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
    public async Task<IActionResult> Create([FromBody] CreateAppointmentRequest request)
    {
        var result = await _appointmentService.CreateAppointmentAsync(request, CurrentUserId, IsAdmin);
        if (!result.Succeeded)
            return BadRequest(new { message = result.Message });

        return CreatedAtAction(nameof(GetById), new { id = result.Data!.Id }, result.Data);
    }
}