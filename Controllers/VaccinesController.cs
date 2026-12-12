using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PatiRandevu.Data;
using PatiRandevu.Models;
using PatiRandevu.Services;

namespace PatiRandevu.Controllers;

[Authorize]
public sealed class VaccinesController(ClinicDb db, ClinicQueries queries, ClinicClock clock) : Controller
{
    public async Task<IActionResult> Index(int petId, CancellationToken ct)
    {
        if (!await PreparePetAsync(petId, ct)) return NotFound();
        var vaccines = await queries.VaccinesAsync(User, petId, false, ct);
        return vaccines is null ? NotFound() : View(vaccines);
    }

    [Authorize(Roles = Roles.Staff)]
    public async Task<IActionResult> Edit(int petId, int? id, CancellationToken ct)
    {
        if (!await PreparePetAsync(petId, ct)) return NotFound();
        ViewBag.Id = id;
        if (!id.HasValue) return View(new VaccineInput { GivenOn = clock.Today });
        var vaccine = await db.Vaccinations.AsNoTracking().SingleOrDefaultAsync(v => v.Id == id && v.PetId == petId, ct);
        if (vaccine is null) return NotFound();
        return View(new VaccineInput { Name = vaccine.Name, GivenOn = vaccine.GivenOn, NextDoseOn = vaccine.NextDoseOn });
    }

    [Authorize(Roles = Roles.Staff), HttpPost]
    public async Task<IActionResult> Edit(int petId, int? id, VaccineInput input, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await PreparePetAsync(petId, ct)) return NotFound();
        ViewBag.Id = id;
        var vaccine = id.HasValue ? await db.Vaccinations.SingleOrDefaultAsync(v => v.Id == id && v.PetId == petId, ct)
            : new Vaccination { PetId = petId };
        if (vaccine is null) return NotFound();
        if (input.GivenOn > clock.Today)
            ModelState.AddModelError(nameof(input.GivenOn), "Uygulama tarihi gelecekte olamaz.");
        if (input.NextDoseOn <= input.GivenOn)
            ModelState.AddModelError(nameof(input.NextDoseOn), "Sonraki doz uygulama tarihinden sonra olmalı.");
        if (!ModelState.IsValid) return View(input);

        vaccine.Name = input.Name.Trim();
        vaccine.GivenOn = input.GivenOn!.Value;
        vaccine.NextDoseOn = input.NextDoseOn;
        if (!id.HasValue) db.Vaccinations.Add(vaccine);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Success"] = "Aşı kaydı kaydedildi.";
        return RedirectToAction(nameof(Index), new { petId });
    }

    [Authorize(Roles = Roles.Staff), HttpPost]
    public async Task<IActionResult> Delete(int petId, int id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await queries.Pets(User).AnyAsync(p => p.Id == petId, ct)) return NotFound();
        var vaccine = await db.Vaccinations.SingleOrDefaultAsync(v => v.Id == id && v.PetId == petId, ct);
        if (vaccine is null) return NotFound();
        db.Vaccinations.Remove(vaccine);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        TempData["Success"] = "Aşı kaydı silindi.";
        return RedirectToAction(nameof(Index), new { petId });
    }

    private async Task<bool> PreparePetAsync(int petId, CancellationToken ct)
    {
        var name = await queries.Pets(User).Where(p => p.Id == petId).Select(p => p.Name).SingleOrDefaultAsync(ct);
        ViewBag.PetId = petId;
        ViewBag.PetName = name;
        ViewBag.LatestGivenOn = clock.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return name is not null;
    }
}
