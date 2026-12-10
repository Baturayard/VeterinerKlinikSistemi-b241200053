using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PatIzim.Data;
using PatIzim.Models.Entities;
using PatIzim.Models.ViewModels;
using PatIzim.Services;

namespace PatIzim.Controllers;

[Authorize(Roles = RoleNames.Admin)]
public class ServicesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IClinicManagementService _clinicService;

    public ServicesController(ApplicationDbContext context, IClinicManagementService clinicService)
    {
        _context = context;
        _clinicService = clinicService;
    }

    public async Task<IActionResult> Index()
    {
        var services = await _context.Services
            .AsNoTracking()
            .OrderByDescending(s => s.IsActive)
            .ThenBy(s => s.Name)
            .ToListAsync();

        return View(services);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new ServiceFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ServiceFormViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var clinic = await _context.Clinics.FirstOrDefaultAsync();
        if (clinic is null)
        {
            TempData["Error"] = "Klinik kaydı bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        var service = new Service
        {
            ClinicId = clinic.Id,
            Name = model.Name.Trim(),
            Description = model.Description?.Trim(),
            DurationMinutes = model.DurationMinutes,
            Price = model.Price,
            IsActive = model.IsActive
        };

        _context.Services.Add(service);
        await _context.SaveChangesAsync();

        TempData["Success"] = $"'{service.Name}' hizmeti eklendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var service = await _context.Services.FindAsync(id);
        if (service is null)
            return NotFound();

        var model = new ServiceFormViewModel
        {
            Id = service.Id,
            Name = service.Name,
            Description = service.Description,
            DurationMinutes = service.DurationMinutes,
            Price = service.Price,
            IsActive = service.IsActive
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ServiceFormViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var service = await _context.Services.FindAsync(model.Id);
        if (service is null)
            return NotFound();

        service.Name = model.Name.Trim();
        service.Description = model.Description?.Trim();
        service.DurationMinutes = model.DurationMinutes;
        service.Price = model.Price;
        service.IsActive = model.IsActive;

        await _context.SaveChangesAsync();

        TempData["Success"] = $"'{service.Name}' hizmeti güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var service = await _context.Services.FindAsync(id);
        if (service is null)
            return NotFound();

        service.IsActive = !service.IsActive;
        await _context.SaveChangesAsync();

        TempData["Success"] = service.IsActive
            ? $"'{service.Name}' hizmeti tekrar aktife alındı."
            : $"'{service.Name}' hizmeti pasife alındı.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _clinicService.DeleteOrDeactivateServiceAsync(id);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Message;
        return RedirectToAction(nameof(Index));
    }
}