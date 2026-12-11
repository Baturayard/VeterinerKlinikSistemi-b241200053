using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PatIzim.Data;
using PatIzim.Models.Entities;
using PatIzim.Models.ViewModels;

namespace PatIzim.Controllers;

[Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Veterinarian}")]
public class VaccinationsController : Controller
{
    private readonly ApplicationDbContext _context;

    public VaccinationsController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index(int? petId = null)
    {
        var query = _context.Vaccinations
            .AsNoTracking()
            .Include(v => v.Pet)
                .ThenInclude(p => p!.Owner)
            .Include(v => v.Veterinarian)
            .AsQueryable();

        if (petId.HasValue)
        {
            query = query.Where(v => v.PetId == petId.Value);
            ViewBag.FilteredPetName = await _context.Pets
                .AsNoTracking()
                .Where(p => p.Id == petId.Value)
                .Select(p => p.Name)
                .FirstOrDefaultAsync();
        }

        ViewBag.FilteredPetId = petId;

        var list = await query
            .OrderByDescending(v => v.AdministeredDate)
            .ToListAsync();

        return View(list);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? petId = null)
    {
        var model = new VaccinationFormViewModel
        {
            PetId = petId ?? 0,
            AdministeredDate = DateOnly.FromDateTime(DateTime.Today)
        };

        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrEmpty(currentUserId))
        {
            model.VeterinarianId = await _context.Veterinarians
                .AsNoTracking()
                .Where(v => v.ApplicationUserId == currentUserId && v.IsActive)
                .Select(v => (int?)v.Id)
                .FirstOrDefaultAsync();
        }

        await PopulateOptionsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VaccinationFormViewModel model)
    {
        if (model.NextDueDate.HasValue && model.NextDueDate.Value < model.AdministeredDate)
            ModelState.AddModelError(nameof(model.NextDueDate), "Sonraki doz tarihi, yapıldığı tarihten önce olamaz.");

        if (!ModelState.IsValid)
        {
            await PopulateOptionsAsync(model);
            return View(model);
        }

        var vaccination = new Vaccination
        {
            PetId = model.PetId,
            VeterinarianId = model.VeterinarianId,
            VaccineName = model.VaccineName.Trim(),
            AdministeredDate = model.AdministeredDate,
            NextDueDate = model.NextDueDate,
            Notes = model.Notes?.Trim()
        };

        _context.Vaccinations.Add(vaccination);
        await _context.SaveChangesAsync();

        TempData["Success"] = "Aşı kaydı eklendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var vaccination = await _context.Vaccinations.FindAsync(id);
        if (vaccination is null)
            return NotFound();

        var model = new VaccinationFormViewModel
        {
            Id = vaccination.Id,
            PetId = vaccination.PetId,
            VeterinarianId = vaccination.VeterinarianId,
            VaccineName = vaccination.VaccineName,
            AdministeredDate = vaccination.AdministeredDate,
            NextDueDate = vaccination.NextDueDate,
            Notes = vaccination.Notes
        };

        await PopulateOptionsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(VaccinationFormViewModel model)
    {
        if (model.NextDueDate.HasValue && model.NextDueDate.Value < model.AdministeredDate)
            ModelState.AddModelError(nameof(model.NextDueDate), "Sonraki doz tarihi, yapıldığı tarihten önce olamaz.");

        if (!ModelState.IsValid)
        {
            await PopulateOptionsAsync(model);
            return View(model);
        }

        var vaccination = await _context.Vaccinations.FindAsync(model.Id);
        if (vaccination is null)
            return NotFound();

        vaccination.PetId = model.PetId;
        vaccination.VeterinarianId = model.VeterinarianId;
        vaccination.VaccineName = model.VaccineName.Trim();
        vaccination.AdministeredDate = model.AdministeredDate;
        vaccination.NextDueDate = model.NextDueDate;
        vaccination.Notes = model.Notes?.Trim();

        await _context.SaveChangesAsync();

        TempData["Success"] = "Aşı kaydı güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var vaccination = await _context.Vaccinations.FindAsync(id);
        if (vaccination is null)
            return NotFound();

        _context.Vaccinations.Remove(vaccination);
        await _context.SaveChangesAsync();

        TempData["Success"] = "Aşı kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateOptionsAsync(VaccinationFormViewModel model)
    {
        model.PetOptions = await _context.Pets
            .AsNoTracking()
            .Include(p => p.Owner)
            .OrderBy(p => p.Name)
            .Select(p => new SelectListItem
            {
                Value = p.Id.ToString(),
                Text = $"{p.Name} ({p.Species}) - {(p.Owner != null ? p.Owner.FullName : "-")}"
            })
            .ToListAsync();

        model.VeterinarianOptions = await _context.Veterinarians
            .AsNoTracking()
            .Where(v => v.IsActive)
            .OrderBy(v => v.FullName)
            .Select(v => new SelectListItem
            {
                Value = v.Id.ToString(),
                Text = v.FullName
            })
            .ToListAsync();
    }
}