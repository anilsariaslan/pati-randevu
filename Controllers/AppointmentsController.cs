using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PatiRandevu.Data;
using PatiRandevu.Models;
using PatiRandevu.Services;

namespace PatiRandevu.Controllers;

[Authorize]
public sealed class AppointmentsController(ClinicDb db, ClinicQueries queries, BookingService booking, ClinicClock clock) : Controller
{
    private const string BookingRoles = Roles.Member + "," + Roles.Admin;

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        return View(await VisibleAppointments().OrderByDescending(a => a.StartsAt).ToListAsync(ct));
    }

    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var appointment = await VisibleAppointments().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (appointment is null) return NotFound();
        ViewBag.Now = clock.Now;
        return View(appointment);
    }

    [Authorize(Roles = BookingRoles)]
    public async Task<IActionResult> Edit(int? id, CancellationToken ct)
    {
        BookingInput input = new() { Date = clock.Today };
        if (id.HasValue)
        {
            var existing = await queries.Appointments(User).AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
            if (existing is null) return NotFound();
            if (existing.Status != AppointmentStatus.Pending || existing.StartsAt <= clock.Now)
                return RedirectToAction(nameof(Details), new { id });
            input = new BookingInput
            {
                Date = DateOnly.FromDateTime(existing.StartsAt), Time = TimeOnly.FromDateTime(existing.StartsAt),
                PetId = existing.PetId, VeterinarianId = existing.VeterinarianId, ClinicalServiceId = existing.ClinicalServiceId
            };
        }
        await PrepareAsync(id, ct);
        return View(input);
    }

    [HttpPost, Authorize(Roles = BookingRoles)]
    public async Task<IActionResult> Edit(int? id, BookingInput input, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var result = await booking.SaveAsync(User, input, id, ct);
            if (result.Missing) return NotFound();
            if (result.Appointment is { } appointment)
            {
                TempData["Success"] = "Randevu kaydedildi ve onay bekliyor.";
                return RedirectToAction(nameof(Details), new { appointment.Id });
            }
            ModelState.AddModelError("", result.Error!);
        }
        await PrepareAsync(id, ct);
        return View(input);
    }

    [HttpPost, Authorize(Roles = Roles.Staff)]
    public async Task<IActionResult> Decide(int id, [BindRequired] bool approve, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        return FromResult(await booking.UpdateStatusAsync(User, id,
            approve ? AppointmentStatus.Approved : AppointmentStatus.Rejected, null, ct), id, "Randevu durumu güncellendi.");
    }

    [HttpPost, Authorize(Roles = Roles.Staff)]
    public async Task<IActionResult> Complete(int id, ExamInput input, CancellationToken ct) =>
        FromResult(await booking.UpdateStatusAsync(User, id, AppointmentStatus.Completed, input.Note, ct),
            id, "Muayene notu kaydedildi.");

    [HttpPost, Authorize(Roles = BookingRoles)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var result = await booking.DeleteAsync(User, id, ct);
        if (result.Appointment is null) return FromResult(result, id, "");
        TempData["Success"] = "Randevu silindi.";
        return RedirectToAction(nameof(Index));
    }

    private IActionResult FromResult(BookingResult result, int id, string success)
    {
        if (result.Missing) return NotFound();
        TempData[result.Error is null ? "Success" : "Error"] = result.Error ?? success;
        return RedirectToAction(nameof(Details), new { id });
    }

    private IQueryable<Appointment> VisibleAppointments() => queries.Appointments(User).AsNoTracking()
        .Include(x => x.Pet).Include(x => x.ClinicalService).Include(x => x.Veterinarian).ThenInclude(x => x.User);

    private async Task PrepareAsync(int? id, CancellationToken ct)
    {
        ViewBag.Id = id;
        ViewBag.MinDate = clock.Today.ToString("yyyy-MM-dd");
        ViewBag.MaxDate = clock.Today.AddDays(90).ToString("yyyy-MM-dd");
        var pets = await queries.Pets(User).Where(x => x.IsActive).OrderBy(x => x.Name)
            .Select(x => new SelectListItem(x.Name + " · " + x.Owner.FullName, x.Id.ToString())).ToListAsync(ct);
        ViewBag.Pets = pets;
        ViewBag.HasPets = pets.Count > 0;
        ViewBag.Services = await db.Services.Where(x => x.IsActive).OrderBy(x => x.Name)
            .Select(x => new SelectListItem(x.Name, x.Id.ToString())).ToListAsync(ct);
        ViewBag.Veterinarians = (await queries.VeterinariansAsync(null, ct))
            .Select(x => new SelectListItem(x.Name, x.Id.ToString())).ToList();
    }
}
