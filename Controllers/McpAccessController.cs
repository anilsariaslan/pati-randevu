using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PatiRandevu.Models;

namespace PatiRandevu.Controllers;

[Authorize(Roles = Roles.Member)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class McpAccessController(SignInManager<ClinicUser> signIn,
    IOptionsMonitor<BearerTokenOptions> tokens, TimeProvider time) : Controller
{
    private const string Scheme = BearerTokenDefaults.AuthenticationScheme;

    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost]
    public async Task<IActionResult> Create()
    {
        var user = await signIn.ValidateSecurityStampAsync(User);
        if (user is null || !await signIn.UserManager.IsInRoleAsync(user, Roles.Member))
            return Forbid();

        // MCP istemcisine yalnızca üyelik yetkisi verilir. Oturum çerezi paylaşılmaz.
        var identity = new ClaimsIdentity(Scheme);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, user.Id));
        identity.AddClaim(new Claim(ClaimTypes.Role, Roles.Member));
        var options = tokens.Get(Scheme);
        var now = time.GetUtcNow();
        var properties = new AuthenticationProperties { IssuedUtc = now, ExpiresUtc = now + options.BearerTokenExpiration };
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), properties, Scheme);
        var token = options.BearerTokenProtector.Protect(ticket);
        return View("Index", model: token);
    }
}
