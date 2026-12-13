using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PatIzim.Data;
using PatIzim.Services;

namespace PatIzim.Controllers.Api;

[ApiController]
[Route("api/vaccinations")]
[Authorize(AuthenticationSchemes = ApiAuthSchemes.BearerOrCookie)]
public class VaccinationsApiController : ControllerBase
{
    private readonly IVaccinationService _vaccinationService;

    public VaccinationsApiController(IVaccinationService vaccinationService)
    {
        _vaccinationService = vaccinationService;
    }

    [HttpGet("pet/{petId:int}")]
    public async Task<IActionResult> GetPetVaccinations(int petId)
    {
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var isAdminOrVet = User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Veterinarian);

        var result = await _vaccinationService.GetPetVaccinationScheduleAsync(petId, currentUserId, isAdminOrVet);
        if (!result.Succeeded)
        {
            if (result.Message.Contains("yetkiniz", StringComparison.OrdinalIgnoreCase))
                return StatusCode(StatusCodes.Status403Forbidden, new { message = result.Message });

            return NotFound(new { message = result.Message });
        }

        return Ok(result.Data);
    }
}