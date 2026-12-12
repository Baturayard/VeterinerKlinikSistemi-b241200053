using Microsoft.AspNetCore.Mvc;
using PatIzim.Services;

namespace PatIzim.Controllers.Api;

[ApiController]
[Route("api/appointments")]
public class AppointmentsApiController : ControllerBase
{
    private readonly IAppointmentService _appointmentService;

    public AppointmentsApiController(IAppointmentService appointmentService)
    {
        _appointmentService = appointmentService;
    }

    // GET: /api/appointments/available-slots?serviceId=1&date=2026-12-14&veterinarianId=1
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
}