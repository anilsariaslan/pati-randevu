using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace PatiRandevu.Models;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Veterinarian = "Veteriner";
    public const string Member = "Üye";
    public const string Staff = Admin + "," + Veterinarian;
}

public sealed class ClinicUser : IdentityUser
{
    [MaxLength(100)] public string FullName { get; set; } = "";
}

public sealed class ClinicalService
{
    public int Id { get; set; }
    [MaxLength(100)] public string Name { get; set; } = "";
    public int DurationMinutes { get; set; }
    public int PriceKurus { get; set; }
    public bool IsActive { get; set; } = true;
    public List<VeterinarianService> Veterinarians { get; set; } = [];
}

public sealed class Veterinarian
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public ClinicUser User { get; set; } = null!;
    [MaxLength(200)] public string Specialties { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public List<VeterinarianService> Services { get; set; } = [];
    public List<VeterinarianHours> Hours { get; set; } = [];
}

public sealed class VeterinarianService
{
    public int VeterinarianId { get; set; }
    public Veterinarian Veterinarian { get; set; } = null!;
    public int ClinicalServiceId { get; set; }
    public ClinicalService ClinicalService { get; set; } = null!;
}

public sealed class ClinicHours
{
    public DayOfWeek Day { get; set; }
    public TimeOnly OpensAt { get; set; }
    public TimeOnly ClosesAt { get; set; }
}

public sealed class VeterinarianHours
{
    public int VeterinarianId { get; set; }
    public Veterinarian Veterinarian { get; set; } = null!;
    public DayOfWeek Day { get; set; }
    public TimeOnly OpensAt { get; set; }
    public TimeOnly ClosesAt { get; set; }
}

public sealed class Pet
{
    public int Id { get; set; }
    public string OwnerId { get; set; } = "";
    public ClinicUser Owner { get; set; } = null!;
    [MaxLength(60)] public string Name { get; set; } = "";
    [MaxLength(60)] public string Species { get; set; } = "";
    [MaxLength(80)] public string Breed { get; set; } = "";
    public DateOnly BirthDate { get; set; }
    public decimal WeightKg { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Vaccination
{
    public int Id { get; set; }
    public int PetId { get; set; }
    public Pet Pet { get; set; } = null!;
    [MaxLength(100)] public string Name { get; set; } = "";
    public DateOnly GivenOn { get; set; }
    public DateOnly? NextDoseOn { get; set; }
}

public enum AppointmentStatus
{
    [Display(Name = "Bekliyor")] Pending,
    [Display(Name = "Onaylandı")] Approved,
    [Display(Name = "Reddedildi")] Rejected,
    [Display(Name = "Tamamlandı")] Completed
}

public sealed class Appointment
{
    public int Id { get; set; }
    public int PetId { get; set; }
    public Pet Pet { get; set; } = null!;
    public int ClinicalServiceId { get; set; }
    public ClinicalService ClinicalService { get; set; } = null!;
    public int VeterinarianId { get; set; }
    public Veterinarian Veterinarian { get; set; } = null!;
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public int PriceKurus { get; set; }
    public AppointmentStatus Status { get; set; }
    [MaxLength(2000)] public string? ExamNote { get; set; }
}
