using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PatiRandevu.Data;
using PatiRandevu.Models;

namespace PatiRandevu.Controllers;

[Authorize(Roles = Roles.Admin)]
public sealed class AdminController(ClinicDb db) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewBag.Pets = await db.Pets.CountAsync(x => x.IsActive, ct);
        ViewBag.Vets = await db.Veterinarians.CountAsync(x => x.IsActive, ct);
        ViewBag.Services = await db.Services.CountAsync(x => x.IsActive, ct);
        return View(await db.Appointments.CountAsync(x => x.Status == AppointmentStatus.Pending, ct));
    }
}
