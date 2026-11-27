using System.ComponentModel.DataAnnotations;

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
