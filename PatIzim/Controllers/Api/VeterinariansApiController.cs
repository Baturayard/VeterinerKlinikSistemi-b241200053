using Microsoft.AspNetCore.Mvc;
using PatIzim.Services;

namespace PatIzim.Controllers.Api;

[ApiController]
[Route("api/veterinarians")]
public class VeterinariansApiController : ControllerBase
{
    private readonly IClinicManagementService _clinicService;

    public VeterinariansApiController(IClinicManagementService clinicService)
    {
        _clinicService = clinicService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] int? serviceId = null)
    {
        if (serviceId.HasValue && serviceId.Value <= 0)
            return BadRequest(new { message = "Geçersiz hizmet kimliği." });

        var vets = await _clinicService.GetActiveVeterinariansAsync(serviceId);
        return Ok(vets);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var vets = await _clinicService.GetActiveVeterinariansAsync();
        var vet = vets.FirstOrDefault(v => v.Id == id);

        if (vet is null)
            return NotFound(new { message = "Aktif veteriner hekim bulunamadı." });

        return Ok(vet);
    }
}