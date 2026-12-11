using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PatIzim.Data;
using PatIzim.Models.Entities;
using PatIzim.Models.ViewModels;
using PatIzim.Services;

namespace PatIzim.Controllers;

[Authorize]
public class PetsController : Controller
{
    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp"];
    private const long MaxPhotoBytes = 2 * 1024 * 1024; // 2 MB max

    private readonly ApplicationDbContext _context;
    private readonly IVaccinationService _vaccinationService;
    private readonly IWebHostEnvironment _env;

    public PetsController(
        ApplicationDbContext context,
        IVaccinationService vaccinationService,
        IWebHostEnvironment env)
    {
        _context = context;
        _vaccinationService = vaccinationService;
        _env = env;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    private bool IsAdmin => User.IsInRole(RoleNames.Admin);
    private bool IsAdminOrVet => IsAdmin || User.IsInRole(RoleNames.Veterinarian);

    [Authorize(Roles = RoleNames.Member)]
    public async Task<IActionResult> Index()
    {
        var pets = await _context.Pets
            .AsNoTracking()
            .Where(p => p.OwnerId == CurrentUserId)
            .Include(p => p.Vaccinations)
            .Include(p => p.Appointments)
            .OrderBy(p => p.Name)
            .ToListAsync();

        return View(pets);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var pet = await _context.Pets
            .AsNoTracking()
            .Include(p => p.Owner)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (pet is null)
            return NotFound();

        // IDOR Koruması
        if (!IsAdminOrVet && pet.OwnerId != CurrentUserId)
            return Forbid();

        var vaccineResult = await _vaccinationService.GetPetVaccinationScheduleAsync(id, CurrentUserId, IsAdminOrVet);

        var appointments = await _context.Appointments
            .AsNoTracking()
            .Where(a => a.PetId == id)
            .Include(a => a.Service)
            .Include(a => a.Veterinarian)
            .OrderByDescending(a => a.StartTime)
            .ToListAsync();

        var model = new PetDetailsViewModel
        {
            Pet = pet,
            VaccinationSummary = vaccineResult.Data ?? new(),
            Appointments = appointments,
            CanManageVaccinations = IsAdminOrVet
        };

        return View(model);
    }

    [HttpGet]
    [Authorize(Roles = RoleNames.Member)]
    public IActionResult Create()
    {
        return View(new PetFormViewModel());
    }

    [HttpPost]
    [Authorize(Roles = RoleNames.Member)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PetFormViewModel model)
    {
        ValidatePetDatesAndPhoto(model);
        if (!ModelState.IsValid)
            return View(model);

        var photoUrl = await SavePhotoAsync(model.Photo);

        var pet = new Pet
        {
            OwnerId = CurrentUserId,
            Name = model.Name.Trim(),
            Species = model.Species.Trim(),
            Breed = model.Breed?.Trim(),
            BirthDate = model.BirthDate,
            WeightKg = model.WeightKg,
            PhotoUrl = photoUrl
        };

        _context.Pets.Add(pet);
        await _context.SaveChangesAsync();

        TempData["Success"] = $"'{pet.Name}' başarıyla kaydedildi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
    public async Task<IActionResult> Edit(int id)
    {
        var pet = await _context.Pets.FindAsync(id);
        if (pet is null)
            return NotFound();

        if (!IsAdmin && pet.OwnerId != CurrentUserId)
            return Forbid();

        var model = new PetFormViewModel
        {
            Id = pet.Id,
            Name = pet.Name,
            Species = pet.Species,
            Breed = pet.Breed,
            BirthDate = pet.BirthDate,
            WeightKg = pet.WeightKg,
            ExistingPhotoUrl = pet.PhotoUrl
        };

        return View(model);
    }

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(PetFormViewModel model)
    {
        var pet = await _context.Pets.FindAsync(model.Id);
        if (pet is null)
            return NotFound();

        if (!IsAdmin && pet.OwnerId != CurrentUserId)
            return Forbid();

        ValidatePetDatesAndPhoto(model);
        if (!ModelState.IsValid)
        {
            model.ExistingPhotoUrl = pet.PhotoUrl;
            return View(model);
        }

        if (model.Photo is not null && model.Photo.Length > 0)
        {
            DeletePhotoFile(pet.PhotoUrl);
            pet.PhotoUrl = await SavePhotoAsync(model.Photo);
        }

        pet.Name = model.Name.Trim();
        pet.Species = model.Species.Trim();
        pet.Breed = model.Breed?.Trim();
        pet.BirthDate = model.BirthDate;
        pet.WeightKg = model.WeightKg;

        await _context.SaveChangesAsync();

        TempData["Success"] = $"'{pet.Name}' bilgileri güncellendi.";
        return IsAdmin ? RedirectToAction("Pets", "Admin") : RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var pet = await _context.Pets.FindAsync(id);
        if (pet is null)
            return NotFound();

        if (!IsAdmin && pet.OwnerId != CurrentUserId)
            return Forbid();

        var hasAppointments = await _context.Appointments.AnyAsync(a => a.PetId == id);
        if (hasAppointments)
        {
            TempData["Error"] = $"'{pet.Name}' için kayıtlı randevu bulunduğu için silinemez.";
            return IsAdmin ? RedirectToAction("Pets", "Admin") : RedirectToAction(nameof(Index));
        }

        DeletePhotoFile(pet.PhotoUrl);
        _context.Pets.Remove(pet);
        await _context.SaveChangesAsync();

        TempData["Success"] = $"'{pet.Name}' kaydı silindi.";
        return IsAdmin ? RedirectToAction("Pets", "Admin") : RedirectToAction(nameof(Index));
    }

    private void ValidatePetDatesAndPhoto(PetFormViewModel model)
    {
        if (model.BirthDate.HasValue && model.BirthDate.Value > DateOnly.FromDateTime(DateTime.Today))
            ModelState.AddModelError(nameof(model.BirthDate), "Doğum tarihi bugünden ileri bir tarih olamaz.");

        if (model.Photo is not null && model.Photo.Length > 0)
        {
            if (model.Photo.Length > MaxPhotoBytes)
                ModelState.AddModelError(nameof(model.Photo), "Fotoğraf boyutu en fazla 2 MB olabilir.");

            var ext = Path.GetExtension(model.Photo.FileName).ToLowerInvariant();
            if (!AllowedExtensions.Contains(ext))
                ModelState.AddModelError(nameof(model.Photo), "Yalnızca JPG, PNG veya WEBP formatında fotoğraf yükleyebilirsiniz.");
        }
    }

    private async Task<string?> SavePhotoAsync(IFormFile? photo)
    {
        if (photo is null || photo.Length == 0)
            return null;

        var ext = Path.GetExtension(photo.FileName).ToLowerInvariant();
        var uploadsDir = Path.Combine(_env.WebRootPath, "uploads", "pets");
        Directory.CreateDirectory(uploadsDir);

        var fileName = $"{Guid.NewGuid():N}{ext}";
        var filePath = Path.Combine(uploadsDir, fileName);

        await using var stream = new FileStream(filePath, FileMode.Create);
        await photo.CopyToAsync(stream);

        return $"/uploads/pets/{fileName}";
    }

    private void DeletePhotoFile(string? photoUrl)
    {
        if (string.IsNullOrWhiteSpace(photoUrl) || !photoUrl.StartsWith("/uploads/pets/"))
            return;

        var relativePath = photoUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.Combine(_env.WebRootPath, relativePath);
        if (System.IO.File.Exists(fullPath))
            System.IO.File.Delete(fullPath);
    }
}