using System.Security.Claims;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PatiRandevu.Data;
using PatiRandevu.Models;
using PatiRandevu.Services;

namespace PatiRandevu.Controllers;

[Authorize]
public sealed class PetsController(ClinicDb db, ClinicQueries queries, CatalogService catalog, ClinicClock clock) : Controller
{
    private const string PetEditors = Roles.Member + "," + Roles.Admin;

    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(await queries.Pets(User).AsNoTracking().Include(p => p.Owner)
            .OrderBy(p => p.Name).ThenBy(p => p.Id).ToListAsync(ct));

    [Authorize(Roles = PetEditors)]
    public async Task<IActionResult> Edit(int? id, CancellationToken ct)
    {
        PrepareForm(id);
        if (!id.HasValue) return User.IsInRole(Roles.Member) ? View(new PetInput()) : Forbid();
        var pet = await queries.Pets(User).AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct);
        if (pet is null) return NotFound();
        return View(new PetInput
        {
            Name = pet.Name, Species = pet.Species, Breed = pet.Breed, BirthDate = pet.BirthDate, WeightKg = pet.WeightKg
        });
    }

    [Authorize(Roles = PetEditors), HttpPost]
    public async Task<IActionResult> Edit(int? id, PetInput input, CancellationToken ct)
    {
        PrepareForm(id);
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!id.HasValue && (!User.IsInRole(Roles.Member) || actorId is null)) return Forbid();

        var pet = id.HasValue ? await queries.Pets(User).SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct)
            : new Pet { OwnerId = actorId! };
        if (pet is null) return NotFound();
        if (input.BirthDate > clock.Today) ModelState.AddModelError(nameof(input.BirthDate), "Doğum tarihi gelecekte olamaz.");
        if (!ModelState.IsValid) return View(input);

        pet.Name = input.Name.Trim();
        pet.Species = input.Species.Trim();
        pet.Breed = input.Breed.Trim();
        pet.BirthDate = input.BirthDate!.Value;
        pet.WeightKg = input.WeightKg;
        if (!id.HasValue) db.Pets.Add(pet);
        await db.SaveChangesAsync(ct);
        TempData["Success"] = "Evcil hayvan kaydedildi.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = PetEditors), HttpPost]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var pet = await queries.Pets(User).SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct);
        if (pet is null) return NotFound();
        var error = await catalog.ArchiveAsync(pet, ct);
        TempData[error is null ? "Success" : "Error"] = error ?? "Evcil hayvan arşivlendi.";
        return RedirectToAction(nameof(Index));
    }

    private void PrepareForm(int? id)
    {
        ViewBag.Id = id;
        ViewBag.LatestBirthDate = clock.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}
