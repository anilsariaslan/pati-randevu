using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace PatiRandevu.Models;

public sealed class SignInInput
{
    [Required, EmailAddress, Display(Name = "E-posta")] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password), Display(Name = "Şifre")] public string Password { get; set; } = "";
}

public sealed class RegisterInput
{
    [Required, StringLength(100), Display(Name = "Adı soyadı")] public string FullName { get; set; } = "";
    [Required, EmailAddress, StringLength(254), Display(Name = "E-posta")] public string Email { get; set; } = "";
    [Required, StringLength(128, MinimumLength = 8), DataType(DataType.Password), Display(Name = "Şifre")]
    public string Password { get; set; } = "";
    [Required, Compare(nameof(Password)), DataType(DataType.Password), Display(Name = "Şifre tekrarı")]
    public string ConfirmPassword { get; set; } = "";
}

public sealed class ServiceInput
{
    [Required, StringLength(100), Display(Name = "Hizmet adı")] public string Name { get; set; } = "";
    [Range(5, 720), Display(Name = "Süre (dakika)")] public int DurationMinutes { get; set; } = 30;
    [Range(typeof(decimal), "0.01", "1000000"), Display(Name = "Ücret (₺)")] public decimal Price { get; set; }
}

public sealed class VeterinarianInput
{
    [Required, StringLength(100), Display(Name = "Adı soyadı")] public string FullName { get; set; } = "";
    [Required, StringLength(200), Display(Name = "Uzmanlık alanları")] public string Specialties { get; set; } = "";
    [EmailAddress, StringLength(254), Display(Name = "E-posta")] public string? Email { get; set; }
    [StringLength(128, MinimumLength = 8), DataType(DataType.Password), Display(Name = "İlk şifre")]
    public string? Password { get; set; }
    [MinLength(1), Display(Name = "Verebildiği hizmetler")] public int[] ServiceIds { get; set; } = [];
}

public sealed class HoursInput
{
    [Display(Name = "Klinik / hekim açık")] public bool IsOpen { get; set; }
    [BindRequired, DataType(DataType.Time), Display(Name = "Başlangıç")] public TimeOnly OpensAt { get; set; } = new(9, 0);
    [BindRequired, DataType(DataType.Time), Display(Name = "Bitiş")] public TimeOnly ClosesAt { get; set; } = new(18, 0);
}

public sealed class PetInput
{
    [Required, StringLength(60), Display(Name = "Hayvan adı")] public string Name { get; set; } = "";
    [Required, StringLength(60), Display(Name = "Tür")] public string Species { get; set; } = "";
    [Required, StringLength(80), Display(Name = "Irk")] public string Breed { get; set; } = "";
    [Required, DataType(DataType.Date), Display(Name = "Doğum tarihi")] public DateOnly? BirthDate { get; set; }
    [Range(typeof(decimal), "0.01", "1000"), Display(Name = "Kilo (kg)")] public decimal WeightKg { get; set; }
}

public sealed class VaccineInput
{
    [Required, StringLength(100), Display(Name = "Aşı adı")] public string Name { get; set; } = "";
    [Required, DataType(DataType.Date), Display(Name = "Uygulama tarihi")] public DateOnly? GivenOn { get; set; }
    [DataType(DataType.Date), Display(Name = "Sonraki doz tarihi")] public DateOnly? NextDoseOn { get; set; }
}

public sealed class BookingInput
{
    [Range(1, int.MaxValue), Display(Name = "Evcil hayvan")] public int PetId { get; set; }
    [Range(1, int.MaxValue), Display(Name = "Hizmet")] public int ClinicalServiceId { get; set; }
    [Range(1, int.MaxValue), Display(Name = "Veteriner")] public int VeterinarianId { get; set; }
    [Required, DataType(DataType.Date), Display(Name = "Randevu tarihi")] public DateOnly? Date { get; set; }
    [Required, DataType(DataType.Time), Display(Name = "Başlangıç saati")] public TimeOnly? Time { get; set; }
}

public sealed class ExamInput
{
    [Required, StringLength(2000), Display(Name = "Muayene notu")] public string Note { get; set; } = "";
}
