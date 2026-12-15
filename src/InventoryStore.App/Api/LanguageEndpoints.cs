using System.Text.Json;
using InventoryStore.Application.Localization;
using Microsoft.AspNetCore.Localization;

namespace InventoryStore.App.Api;

public static class LanguageEndpoints
{
    public static IEndpointRouteBuilder MapLanguages(this IEndpointRouteBuilder endpoints)
    {
        // Open to everyone: the login page needs both.
        endpoints.MapGet("/i18n/{code}.js", (string code, HttpResponse response) =>
        {
            if (Texts.Languages.All(l => l.Code != code)) return Results.NotFound();
            // The page asks for ?v=<hash>, so a changed file gets a new address.
            response.Headers.CacheControl = "public, max-age=31536000, immutable";
            return Results.Text($"window.I18N = {JsonSerializer.Serialize(Texts.Catalog(code))};", "text/javascript", System.Text.Encoding.UTF8);
        });

        endpoints.MapGet("/language/{code}", (string code, string? returnUrl, HttpResponse response) =>
        {
            if (Texts.Languages.Any(l => l.Code == code))
                response.Cookies.Append(CookieRequestCultureProvider.DefaultCookieName,
                    CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(code)),
                    new CookieOptions { MaxAge = TimeSpan.FromDays(365), SameSite = SameSiteMode.Lax, IsEssential = true, HttpOnly = true });
            return Results.LocalRedirect(IsLocal(returnUrl) ? returnUrl! : "/");
        });

        return endpoints;
    }

    private static bool IsLocal(string? url) =>
        url is ['/', ..] && (url.Length == 1 || url[1] is not ('/' or '\\')) && url.All(c => char.IsAscii(c) && !char.IsControl(c));
}
