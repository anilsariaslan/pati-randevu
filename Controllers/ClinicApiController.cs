using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PatiRandevu.Models;
using PatiRandevu.Services;

namespace PatiRandevu.Controllers;

[Authorize, ApiController, Route("api")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ClinicApiController(ClinicQueries queries, BookingService booking, ClinicClock clock) : ControllerBase
{
    [HttpGet("veterinarians")]
    public async Task<ActionResult<List<VeterinarianDto>>> Veterinarians([FromQuery] int? serviceId, CancellationToken ct)
    {
        if (serviceId is <= 0) return BadRequest(new { message = "Hizmet kimliği pozitif olmalı." });
        return Ok(await queries.VeterinariansAsync(serviceId, ct));
    }

    [HttpGet("availability")]
    public async Task<ActionResult<List<SlotDto>>> Availability(
        [FromQuery] int serviceId, [FromQuery] DateOnly? date,
        [FromQuery] int? petId, [FromQuery] int? appointmentId, CancellationToken ct)
    {
        var now = clock.Now;
        var today = DateOnly.FromDateTime(now);
        if (serviceId <= 0 || date is not { } day || day < today || day > today.AddDays(90))
            return BadRequest(new { message = "Hizmet ve gelecek 90 gün içindeki bir tarih gerekli." });
        if (petId is <= 0 || appointmentId is <= 0)
            return BadRequest(new { message = "Hayvan ve randevu kimlikleri pozitif olmalı." });
        if (petId.HasValue && !await queries.Pets(User).AnyAsync(p => p.Id == petId && p.IsActive, ct))
            return NotFound();

        Appointment? editing = null;
        if (appointmentId.HasValue)
        {
            editing = await queries.Appointments(User).AsNoTracking()
                .SingleOrDefaultAsync(a => a.Id == appointmentId && a.Status == AppointmentStatus.Pending
                    && a.StartsAt > now, ct);
            if (editing is null || (!User.IsInRole(Roles.Member) && !User.IsInRole(Roles.Admin))) return NotFound();
        }

        var slots = await booking.SlotsAsync(serviceId, day, ct, petId, editing);
        return slots is null ? NotFound() : Ok(slots);
    }

    [HttpGet("pets/{petId:int}/vaccinations")]
    public async Task<ActionResult<List<VaccineDto>>> Vaccinations(int petId, [FromQuery] bool upcomingOnly, CancellationToken ct)
    {
        var vaccines = await queries.VaccinesAsync(User, petId, upcomingOnly, ct);
        return vaccines is null ? NotFound() : Ok(vaccines);
    }
}
