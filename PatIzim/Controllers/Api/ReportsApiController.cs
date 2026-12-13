using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PatIzim.Data;
using PatIzim.Services;

namespace PatIzim.Controllers.Api;

[ApiController]
[Route("api/reports")]
[Authorize(AuthenticationSchemes = ApiAuthSchemes.BearerOrCookie, Roles = RoleNames.Admin)]
public class ReportsApiController : ControllerBase
{
    private readonly IClinicManagementService _clinicService;

    public ReportsApiController(IClinicManagementService clinicService)
    {
        _clinicService = clinicService;
    }

    [HttpGet("services")]
    public async Task<IActionResult> GetServiceRevenueReport(
        [FromQuery] DateOnly? startDate = null,
        [FromQuery] DateOnly? endDate = null)
    {
        if (startDate.HasValue && endDate.HasValue && endDate.Value < startDate.Value)
            return BadRequest(new { message = "Bitiş tarihi başlangıç tarihinden önce olamaz." });

        var report = await _clinicService.GetServiceRevenueReportAsync(startDate, endDate);
        return Ok(report);
    }
}