using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PatiRandevu.Data;
using PatiRandevu.Models;

namespace PatiRandevu.Services;

public sealed record BookingResult(AppointmentDto? Appointment, string? Error, bool Missing = false);

public sealed class BookingService(ClinicDb db, ClinicQueries queries, ClinicClock clock)
{
    private const int SlotMinutes = 15;
    private IQueryable<Appointment> Reserved => db.Appointments.Where(x =>
        x.Status == AppointmentStatus.Pending || x.Status == AppointmentStatus.Approved
        || x.Status == AppointmentStatus.Completed);

    public async Task<List<SlotDto>?> SlotsAsync(int serviceId, DateOnly date, CancellationToken ct, int? petId = null, Appointment? editing = null)
    {
        var service = await db.Services.AsNoTracking().SingleOrDefaultAsync(x => x.Id == serviceId && x.IsActive, ct);
        if (service is null) return null;
        if (date < clock.Today || date > clock.Today.AddDays(90)) return [];

        var clinic = await db.ClinicHours.FindAsync([date.DayOfWeek], ct);
        if (clinic is null) return [];
        var shifts = await db.VeterinarianHours.AsNoTracking()
            .Where(h => h.Day == date.DayOfWeek && h.Veterinarian.IsActive
                && h.Veterinarian.Services.Any(s => s.ClinicalServiceId == serviceId))
            .Select(h => new { h.VeterinarianId, h.Veterinarian.User.FullName, h.OpensAt, h.ClosesAt }).ToListAsync(ct);
        if (shifts.Count == 0) return [];

        var duration = editing?.ClinicalServiceId == serviceId ? (int)(editing.EndsAt - editing.StartsAt).TotalMinutes : service.DurationMinutes;
        var editingId = editing?.Id;
        var vetIds = shifts.Select(shift => shift.VeterinarianId).ToArray();
        var from = date.ToDateTime(TimeOnly.MinValue);
        var to = from.AddDays(1);
        var reservations = await Reserved.AsNoTracking()
            .Where(a => a.Id != editingId && a.StartsAt < to && a.EndsAt > from
                && (vetIds.Contains(a.VeterinarianId) || a.PetId == petId))
            .Select(a => new { a.PetId, a.VeterinarianId, a.StartsAt, a.EndsAt }).ToListAsync(ct);
        List<SlotDto> slots = [];
        var now = clock.Now;
        foreach (var shift in shifts)
        {
            var first = date.ToDateTime(shift.OpensAt > clinic.OpensAt ? shift.OpensAt : clinic.OpensAt);
            var last = date.ToDateTime(shift.ClosesAt < clinic.ClosesAt ? shift.ClosesAt : clinic.ClosesAt);
            for (var start = first; start.AddMinutes(duration) <= last; start = start.AddMinutes(SlotMinutes))
            {
                var end = start.AddMinutes(duration);
                if (start <= now || reservations.Any(a => (a.VeterinarianId == shift.VeterinarianId || a.PetId == petId)
                    && a.StartsAt < end && a.EndsAt > start))
                    continue;
                slots.Add(new(shift.VeterinarianId, shift.FullName, date, TimeOnly.FromDateTime(start),
                    TimeOnly.FromDateTime(end)));
            }
        }

        return slots.OrderBy(s => s.Time).ThenBy(s => s.Veterinarian).ToList();
    }

    public async Task<BookingResult> SaveAsync(ClaimsPrincipal actor, BookingInput input, int? id, CancellationToken ct)
    {
        var actorId = actor.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actorId is null || !CanBook(actor)) return new(null, "Randevu işlemi için yetkiniz yok.", true);

        if (input.Date is not { } date || input.Time is not { } time || date > clock.Today.AddDays(90)
            || date < clock.Today || date.ToDateTime(time) <= clock.Now)
            return new(null, "Gelecek 90 gün içinde ileri bir tarih ve saat seçin.");

        // SQLite yazma işlemi başta kilitlenir. İki istek aynı boşluğu birlikte ayıramaz.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        Appointment? appointment = null;
        if (id.HasValue)
        {
            appointment = await queries.Appointments(actor).SingleOrDefaultAsync(x => x.Id == id.Value, ct);
            if (appointment is null) return new(null, "Randevu bulunamadı.", true);
            if (appointment.Status != AppointmentStatus.Pending || appointment.StartsAt <= clock.Now)
                return new(null, "Yalnızca henüz başlamamış bekleyen randevular düzenlenebilir.");
        }

        var pet = await db.Pets.SingleOrDefaultAsync(x => x.Id == input.PetId && x.IsActive
            && (actor.IsInRole(Roles.Admin) || x.OwnerId == actorId), ct);
        if (pet is null) return new(null, "Evcil hayvan bulunamadı.", true);
        var service = await db.Services.SingleOrDefaultAsync(x => x.Id == input.ClinicalServiceId && x.IsActive, ct);
        var vet = await db.Veterinarians.AsNoTracking().SingleOrDefaultAsync(v => v.Id == input.VeterinarianId
            && v.IsActive && v.Services.Any(s => s.ClinicalServiceId == input.ClinicalServiceId), ct);
        if (service is null || vet is null) return new(null, "Bu hizmet için aktif bir veteriner seçin.");

        var startsAt = date.ToDateTime(time);
        // Aynı hizmetle düzenlenen randevunun ilk ücret ve süre bilgisi korunur.
        var sameService = appointment?.ClinicalServiceId == service.Id;
        var duration = sameService ? (appointment!.EndsAt - appointment.StartsAt).TotalMinutes : service.DurationMinutes;
        var endsAt = startsAt.AddMinutes(duration);
        var clinic = await db.ClinicHours.FindAsync([date.DayOfWeek], ct);
        var shift = await db.VeterinarianHours.FindAsync([vet.Id, date.DayOfWeek], ct);
        if (clinic is null || shift is null || startsAt < date.ToDateTime(clinic.OpensAt)
            || startsAt < date.ToDateTime(shift.OpensAt) || endsAt > date.ToDateTime(clinic.ClosesAt)
            || endsAt > date.ToDateTime(shift.ClosesAt))
            return new(null, "Randevu, hizmet süresiyle birlikte klinik ve hekim çalışma saatlerine sığmalı.");

        var shiftStart = shift.OpensAt > clinic.OpensAt ? shift.OpensAt : clinic.OpensAt;
        if ((time - shiftStart).Ticks % TimeSpan.FromMinutes(SlotMinutes).Ticks != 0)
            return new(null, "Ortak çalışma aralığının başlangıcından itibaren 15 dakikalık aralıklardan birini seçin.");

        if (await Reserved.AnyAsync(a => a.Id != id && (a.VeterinarianId == vet.Id || a.PetId == pet.Id)
            && a.StartsAt < endsAt && a.EndsAt > startsAt, ct))
            return new(null, "Bu saat, hekim veya evcil hayvanın başka bir randevusuyla çakışıyor.");

        if (appointment is null)
        {
            appointment = new Appointment { Status = AppointmentStatus.Pending };
            db.Appointments.Add(appointment);
        }

        appointment.PetId = pet.Id;
        appointment.VeterinarianId = vet.Id;
        appointment.ClinicalServiceId = service.Id;
        appointment.StartsAt = startsAt;
        appointment.EndsAt = endsAt;
        if (!sameService) appointment.PriceKurus = service.PriceKurus;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new(ToDto(appointment), null);
    }

    public async Task<BookingResult> UpdateStatusAsync(ClaimsPrincipal actor, int id,
        AppointmentStatus status, string? note, CancellationToken ct)
    {
        if (!actor.IsInRole(Roles.Admin) && !actor.IsInRole(Roles.Veterinarian))
            return new(null, "Randevu bulunamadı.", true);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var appointment = await queries.Appointments(actor).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (appointment is null) return new(null, "Randevu bulunamadı.", true);

        switch (status)
        {
            case AppointmentStatus.Approved when appointment.Status == AppointmentStatus.Pending && appointment.StartsAt > clock.Now:
            case AppointmentStatus.Rejected when appointment.Status == AppointmentStatus.Pending:
                appointment.Status = status;
                break;
            case AppointmentStatus.Completed when (appointment.Status == AppointmentStatus.Approved
                || appointment.Status == AppointmentStatus.Completed) && appointment.EndsAt <= clock.Now:
                if (string.IsNullOrWhiteSpace(note) || note.Trim().Length > 2000)
                    return new(null, "1–2000 karakter arasında bir muayene notu yazın.");
                appointment.Status = status;
                appointment.ExamNote = note.Trim();
                break;
            default:
                return new(null, "Randevu durumuna veya saatine göre bu işlem yapılamıyor.");
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new(ToDto(appointment), null);
    }

    public async Task<BookingResult> DeleteAsync(ClaimsPrincipal actor, int id, CancellationToken ct)
    {
        if (!CanBook(actor)) return new(null, "Randevu bulunamadı.", true);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var appointment = await queries.Appointments(actor).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (appointment is null) return new(null, "Randevu bulunamadı.", true);
        if (!actor.IsInRole(Roles.Admin) && (appointment.Status != AppointmentStatus.Pending || appointment.StartsAt <= clock.Now))
            return new(null, "Yalnızca henüz başlamamış bekleyen randevular silinebilir.");
        db.Appointments.Remove(appointment);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new(ToDto(appointment), null);
    }

    private static bool CanBook(ClaimsPrincipal actor) =>
        actor.IsInRole(Roles.Admin) || actor.IsInRole(Roles.Member);

    public static AppointmentDto ToDto(Appointment a) => new(a.Id, a.PetId, a.VeterinarianId,
        a.ClinicalServiceId, a.StartsAt, a.EndsAt, (int)(a.EndsAt - a.StartsAt).TotalMinutes,
        a.PriceKurus / 100m, a.Status);
}
