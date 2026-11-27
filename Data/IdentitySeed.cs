using Microsoft.AspNetCore.Identity;
using PatiRandevu.Models;

namespace PatiRandevu.Data;

public static class IdentitySeed
{
    public const string AdminEmail = "b231210073@sakarya.edu.tr";

    public static async Task InitializeAsync(IServiceProvider services, IConfiguration configuration, bool development)
    {
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        var users = services.GetRequiredService<UserManager<ClinicUser>>();
        foreach (var role in new[] { Roles.Admin, Roles.Veterinarian, Roles.Member })
        {
            if (!await roles.RoleExistsAsync(role))
                Ensure(await roles.CreateAsync(new IdentityRole(role)));
        }

        var admin = await users.FindByEmailAsync(AdminEmail);
        if (admin is null)
        {
            var password = configuration["Clinic:AdminPassword"] ?? (development ? "sau" : null);
            if (string.IsNullOrWhiteSpace(password) || (!development && password.Length < 12))
                throw new InvalidOperationException("Yönetici için Clinic__AdminPassword ayarına en az 12 karakter girin.");

            admin = new ClinicUser { UserName = AdminEmail, Email = AdminEmail, FullName = "Klinik yöneticisi" };
            Ensure(await users.CreateAsync(admin, password));
        }

        if (!await users.IsInRoleAsync(admin, Roles.Admin))
            Ensure(await users.AddToRoleAsync(admin, Roles.Admin));
    }

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(x => x.Description)));
    }
}
