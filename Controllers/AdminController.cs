using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PatiRandevu.Data;
using PatiRandevu.Models;
using PatiRandevu.Services;

namespace PatiRandevu.Controllers;

[Authorize(Roles = Roles.Admin)]
public sealed class AdminController(ClinicDb db, CatalogService catalog) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewBag.Pets = await db.Pets.CountAsync(x => x.IsActive, ct);
        ViewBag.Vets = await db.Veterinarians.CountAsync(x => x.IsActive, ct);
        ViewBag.Services = await db.Services.CountAsync(x => x.IsActive, ct);
        return View(await db.Appointments.CountAsync(x => x.Status == AppointmentStatus.Pending, ct));
    }

    public async Task<IActionResult> Services(CancellationToken ct) =>
        View(await db.Services.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync(ct));

    public async Task<IActionResult> Service(int? id, CancellationToken ct)
    {
        if (!id.HasValue) return View(new ServiceInput());
        var service = await db.Services.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct);
        if (service is null) return NotFound();
        ViewBag.Id = id;
        return View(new ServiceInput { Name = service.Name, DurationMinutes = service.DurationMinutes, Price = service.PriceKurus / 100m });
    }

    [HttpPost]
    public async Task<IActionResult> Service(int? id, ServiceInput input, CancellationToken ct)
    {
        ViewBag.Id = id;
        if (decimal.Round(input.Price, 2) != input.Price)
            ModelState.AddModelError(nameof(input.Price), "Ücret en fazla iki ondalık basamak içerebilir.");
        if (!ModelState.IsValid) return View(input);

        var service = id.HasValue ? await db.Services.SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct)
            : new ClinicalService();
        if (service is null) return NotFound();
        service.Name = input.Name.Trim();
        service.DurationMinutes = input.DurationMinutes;
        service.PriceKurus = (int)(input.Price * 100);
        if (!id.HasValue) db.Services.Add(service);
        await db.SaveChangesAsync(ct);
        TempData["Success"] = "Hizmet kaydedildi.";
        return RedirectToAction(nameof(Services));
    }

    [HttpPost]
    public async Task<IActionResult> DeleteService(int id, CancellationToken ct)
    {
        var service = await db.Services.SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct);
        if (service is null) return NotFound();
        SetOperationMessage(await catalog.ArchiveAsync(service, ct), "Hizmet arşivlendi.");
        return RedirectToAction(nameof(Services));
    }

    public async Task<IActionResult> Veterinarians(CancellationToken ct) =>
        View(await ActiveVeterinarians().AsNoTracking().OrderBy(x => x.User.FullName).ToListAsync(ct));

    public async Task<IActionResult> Veterinarian(int? id, CancellationToken ct)
    {
        var vet = id.HasValue ? await ActiveVeterinarians().SingleOrDefaultAsync(x => x.Id == id, ct) : null;
        if (id.HasValue && vet is null) return NotFound();
        await PrepareVeterinarianAsync(id, vet?.User.Email, ct);
        return View(vet is null ? new VeterinarianInput() : new VeterinarianInput
        {
            FullName = vet.User.FullName, Specialties = vet.Specialties,
            ServiceIds = vet.Services.Where(s => s.ClinicalService.IsActive).Select(s => s.ClinicalServiceId).ToArray()
        });
    }

    [HttpPost]
    public async Task<IActionResult> Veterinarian(int? id, VeterinarianInput input, CancellationToken ct)
    {
        var vet = id.HasValue ? await ActiveVeterinarians().SingleOrDefaultAsync(x => x.Id == id, ct) : null;
        if (id.HasValue && vet is null) return NotFound();
        if (ModelState.IsValid)
        {
            var error = await catalog.SaveVeterinarianAsync(vet, input, ct);
            if (error is null)
            {
                TempData["Success"] = "Veteriner kaydedildi.";
                return RedirectToAction(nameof(Veterinarians));
            }
            ModelState.AddModelError("", error);
        }

        await PrepareVeterinarianAsync(id, vet?.User.Email, ct);
        return View(input);
    }

    [HttpPost]
    public async Task<IActionResult> DeleteVeterinarian(int id, CancellationToken ct)
    {
        var vet = await ActiveVeterinarians().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (vet is null) return NotFound();
        SetOperationMessage(await catalog.ArchiveAsync(vet, ct), "Veteriner arşivlendi.");
        return RedirectToAction(nameof(Veterinarians));
    }

    public async Task<IActionResult> Hours(int? veterinarianId, CancellationToken ct)
    {
        if (!await PrepareHoursAsync(veterinarianId, ct)) return NotFound();

        var hours = veterinarianId.HasValue
            ? await db.VeterinarianHours.Where(x => x.VeterinarianId == veterinarianId)
                .ToDictionaryAsync(x => x.Day, x => new HoursInput
                { IsOpen = true, OpensAt = x.OpensAt, ClosesAt = x.ClosesAt }, ct)
            : await db.ClinicHours.ToDictionaryAsync(x => x.Day, x => new HoursInput
                { IsOpen = true, OpensAt = x.OpensAt, ClosesAt = x.ClosesAt }, ct);

        return View(hours);
    }

    [HttpPost]
    public async Task<IActionResult> Hours(int? veterinarianId, [BindRequired] DayOfWeek day, HoursInput input, CancellationToken ct)
    {
        if (!Enum.IsDefined(day) || !ModelState.IsValid) return BadRequest();
        var error = await catalog.SaveHoursAsync(veterinarianId, day, input, ct);
        SetOperationMessage(error, "Çalışma saatleri kaydedildi.");
        return RedirectToAction(nameof(Hours), new { veterinarianId });
    }

    private IQueryable<Veterinarian> ActiveVeterinarians() => db.Veterinarians.Where(x => x.IsActive)
        .Include(x => x.User).Include(x => x.Services).ThenInclude(x => x.ClinicalService);

    private async Task PrepareVeterinarianAsync(int? id, string? email, CancellationToken ct)
    {
        ViewBag.Id = id;
        ViewBag.Email = email;
        ViewBag.Services = await db.Services.Where(x => x.IsActive).OrderBy(x => x.Name)
            .Select(x => new SelectListItem(x.Name, x.Id.ToString())).ToListAsync(ct);
    }

    private async Task<bool> PrepareHoursAsync(int? vetId, CancellationToken ct)
    {
        ViewBag.VeterinarianId = vetId;
        if (!vetId.HasValue) return true;
        var name = await db.Veterinarians.Where(x => x.IsActive && x.Id == vetId)
            .Select(x => x.User.FullName).SingleOrDefaultAsync(ct);
        ViewBag.VeterinarianName = name;
        return name is not null;
    }

    private void SetOperationMessage(string? error, string success) =>
        TempData[error is null ? "Success" : "Error"] = error ?? success;
}
