using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PatiRandevu.Data;
using PatiRandevu.Models;

namespace PatiRandevu.Services;

public sealed record VeterinarianDto(int Id, string Name, string Specialties);
public sealed record SlotDto(int VeterinarianId, string Veterinarian, DateOnly Date, TimeOnly Time, TimeOnly EndsAt);
public sealed record VaccineDto(int Id, string Name, DateOnly GivenOn, DateOnly? NextDoseOn, bool Upcoming);
public sealed record AppointmentDto(int Id, int PetId, int VeterinarianId, int ClinicalServiceId,
    DateTime StartsAt, DateTime EndsAt, int DurationMinutes, decimal Price, AppointmentStatus Status);

public sealed class ClinicQueries(ClinicDb db, ClinicClock clock)
{
    public IQueryable<Pet> Pets(ClaimsPrincipal actor)
    {
        var actorId = actor.FindFirstValue(ClaimTypes.NameIdentifier);
        var pets = db.Pets.AsQueryable();
        if (actorId is null) return pets.Where(x => false);
        if (actor.IsInRole(Roles.Admin)) return pets;
        if (actor.IsInRole(Roles.Veterinarian))
            return pets.Where(pet => db.Appointments.Any(a => a.PetId == pet.Id
                && a.Veterinarian.UserId == actorId && a.Veterinarian.IsActive
                && (a.Status == AppointmentStatus.Approved || a.Status == AppointmentStatus.Completed)));

        return actor.IsInRole(Roles.Member)
            ? pets.Where(x => x.OwnerId == actorId)
            : pets.Where(x => false);
    }

    public IQueryable<Appointment> Appointments(ClaimsPrincipal actor)
    {
        var actorId = actor.FindFirstValue(ClaimTypes.NameIdentifier);
        var appointments = db.Appointments.AsQueryable();
        if (actorId is null) return appointments.Where(x => false);
        if (actor.IsInRole(Roles.Admin)) return appointments;
        if (actor.IsInRole(Roles.Veterinarian))
            return appointments.Where(x => x.Veterinarian.UserId == actorId && x.Veterinarian.IsActive);

        return actor.IsInRole(Roles.Member)
            ? appointments.Where(x => x.Pet.OwnerId == actorId)
            : appointments.Where(x => false);
    }

    public Task<List<VeterinarianDto>> VeterinariansAsync(int? serviceId, CancellationToken ct)
    {
        return db.Veterinarians.AsNoTracking().Where(v => v.IsActive
                && (!serviceId.HasValue || v.Services.Any(s => s.ClinicalServiceId == serviceId
                    && s.ClinicalService.IsActive)))
            .OrderBy(v => v.User.FullName).Select(v => new VeterinarianDto(v.Id, v.User.FullName, v.Specialties))
            .ToListAsync(ct);
    }

    public async Task<List<VaccineDto>?> VaccinesAsync(ClaimsPrincipal actor, int petId,
        bool upcomingOnly, CancellationToken ct)
    {
        var pets = Pets(actor).Where(pet => pet.Id == petId);
        if (!await pets.AnyAsync(ct)) return null;
        var today = clock.Today;
        return await db.Vaccinations.AsNoTracking()
            .Where(v => pets.Any(pet => pet.Id == v.PetId) && (!upcomingOnly || v.NextDoseOn >= today))
            .OrderByDescending(v => v.GivenOn).ThenByDescending(v => v.Id)
            .Select(v => new VaccineDto(v.Id, v.Name, v.GivenOn, v.NextDoseOn, v.NextDoseOn >= today))
            .ToListAsync(ct);
    }
}
