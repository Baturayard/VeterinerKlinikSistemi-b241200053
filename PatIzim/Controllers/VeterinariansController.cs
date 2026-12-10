using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PatIzim.Data;
using PatIzim.Models.Entities;
using PatIzim.Models.ViewModels;
using PatIzim.Services;

namespace PatIzim.Controllers;

[Authorize(Roles = RoleNames.Admin)]
public class VeterinariansController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IClinicManagementService _clinicService;

    public VeterinariansController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IClinicManagementService clinicService)
    {
        _context = context;
        _userManager = userManager;
        _clinicService = clinicService;
    }

    public async Task<IActionResult> Index()
    {
        var vets = await _context.Veterinarians
            .AsNoTracking()
            .Include(v => v.ApplicationUser)
            .Include(v => v.VeterinarianServices)
                .ThenInclude(vs => vs.Service)
            .Include(v => v.Availabilities)
            .OrderByDescending(v => v.IsActive)
            .ThenBy(v => v.FullName)
            .ToListAsync();

        return View(vets);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var model = new VeterinarianFormViewModel
        {
            AvailableServices = await GetServiceOptionsAsync()
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VeterinarianFormViewModel model)
    {
        var hasEmail = !string.IsNullOrWhiteSpace(model.AccountEmail);
        if (hasEmail && string.IsNullOrWhiteSpace(model.AccountPassword))
            ModelState.AddModelError(nameof(model.AccountPassword), "Giriş hesabı açmak için şifre girilmelidir.");

        if (!ModelState.IsValid)
        {
            model.AvailableServices = await GetServiceOptionsAsync();
            return View(model);
        }

        var clinic = await _context.Clinics.FirstOrDefaultAsync();
        if (clinic is null)
        {
            TempData["Error"] = "Klinik kaydı bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        string? linkedUserId = null;
        if (hasEmail)
        {
            var email = model.AccountEmail!.Trim();
            var existingUser = await _userManager.FindByEmailAsync(email);
            if (existingUser is not null)
            {
                ModelState.AddModelError(nameof(model.AccountEmail), "Bu e-posta adresi zaten sistemde kayıtlı.");
                model.AvailableServices = await GetServiceOptionsAsync();
                return View(model);
            }

            var vetUser = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = model.FullName.Trim(),
                EmailConfirmed = true
            };

            var userResult = await _userManager.CreateAsync(vetUser, model.AccountPassword!);
            if (!userResult.Succeeded)
            {
                foreach (var error in userResult.Errors)
                    ModelState.AddModelError(string.Empty, error.Description);

                model.AvailableServices = await GetServiceOptionsAsync();
                return View(model);
            }

            await _userManager.AddToRoleAsync(vetUser, RoleNames.Veterinarian);
            linkedUserId = vetUser.Id;
        }

        var vet = new Veterinarian
        {
            ClinicId = clinic.Id,
            ApplicationUserId = linkedUserId,
            FullName = model.FullName.Trim(),
            Specialty = model.Specialty.Trim(),
            Bio = model.Bio?.Trim(),
            IsActive = model.IsActive
        };

        _context.Veterinarians.Add(vet);
        await _context.SaveChangesAsync();

        foreach (var serviceId in model.SelectedServiceIds.Distinct())
        {
            _context.VeterinarianServices.Add(new VeterinarianService
            {
                VeterinarianId = vet.Id,
                ServiceId = serviceId
            });
        }

        await _context.SaveChangesAsync();
        TempData["Success"] = $"'{vet.FullName}' veteriner hekimi eklendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var vet = await _context.Veterinarians
            .Include(v => v.ApplicationUser)
            .Include(v => v.VeterinarianServices)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (vet is null)
            return NotFound();

        var model = new VeterinarianFormViewModel
        {
            Id = vet.Id,
            FullName = vet.FullName,
            Specialty = vet.Specialty,
            Bio = vet.Bio,
            IsActive = vet.IsActive,
            AccountEmail = vet.ApplicationUser?.Email,
            SelectedServiceIds = vet.VeterinarianServices.Select(vs => vs.ServiceId).ToList(),
            AvailableServices = await GetServiceOptionsAsync()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(VeterinarianFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.AvailableServices = await GetServiceOptionsAsync();
            return View(model);
        }

        var vet = await _context.Veterinarians
            .Include(v => v.VeterinarianServices)
            .FirstOrDefaultAsync(v => v.Id == model.Id);

        if (vet is null)
            return NotFound();

        vet.FullName = model.FullName.Trim();
        vet.Specialty = model.Specialty.Trim();
        vet.Bio = model.Bio?.Trim();
        vet.IsActive = model.IsActive;

        // Hizmet eşleştirmelerini güncelle
        _context.VeterinarianServices.RemoveRange(vet.VeterinarianServices);
        foreach (var serviceId in model.SelectedServiceIds.Distinct())
        {
            _context.VeterinarianServices.Add(new VeterinarianService
            {
                VeterinarianId = vet.Id,
                ServiceId = serviceId
            });
        }

        await _context.SaveChangesAsync();
        TempData["Success"] = $"'{vet.FullName}' bilgileri güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _clinicService.DeleteOrDeactivateVeterinarianAsync(id);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Availabilities(int id)
    {
        var vet = await _context.Veterinarians
            .AsNoTracking()
            .Include(v => v.Availabilities)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (vet is null)
            return NotFound();

        var model = new VetAvailabilityPageViewModel
        {
            VeterinarianId = vet.Id,
            VeterinarianName = vet.FullName,
            ExistingAvailabilities = vet.Availabilities
                .OrderBy(a => a.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)a.DayOfWeek)
                .ThenBy(a => a.StartTime)
                .ToList()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddAvailability(VetAvailabilityPageViewModel model)
    {
        var vet = await _context.Veterinarians
            .Include(v => v.Clinic)
            .Include(v => v.Availabilities)
            .FirstOrDefaultAsync(v => v.Id == model.VeterinarianId);

        if (vet is null)
            return NotFound();

        if (model.EndTime <= model.StartTime)
            ModelState.AddModelError(nameof(model.EndTime), "Bitiş saati başlangıç saatinden sonra olmalıdır.");

        if (vet.Clinic is not null && (model.StartTime < vet.Clinic.OpeningTime || model.EndTime > vet.Clinic.ClosingTime))
            ModelState.AddModelError(string.Empty, $"Müsaitlik saatleri klinik çalışma saatleri ({vet.Clinic.OpeningTime:HH:mm} - {vet.Clinic.ClosingTime:HH:mm}) içinde olmalıdır.");

        var overlaps = vet.Availabilities.Any(a =>
            a.IsActive
            && a.DayOfWeek == model.DayOfWeek
            && model.StartTime < a.EndTime
            && model.EndTime > a.StartTime);

        if (overlaps)
            ModelState.AddModelError(string.Empty, "Seçilen gün için çakışan bir müsaitlik aralığı zaten mevcut.");

        if (!ModelState.IsValid)
        {
            model.VeterinarianName = vet.FullName;
            model.ExistingAvailabilities = vet.Availabilities
                .OrderBy(a => a.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)a.DayOfWeek)
                .ThenBy(a => a.StartTime)
                .ToList();
            return View("Availabilities", model);
        }

        _context.VetAvailabilities.Add(new VetAvailability
        {
            VeterinarianId = vet.Id,
            DayOfWeek = model.DayOfWeek,
            StartTime = model.StartTime,
            EndTime = model.EndTime,
            IsActive = true
        });

        await _context.SaveChangesAsync();
        TempData["Success"] = "Müsaitlik aralığı eklendi.";
        return RedirectToAction(nameof(Availabilities), new { id = vet.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var vet = await _context.Veterinarians.FindAsync(id);
        if (vet is null)
            return NotFound();

        vet.IsActive = !vet.IsActive;
        await _context.SaveChangesAsync();

        TempData["Success"] = vet.IsActive
            ? $"'{vet.FullName}' tekrar aktife alındı."
            : $"'{vet.FullName}' pasife alındı.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAvailability(int id, int veterinarianId)
    {
        var availability = await _context.VetAvailabilities.FindAsync(id);
        if (availability is not null && availability.VeterinarianId == veterinarianId)
        {
            _context.VetAvailabilities.Remove(availability);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Müsaitlik aralığı silindi.";
        }

        return RedirectToAction(nameof(Availabilities), new { id = veterinarianId });
    }

    private async Task<List<ServiceOptionViewModel>> GetServiceOptionsAsync()
    {
        return await _context.Services
            .AsNoTracking()
            .Where(s => s.IsActive)
            .OrderBy(s => s.Name)
            .Select(s => new ServiceOptionViewModel { Id = s.Id, Name = s.Name })
            .ToListAsync();
    }
}