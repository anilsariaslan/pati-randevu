using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PatiRandevu.Models;

namespace PatiRandevu.Data;

public sealed class ClinicDb(DbContextOptions<ClinicDb> options) : IdentityDbContext<ClinicUser>(options)
{
    public DbSet<ClinicalService> Services => Set<ClinicalService>();
    public DbSet<Veterinarian> Veterinarians => Set<Veterinarian>();
    public DbSet<ClinicHours> ClinicHours => Set<ClinicHours>();
    public DbSet<VeterinarianHours> VeterinarianHours => Set<VeterinarianHours>();
    public DbSet<VeterinarianService> VeterinarianServices => Set<VeterinarianService>();
    public DbSet<Pet> Pets => Set<Pet>();
    public DbSet<Vaccination> Vaccinations => Set<Vaccination>();
    public DbSet<Appointment> Appointments => Set<Appointment>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<ClinicHours>().HasKey(x => x.Day);
        builder.Entity<VeterinarianHours>().HasKey(x => new { x.VeterinarianId, x.Day });
        builder.Entity<VeterinarianService>().HasKey(x => new { x.VeterinarianId, x.ClinicalServiceId });
        builder.Entity<Veterinarian>().HasOne(x => x.User).WithOne()
            .HasForeignKey<Veterinarian>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Pet>().HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Appointment>().HasOne(x => x.Pet).WithMany().OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Appointment>().HasOne(x => x.Veterinarian).WithMany().OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Appointment>().HasOne(x => x.ClinicalService).WithMany().OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Appointment>().HasIndex(x => new { x.VeterinarianId, x.StartsAt });
        builder.Entity<Appointment>().HasIndex(x => new { x.PetId, x.StartsAt });
        builder.Entity<Vaccination>().HasIndex(x => new { x.PetId, x.NextDoseOn });

        builder.Entity<ClinicHours>().HasData(
            Enumerable.Range(1, 6).Select(day => new ClinicHours
            {
                Day = (DayOfWeek)day, OpensAt = new(9, 0), ClosesAt = new(day == 6 ? 14 : 18, 0)
            }));
        builder.Entity<ClinicalService>().HasData(
            new ClinicalService { Id = 1, Name = "Genel muayene", DurationMinutes = 30, PriceKurus = 85000 },
            new ClinicalService { Id = 2, Name = "Aşı uygulaması", DurationMinutes = 15, PriceKurus = 65000 },
            new ClinicalService { Id = 3, Name = "Diş temizliği", DurationMinutes = 60, PriceKurus = 220000 });
    }
}
