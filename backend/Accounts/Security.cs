using System.Security.Claims;
using System.Threading.RateLimiting;
using CoursePlatform.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace CoursePlatform.Accounts;

/// <summary>
/// Sign-in cookies, roles, and one important guard. Run executes code on this computer, so the backend
/// only accepts requests from the course website itself (see "AllowedOrigins" in appsettings.json),
/// never from another website that happens to be open in the same browser.
/// </summary>
public static class Security
{
    public static void AddCourseSecurity(this WebApplicationBuilder builder, CoursePaths paths)
    {
        // The keys that protect sign-in cookies, kept with the rest of the data.
        builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(paths.Data, "keys")));

        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
        {
            o.Cookie.Name = "course.auth";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.ExpireTimeSpan = TimeSpan.FromDays(30);
            o.SlidingExpiration = true;
            // An API answers "401 not signed in" / "403 not allowed" instead of redirecting to a login page.
            o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
            o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; };
            // Checks the account on every request, so a deleted account or a changed role takes effect at once.
            o.Events.OnValidatePrincipal = async ctx =>
            {
                var db = ctx.HttpContext.RequestServices.GetRequiredService<CourseDb>();
                var id = AccountEndpoints.UserId(ctx.Principal!);
                var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
                if (user is null)
                {
                    ctx.RejectPrincipal();
                    return;
                }
                if (ctx.Principal!.FindFirstValue(ClaimTypes.Role) != user.Role || ctx.Principal!.Identity?.Name != user.Name)
                {
                    ctx.ReplacePrincipal(AccountEndpoints.Principal(user));
                    ctx.ShouldRenew = true;
                }
            };
        });
        builder.Services.AddAuthorizationBuilder().AddPolicy("admin", p => p.RequireRole(Roles.Admin));

        // At most 10 sign-in attempts a minute from one computer, so passwords can't be guessed quickly.
        builder.Services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = 429;
            o.AddPolicy("auth", http => RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
            // SQL runs: at most 40 a minute from one computer.
            o.AddPolicy("run-sql", http => RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 40, Window = TimeSpan.FromMinutes(1) }));
        });
    }

    /// <summary>Turns away requests sent by other websites (a browser always says which site sent them).</summary>
    public static void UseOriginCheck(this WebApplication app)
    {
        var allowed = app.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? [];
        app.Use(async (ctx, next) =>
        {
            var origin = ctx.Request.Headers.Origin.ToString();
            if (origin.Length > 0 && !allowed.Contains(origin, StringComparer.OrdinalIgnoreCase))
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                await ctx.Response.WriteAsync($"Requests from {origin} aren't allowed. Add it to AllowedOrigins in appsettings.json if it's yours.");
                return;
            }
            await next();
        });
    }
}
