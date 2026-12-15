using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PatIzim.Data;
using PatIzim.DTOs;
using PatIzim.Models.Entities;
using PatIzim.Models.ViewModels;
using PatIzim.Services;

namespace PatIzim.Controllers;

[Authorize]
public class AppointmentsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IAppointmentService _appointmentService;

    public AppointmentsController(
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

    [HttpGet]
    public async Task<IActionResult> Index(AppointmentStatus? status = null)
    {
        var appointments = await _appointmentService.GetAppointmentsForUserAsync(CurrentUserId, CurrentRole);

        if (status.HasValue)
            appointments = appointments.Where(a => a.Status == status.Value).ToList();

        var model = new AppointmentListViewModel
        {
            SelectedStatus = status,
            Appointments = appointments
        };

        return View(model);
    }

    [HttpGet]
    [Authorize(Roles = RoleNames.Member)]
    public async Task<IActionResult> Create()
    {
        var model = new CreateAppointmentViewModel();
        await PopulateCreateOptionsAsync(model);
        return View(model);
    }

    [HttpPost]
    [Authorize(Roles = RoleNames.Member)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateAppointmentViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateCreateOptionsAsync(model);
            return View(model);
        }

        var request = new CreateAppointmentRequest
        {
            PetId = model.PetId!.Value,
            ServiceId = model.ServiceId!.Value,
            VeterinarianId = model.VeterinarianId!.Value,
            StartTime = model.StartTime!.Value,
            OwnerNotes = model.OwnerNotes
        };

        var result = await _appointmentService.CreateAppointmentAsync(request, CurrentUserId, isAdmin: false);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            await PopulateCreateOptionsAsync(model);
            return View(model);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var appointment = await _context.Appointments
            .AsNoTracking()
            .Include(a => a.Pet)
                .ThenInclude(p => p!.Owner)
            .Include(a => a.Veterinarian)
            .Include(a => a.Service)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (appointment is null)
            return NotFound();

        var isOwner = appointment.Pet?.OwnerId == CurrentUserId;
        var isAssignedVet = appointment.Veterinarian?.ApplicationUserId == CurrentUserId;

        if (!IsAdmin && !isOwner && !isAssignedVet)
            return Forbid();

        var isPast = appointment.StartTime <= DateTime.Now;
        var canManageAsVetOrAdmin = IsAdmin || isAssignedVet;

        var model = new AppointmentDetailsViewModel
        {
            Appointment = appointment,
            CanApprove = canManageAsVetOrAdmin && appointment.Status == AppointmentStatus.Pending && !isPast,
            CanReject = canManageAsVetOrAdmin && appointment.Status == AppointmentStatus.Pending,
            CanComplete = canManageAsVetOrAdmin && appointment.Status == AppointmentStatus.Approved,
            CanCancel = (IsAdmin || isOwner)
                && appointment.Status is (AppointmentStatus.Pending or AppointmentStatus.Approved)
                && !isPast,
            CanDelete = IsAdmin,
            IsExpiredPending = appointment.Status == AppointmentStatus.Pending && isPast
        };

        return View(model);
    }

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Veterinarian}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id)
    {
        var result = await _appointmentService.ApproveOrRejectAsync(id, approve: true, CurrentUserId, IsAdmin);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Message;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Veterinarian}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id)
    {
        var result = await _appointmentService.ApproveOrRejectAsync(id, approve: false, CurrentUserId, IsAdmin);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Message;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Veterinarian}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Complete(int id, string examinationNotes)
    {
        var result = await _appointmentService.CompleteAppointmentAsync(id, examinationNotes, CurrentUserId, IsAdmin);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Message;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Member}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var result = await _appointmentService.CancelAppointmentAsync(id, CurrentUserId, IsAdmin);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Roles = RoleNames.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var appointment = await _context.Appointments.FindAsync(id);
        if (appointment is null)
            return NotFound();

        _context.Appointments.Remove(appointment);
        await _context.SaveChangesAsync();

        TempData["Success"] = "Randevu kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateCreateOptionsAsync(CreateAppointmentViewModel model)
    {
        model.PetOptions = await _context.Pets
            .AsNoTracking()
            .Where(p => p.OwnerId == CurrentUserId)
            .OrderBy(p => p.Name)
            .Select(p => new SelectListItem
            {
                Value = p.Id.ToString(),
                Text = $"{p.Name} ({p.Species})"
            })
            .ToListAsync();

        model.ServiceOptions = await _context.Services
            .AsNoTracking()
            .Where(s => s.IsActive)
            .OrderBy(s => s.Name)
            .Select(s => new SelectListItem
            {
                Value = s.Id.ToString(),
                Text = $"{s.Name} ({s.DurationMinutes} dk - {s.Price:N2} TL)"
            })
            .ToListAsync();

        model.VeterinarianOptions = await _context.Veterinarians
            .AsNoTracking()
            .Where(v => v.IsActive)
            .OrderBy(v => v.FullName)
            .Select(v => new SelectListItem
            {
                Value = v.Id.ToString(),
                Text = $"{v.FullName} ({v.Specialty})"
            })
            .ToListAsync();
    }
}