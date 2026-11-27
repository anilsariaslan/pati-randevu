using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PatiRandevu.Data;
using PatiRandevu.Models;

namespace PatiRandevu.Controllers;

public sealed class HomeController(ClinicDb db) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewBag.Hours = await db.ClinicHours.AsNoTracking().ToListAsync(ct);
        return View(await db.Services.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Id).ToListAsync(ct));
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel { RequestId = HttpContext.TraceIdentifier });
}
