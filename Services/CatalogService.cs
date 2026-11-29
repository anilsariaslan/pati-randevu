using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PatiRandevu.Data;
using PatiRandevu.Models;

namespace PatiRandevu.Services;

public sealed class CatalogService(ClinicDb db, ClinicClock clock, UserManager<ClinicUser> users)
{
    private IQueryable<Appointment> FutureBookings => db.Appointments.Where(a => a.EndsAt > clock.Now
        && (a.Status == AppointmentStatus.Pending || a.Status == AppointmentStatus.Approved));

    public async Task<string?> SaveVeterinarianAsync(Veterinarian? vet, VeterinarianInput input, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var selected = input.ServiceIds.Distinct().ToArray();
        if (selected.Length == 0 || selected.Length != await db.Services.CountAsync(x => x.IsActive && selected.Contains(x.Id), ct))
            return "En az bir geçerli hizmet seçin.";

        if (vet is null)
        {
            if (string.IsNullOrWhiteSpace(input.Email) || string.IsNullOrWhiteSpace(input.Password)
                || input.Password.Length < 8)
                return "Hekim hesabı için e-posta ve en az 8 karakterlik şifre girin.";

            var email = input.Email.Trim();
            var user = new ClinicUser { UserName = email, Email = email, FullName = input.FullName.Trim() };
            var created = await users.CreateAsync(user, input.Password);
            if (!created.Succeeded) return Describe(created);
            var role = await users.AddToRoleAsync(user, Roles.Veterinarian);
            if (!role.Succeeded) return Describe(role);

            vet = new Veterinarian { UserId = user.Id };
            db.Veterinarians.Add(vet);
            foreach (var hours in await db.ClinicHours.AsNoTracking().ToListAsync(ct))
            {
                vet.Hours.Add(new VeterinarianHours
                {
                    Day = hours.Day, OpensAt = hours.OpensAt, ClosesAt = hours.ClosesAt
                });
            }
        }
        else
        {
            if (!await db.Veterinarians.AnyAsync(x => x.Id == vet.Id && x.IsActive, ct))
                return "Hekim artık aktif değil.";
            if (await FutureBookings.AnyAsync(a => a.VeterinarianId == vet.Id && !selected.Contains(a.ClinicalServiceId), ct))
                return "Gelecek randevusu bulunan bir hizmet hekimden kaldırılamaz.";

            vet.User.FullName = input.FullName.Trim();
            vet.Services.RemoveAll(x => !selected.Contains(x.ClinicalServiceId));
        }

        vet.Specialties = input.Specialties.Trim();
        var existing = vet.Services.Select(s => s.ClinicalServiceId).ToHashSet();
        foreach (var serviceId in selected.Where(id => !existing.Contains(id)))
            vet.Services.Add(new VeterinarianService { ClinicalServiceId = serviceId });

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return null;
    }

    public async Task<string?> SaveHoursAsync(int? veterinarianId, DayOfWeek day, HoursInput input, CancellationToken ct)
    {
        if (input.IsOpen && input.OpensAt >= input.ClosesAt)
            return "Bitiş saati başlangıç saatinden sonra olmalı.";

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (veterinarianId.HasValue && !await db.Veterinarians.AnyAsync(x => x.Id == veterinarianId && x.IsActive, ct))
            return "Hekim bulunamadı.";
        var future = await FutureBookings.Where(a => !veterinarianId.HasValue || a.VeterinarianId == veterinarianId)
            .Select(a => new { a.StartsAt, a.EndsAt }).ToListAsync(ct);
        if (future.Any(a => a.StartsAt.DayOfWeek == day
            && (!input.IsOpen || TimeOnly.FromDateTime(a.StartsAt) < input.OpensAt
                || TimeOnly.FromDateTime(a.EndsAt) > input.ClosesAt)))
            return "Yeni çalışma saatlerinin dışında kalan gelecek randevuları var.";

        if (veterinarianId is int vetId)
        {
            var row = await db.VeterinarianHours.FindAsync([vetId, day], ct);
            if (!input.IsOpen)
            {
                if (row is not null) db.VeterinarianHours.Remove(row);
            }
            else if (row is null)
                db.VeterinarianHours.Add(new VeterinarianHours
                {
                    VeterinarianId = vetId, Day = day, OpensAt = input.OpensAt, ClosesAt = input.ClosesAt
                });
            else
            {
                row.OpensAt = input.OpensAt;
                row.ClosesAt = input.ClosesAt;
            }
        }
        else
        {
            var row = await db.ClinicHours.FindAsync([day], ct);
            if (!input.IsOpen)
            {
                if (row is not null) db.ClinicHours.Remove(row);
            }
            else if (row is null)
                db.ClinicHours.Add(new ClinicHours { Day = day, OpensAt = input.OpensAt, ClosesAt = input.ClosesAt });
            else
            {
                row.OpensAt = input.OpensAt;
                row.ClosesAt = input.ClosesAt;
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return null;
    }

    public async Task<string?> ArchiveAsync<T>(T entity, CancellationToken ct) where T : class
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var conflict = entity switch
        {
            ClinicalService s => await FutureBookings.AnyAsync(a => a.ClinicalServiceId == s.Id, ct),
            Veterinarian v => await FutureBookings.AnyAsync(a => a.VeterinarianId == v.Id, ct),
            Pet p => await FutureBookings.AnyAsync(a => a.PetId == p.Id, ct),
            _ => throw new ArgumentException("Bu kayıt arşivlenemez.", nameof(entity))
        };
        if (conflict) return "Kayıt, bekleyen veya onaylı bir gelecek randevusuna bağlı.";

        switch (entity)
        {
            case ClinicalService service:
                service.IsActive = false;
                break;
            case Veterinarian vet:
                vet.IsActive = false;
                var stampUpdate = await users.UpdateSecurityStampAsync(vet.User);
                if (!stampUpdate.Succeeded) return Describe(stampUpdate);
                break;
            case Pet pet:
                pet.IsActive = false;
                break;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return null;
    }

    private static string Describe(IdentityResult result) =>
        string.Join(" ", result.Errors.Select(e => e.Code is "DuplicateUserName" or "DuplicateEmail"
            ? "Bu e-posta adresi zaten kullanılıyor." : e.Description));
}
