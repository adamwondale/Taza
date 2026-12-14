namespace Taza.Api.Auth;

internal static class CookieHelper
{
    private const string CookieName = "taza_refresh";

    public static string? Read(HttpContext context) => context.Request.Cookies[CookieName];

    public static void Set(HttpContext context, string value, DateTimeOffset expiresAt)
    {
        var options = GetOptions(context);
        options.Expires = expiresAt;
        options.MaxAge = expiresAt - context.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
        context.Response.Cookies.Append(CookieName, value, options);
    }

    public static void Clear(HttpContext context) =>
        context.Response.Cookies.Delete(CookieName, GetOptions(context));

    private static CookieOptions GetOptions(HttpContext context)
    {
        var environment = context.RequestServices.GetRequiredService<IHostEnvironment>();
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = context.Request.IsHttps || !(environment.IsDevelopment() || environment.IsEnvironment("Testing")),
            SameSite = SameSiteMode.Lax,
            Path = "/api/auth",
            IsEssential = true
        };
    }
}
