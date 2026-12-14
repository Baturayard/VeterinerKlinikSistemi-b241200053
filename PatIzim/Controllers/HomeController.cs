using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PatIzim.Data;
using PatIzim.Models;
using PatIzim.Models.ViewModels;
using System.Diagnostics;

namespace PatIzim.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _context;

    public HomeController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var model = new HomeViewModel
        {
            Clinic = await _context.Clinics
                .AsNoTracking()
                .FirstOrDefaultAsync(),

            Services = await _context.Services
                .AsNoTracking()
                .Where(s => s.IsActive)
                .OrderBy(s => s.Name)
                .ToListAsync(),

            Veterinarians = await _context.Veterinarians
                .AsNoTracking()
                .Where(v => v.IsActive)
                .Include(v => v.VeterinarianServices)
                    .ThenInclude(vs => vs.Service)
                .OrderBy(v => v.FullName)
                .ToListAsync()
        };

        return View(model);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel
        {
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
        });
    }

    [AllowAnonymous]
    public IActionResult About()
    {
        return View();
    }
}
