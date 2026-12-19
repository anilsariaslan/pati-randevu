using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.AspNetCore;
using PatiRandevu.Data;
using PatiRandevu.Mcp;
using PatiRandevu.Models;
using PatiRandevu.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<ClinicDb>(options => options.UseSqlite(
    builder.Configuration.GetConnectionString("Clinic") ?? "Data Source=clinic.db"));
builder.Services.AddIdentity<ClinicUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    // Ödevdeki yerel test yöneticisi için. Üye ve hekim formları en az 8 karakter ister.
    options.Password.RequiredLength = 3;
    options.Password.RequiredUniqueChars = 1;
    options.Password.RequireDigit = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireNonAlphanumeric = false;
}).AddEntityFrameworkStores<ClinicDb>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/Denied";
});
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ClinicClock>();
builder.Services.AddScoped<ClinicQueries>();
builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddAuthentication().AddBearerToken(options =>
    options.BearerTokenExpiration = TimeSpan.FromMinutes(15));
builder.Services.AddHttpContextAccessor();
builder.Services.AddMcpServer()
    .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
    .WithTools<ClinicTools>();

var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<ClinicDb>().Database.MigrateAsync();
    await IdentitySeed.InitializeAsync(scope.ServiceProvider, app.Configuration, app.Environment.IsDevelopment());
}

app.UseRequestLocalization("en-US"); // HTML tarih ve ondalık değerleri standart biçimde bağlanır.
app.UseStaticFiles();
app.UseRouting();
app.Use(async (context, next) =>
{
    var request = context.Request;
    if (request.Path.StartsWithSegments("/mcp"))
    {
        context.Response.Headers.CacheControl = "no-store";
        // Yerel istemciler Origin göndermeyebilir. Tarayıcıdan gelen istekler aynı kaynaktan olmalı.
        if (request.Headers.TryGetValue("Origin", out var origin) &&
            !string.Equals(origin, $"{request.Scheme}://{request.Host}", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
    }
    await next(context);
});
app.UseAuthentication();
app.UseAuthorization();
app.MapMcp("/mcp").RequireAuthorization(policy => policy
    .AddAuthenticationSchemes(BearerTokenDefaults.AuthenticationScheme)
    .RequireAuthenticatedUser().RequireRole(Roles.Member));
app.MapControllers();
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
await app.RunAsync();
