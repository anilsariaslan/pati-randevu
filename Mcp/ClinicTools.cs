using System.ComponentModel;
using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using PatiRandevu.Models;
using PatiRandevu.Services;

namespace PatiRandevu.Mcp;

public sealed record DoctorSlots(int HekimId, string Hekim, string[] Saatler);
public sealed record Availability(int HizmetId, DateOnly Tarih, DoctorSlots[] Hekimler);
public sealed record VaccineEntry(string Asi, DateOnly UygulamaTarihi, string SonrakiDoz, bool Yaklasan);
public sealed record VaccineCalendar(int HayvanId, string HayvanAdi, VaccineEntry[] Asilar);
public sealed record BookingReceipt(int RandevuId, string Durum, string HayvanAdi, int HizmetId,
    int HekimId, DateOnly Tarih, string Baslangic, string Bitis, decimal UcretTL);

[McpServerToolType]
public sealed class ClinicTools(IHttpContextAccessor http, ClinicQueries queries, BookingService bookings)
{
    private const string PetIdHint = "Aynı adlı hayvanları ayırmak için kayıt numarası. 0 ise yalnızca ad kullanılır.";
    private const string DateHint = "Bugünden itibaren 90 gün içinde bir tarih (YYYY-AA-GG).";

    [McpServerTool(Name = "uygun_saatler", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Hizmeti verebilen hekimleri ve boş randevu başlangıç saatlerini İstanbul saatine göre listeler.")]
    public async Task<Availability> AvailableSlots(
        [Description("Klinikteki hizmetin numarası.")] int hizmetId,
        [Description(DateHint)] string tarih, CancellationToken ct)
    {
        Member();
        if (hizmetId <= 0) throw new McpException("Geçerli bir hizmet numarası girin.");
        var date = ParseDate(tarih);
        var slots = await bookings.SlotsAsync(hizmetId, date, ct)
            ?? throw new McpException("Aktif hizmet bulunamadı.");
        var doctors = slots.GroupBy(s => new { s.VeterinarianId, s.Veterinarian })
            .Select(g => new DoctorSlots(g.Key.VeterinarianId, g.Key.Veterinarian,
                g.Select(s => s.Time.ToString("HH:mm", CultureInfo.InvariantCulture)).ToArray()))
            .ToArray();
        return new(hizmetId, date, doctors);
    }

    [McpServerTool(Name = "asi_takvimi", ReadOnly = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Üyenin kendi hayvanına uygulanan aşıları ve yaklaşan doz tarihlerini gösterir.")]
    public async Task<VaccineCalendar> VaccineHistory(
        [Description("Evcil hayvanın kayıtlı adı.")] string hayvanAdi,
        [Description(PetIdHint)] int hayvanId = 0, CancellationToken ct = default)
    {
        var actor = Member();
        var pet = await FindPetAsync(actor, hayvanAdi, hayvanId, ct);
        var vaccines = await queries.VaccinesAsync(actor, pet.Id, false, ct)
            ?? throw new McpException("Evcil hayvan bulunamadı.");
        return new(pet.Id, pet.Name, vaccines.Select(v => new VaccineEntry(v.Name, v.GivenOn,
            v.NextDoseOn?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "Tarih girilmedi",
            v.Upcoming)).ToArray());
    }

    [McpServerTool(Name = "randevu_olustur", ReadOnly = false, Destructive = false, OpenWorld = false,
        UseStructuredContent = true)]
    [Description("Üyenin hayvanı için onay bekleyen randevu oluşturur. Yalnızca üye tarih ve saati onaylayınca çağırın.")]
    public async Task<BookingReceipt> BookAppointment(
        [Description("Evcil hayvanın kayıtlı adı.")] string hayvanAdi,
        [Description("Klinikteki hizmetin numarası.")] int hizmetId,
        [Description("uygun_saatler sonucundaki hekim numarası.")] int hekimId,
        [Description(DateHint)] string tarih,
        [Description("İstanbul saatine göre başlangıç saati (HH:mm).")] string saat,
        [Description(PetIdHint)] int hayvanId = 0, CancellationToken ct = default)
    {
        var actor = Member();
        if (hizmetId <= 0 || hekimId <= 0) throw new McpException("Geçerli hizmet ve hekim numaraları girin.");
        var date = ParseDate(tarih);
        if (!TimeOnly.TryParseExact(saat, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            throw new McpException("Saati HH:mm biçiminde girin.");
        var pet = await FindPetAsync(actor, hayvanAdi, hayvanId, ct);
        var result = await bookings.SaveAsync(actor, new BookingInput
        {
            PetId = pet.Id, ClinicalServiceId = hizmetId, VeterinarianId = hekimId, Date = date, Time = time
        }, null, ct);
        var a = result.Appointment ?? throw new McpException(result.Error ?? "Randevu oluşturulamadı.");
        return new(a.Id, DisplayText.Status(a.Status), pet.Name, a.ClinicalServiceId, a.VeterinarianId,
            DateOnly.FromDateTime(a.StartsAt), a.StartsAt.ToString("HH:mm", CultureInfo.InvariantCulture),
            a.EndsAt.ToString("HH:mm", CultureInfo.InvariantCulture), a.Price);
    }

    private ClaimsPrincipal Member()
    {
        var actor = http.HttpContext?.User;
        if (actor?.Identity?.IsAuthenticated != true || !actor.IsInRole(Roles.Member)
            || string.IsNullOrWhiteSpace(actor.FindFirstValue(ClaimTypes.NameIdentifier)))
            throw new McpException("Üye girişi gerekiyor.");
        return actor;
    }

    private async Task<(int Id, string Name)> FindPetAsync(ClaimsPrincipal actor, string name, int id, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 60 || id < 0)
            throw new McpException("Geçerli bir hayvan adı ve varsa kayıt numarası girin.");
        var ownerId = actor.FindFirstValue(ClaimTypes.NameIdentifier);
        var pets = await queries.Pets(actor)
            .Where(p => p.OwnerId == ownerId && (id == 0 || p.Id == id))
            .Select(p => new { p.Id, p.Name, p.BirthDate }).ToListAsync(ct);

        // SQLite NOCASE, Türkçe harfleri eşleştirmediği için yalnızca üyeye ait adları burada karşılaştır.
        var matches = pets.Where(p => string.Compare(p.Name, name.Trim(), true, CultureInfo.GetCultureInfo("tr-TR")) == 0)
            .ToList();
        if (matches.Count == 0) throw new McpException("Evcil hayvan bulunamadı.");
        if (matches.Count > 1)
        {
            var options = string.Join(", ", matches.Select(p => $"{p.Id} ({p.BirthDate:dd.MM.yyyy})"));
            throw new McpException($"Aynı adlı birden fazla kayıt var. Doğum tarihine göre hayvanId seçin: {options}.");
        }
        return (matches[0].Id, matches[0].Name);
    }

    private static DateOnly ParseDate(string value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date : throw new McpException("Tarihi YYYY-AA-GG biçiminde girin.");
}
