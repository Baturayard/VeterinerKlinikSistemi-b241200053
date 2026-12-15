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
public class AdminController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IClinicManagementService _clinicService;
    private readonly IWebHostEnvironment _env;

    public AdminController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IClinicManagementService clinicService,
        IWebHostEnvironment env)
    {
        _context = context;
        _userManager = userManager;
        _clinicService = clinicService;
        _env = env;
    }

    public async Task<IActionResult> Index()
    {
        var members = await _userManager.GetUsersInRoleAsync(RoleNames.Member);

        var model = new AdminDashboardViewModel
        {
            Clinic = await _context.Clinics.AsNoTracking().FirstOrDefaultAsync(),
            ActiveServiceCount = await _context.Services.CountAsync(s => s.IsActive),
            ActiveVeterinarianCount = await _context.Veterinarians.CountAsync(v => v.IsActive),
            TotalMemberCount = members.Count,
            TotalPetCount = await _context.Pets.CountAsync(),
            PendingAppointmentCount = await _context.Appointments.CountAsync(a => a.Status == AppointmentStatus.Pending),
            RevenueReport = await _clinicService.GetServiceRevenueReportAsync()
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Members()
    {
        var members = await _userManager.GetUsersInRoleAsync(RoleNames.Member);
        var memberIds = members.Select(m => m.Id).ToList();

        var pets = await _context.Pets
            .AsNoTracking()
            .Where(p => memberIds.Contains(p.OwnerId))
            .Select(p => new { p.OwnerId, p.Name })
            .ToListAsync();

        var appointmentCounts = await _context.Appointments
            .AsNoTracking()
            .Where(a => memberIds.Contains(a.Pet!.OwnerId))
            .GroupBy(a => a.Pet!.OwnerId)
            .Select(g => new { OwnerId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.OwnerId, x => x.Count);

        var now = DateTimeOffset.UtcNow;

        var model = members
            .OrderByDescending(m => m.CreatedAt)
            .Select(m => new AdminMemberListItemViewModel
            {
                Id = m.Id,
                FullName = m.FullName,
                Email = m.Email ?? "-",
                CreatedAt = m.CreatedAt,
                IsSuspended = m.LockoutEnabled && m.LockoutEnd.HasValue && m.LockoutEnd.Value > now,
                PetNames = pets.Where(p => p.OwnerId == m.Id).Select(p => p.Name).ToList(),
                AppointmentCount = appointmentCounts.GetValueOrDefault(m.Id, 0)
            })
            .ToList();

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleMemberSuspension(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
            return NotFound();

        if (!await _userManager.IsInRoleAsync(user, RoleNames.Member) || await _userManager.IsInRoleAsync(user, RoleNames.Admin))
        {
            TempData["Error"] = "Yalnızca üye hesapları askıya alınabilir.";
            return RedirectToAction(nameof(Members));
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            await _userManager.SetLockoutEndDateAsync(user, null);
            TempData["Success"] = $"'{user.FullName}' hesabı tekrar aktife alındı.";
        }
        else
        {
            await _userManager.SetLockoutEnabledAsync(user, true);
            await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
            await _userManager.UpdateSecurityStampAsync(user);
            TempData["Success"] = $"'{user.FullName}' hesabı askıya alındı.";
        }

        return RedirectToAction(nameof(Members));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteMember(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
            return NotFound();

        if (!await _userManager.IsInRoleAsync(user, RoleNames.Member) || await _userManager.IsInRoleAsync(user, RoleNames.Admin))
        {
            TempData["Error"] = "Yalnızca üye hesapları silinebilir.";
            return RedirectToAction(nameof(Members));
        }

        var hasAppointments = await _context.Appointments
            .AnyAsync(a => a.Pet != null && a.Pet.OwnerId == user.Id);

        if (hasAppointments)
        {
            await _userManager.SetLockoutEnabledAsync(user, true);
            await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
            await _userManager.UpdateSecurityStampAsync(user);

            TempData["Success"] = $"'{user.FullName}' üyesine ait geçmiş randevu kaydı bulunduğu için hesap silinmedi, askıya alındı.";
            return RedirectToAction(nameof(Members));
        }

        var userPets = await _context.Pets
            .Where(p => p.OwnerId == user.Id)
            .ToListAsync();

        foreach (var pet in userPets)
        {
            DeletePetPhotoFile(pet.PhotoUrl);
        }

        if (userPets.Count > 0)
        {
            _context.Pets.RemoveRange(userPets);
            await _context.SaveChangesAsync();
        }

        var deleteResult = await _userManager.DeleteAsync(user);
        if (!deleteResult.Succeeded)
        {
            TempData["Error"] = "Üye silinirken bir hata oluştu.";
            return RedirectToAction(nameof(Members));
        }

        TempData["Success"] = $"'{user.FullName}' üyesi ve bağlı kayıtları kalıcı olarak silindi.";
        return RedirectToAction(nameof(Members));
    }

    [HttpGet]
    public async Task<IActionResult> Pets(string? ownerId = null)
    {
        var query = _context.Pets
            .AsNoTracking()
            .AsQueryable();

        string? filteredOwnerName = null;
        if (!string.IsNullOrWhiteSpace(ownerId))
        {
            query = query.Where(p => p.OwnerId == ownerId);
            filteredOwnerName = await _context.Users
                .AsNoTracking()
                .Where(u => u.Id == ownerId)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync();
        }

        var pets = await query
            .OrderBy(p => p.Name)
            .Select(p => new AdminPetListItemViewModel
            {
                Id = p.Id,
                Name = p.Name,
                Species = p.Species,
                Breed = p.Breed,
                BirthDate = p.BirthDate,
                WeightKg = p.WeightKg,
                OwnerId = p.OwnerId,
                OwnerName = p.Owner != null ? p.Owner.FullName : "-",
                OwnerEmail = p.Owner != null ? (p.Owner.Email ?? "-") : "-",
                VaccinationCount = p.Vaccinations.Count,
                AppointmentCount = p.Appointments.Count
            })
            .ToListAsync();

        var model = new AdminPetsPageViewModel
        {
            FilteredOwnerId = ownerId,
            FilteredOwnerName = filteredOwnerName,
            Pets = pets
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> EditClinic()
    {
        var clinic = await _context.Clinics.FirstOrDefaultAsync();
        if (clinic is null)
            return NotFound();

        var model = new ClinicEditViewModel
        {
            Id = clinic.Id,
            Name = clinic.Name,
            Address = clinic.Address,
            Phone = clinic.Phone,
            Email = clinic.Email,
            OpeningTime = clinic.OpeningTime,
            ClosingTime = clinic.ClosingTime,
            Description = clinic.Description
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditClinic(ClinicEditViewModel model)
    {
        if (model.ClosingTime <= model.OpeningTime)
            ModelState.AddModelError(nameof(model.ClosingTime), "Kapanış saati açılış saatinden sonra olmalıdır.");

        if (!ModelState.IsValid)
            return View(model);

        var clinic = await _context.Clinics.FindAsync(model.Id);
        if (clinic is null)
            return NotFound();

        clinic.Name = model.Name.Trim();
        clinic.Address = model.Address.Trim();
        clinic.Phone = model.Phone.Trim();
        clinic.Email = model.Email?.Trim();
        clinic.OpeningTime = model.OpeningTime;
        clinic.ClosingTime = model.ClosingTime;
        clinic.Description = model.Description?.Trim();

        await _context.SaveChangesAsync();
        TempData["Success"] = "Klinik bilgileri güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    private void DeletePetPhotoFile(string? photoUrl)
    {
        if (string.IsNullOrWhiteSpace(photoUrl) || !photoUrl.StartsWith("/uploads/pets/"))
            return;

        var relativePath = photoUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.Combine(_env.WebRootPath, relativePath);
        if (System.IO.File.Exists(fullPath))
            System.IO.File.Delete(fullPath);
    }
}