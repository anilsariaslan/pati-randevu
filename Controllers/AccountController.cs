using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PatiRandevu.Data;
using PatiRandevu.Models;

namespace PatiRandevu.Controllers;

public sealed class AccountController(UserManager<ClinicUser> users, SignInManager<ClinicUser> signIn, ClinicDb db)
    : Controller
{
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl)
    {
        ViewBag.ReturnUrl = returnUrl;
        return View(new SignInInput());
    }

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Login(SignInInput input, string? returnUrl, CancellationToken ct)
    {
        ViewBag.ReturnUrl = returnUrl;
        if (!ModelState.IsValid) return View(input);

        var user = await users.FindByEmailAsync(input.Email.Trim());
        if (user is not null && !await db.Veterinarians.AnyAsync(v => v.UserId == user.Id && !v.IsActive, ct))
        {
            var result = await signIn.PasswordSignInAsync(user, input.Password, false, lockoutOnFailure: true);
            if (result.Succeeded)
                return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction("Index", "Home");
        }

        ModelState.AddModelError("", "E-posta veya şifre hatalı ya da hesap devre dışı.");
        return View(input);
    }

    [AllowAnonymous]
    public IActionResult Register() => View(new RegisterInput());

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Register(RegisterInput input, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(input);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var email = input.Email.Trim();
        var user = new ClinicUser { FullName = input.FullName.Trim(), UserName = email, Email = email };
        var created = await users.CreateAsync(user, input.Password);
        if (!created.Succeeded)
        {
            foreach (var error in created.Errors)
                ModelState.AddModelError("", error.Code is "DuplicateEmail" or "DuplicateUserName"
                    ? "Bu e-posta zaten kayıtlı." : error.Description);
            return View(input);
        }

        var role = await users.AddToRoleAsync(user, Roles.Member);
        if (!role.Succeeded)
        {
            ModelState.AddModelError("", "Üye rolü atanamadı. Yeniden deneyin.");
            return View(input);
        }

        await transaction.CommitAsync(ct);
        await signIn.SignInAsync(user, false);
        TempData["Success"] = "Hesabınız oluşturuldu.";
        return RedirectToAction("Index", "Home");
    }

    [Authorize, HttpPost]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous]
    public IActionResult Denied()
    {
        Response.StatusCode = 403;
        return View();
    }
}
