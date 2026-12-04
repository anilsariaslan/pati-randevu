using System.Security.Claims;
using PatiRandevu.Data;
using PatiRandevu.Models;

namespace PatiRandevu.Services;

public sealed class ClinicQueries(ClinicDb db)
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
}
