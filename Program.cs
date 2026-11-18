using Microsoft.EntityFrameworkCore;
using PatiRandevu.Data;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
builder.Services.AddDbContext<ClinicDb>(options => options.UseSqlite(
    builder.Configuration.GetConnectionString("Clinic") ?? "Data Source=clinic.db"));

var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ClinicDb>();
    await db.Database.MigrateAsync();
}

app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.MapGet("/", () => Results.Text("Pati Randevu"));
await app.RunAsync();
