using System.Net.Mail;
using System.Security.Claims;
using CoursePlatform.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CoursePlatform.Accounts;

public sealed record RegisterRequest(string Name, string Email, string Password);
public sealed record SignInRequest(string Email, string Password);
public sealed record UserResponse(int Id, string Name, string Email, string Role);

public sealed record QuizScore(int Correct, int Total);
public sealed record ProgressResponse(List<string> Done, Dictionary<string, QuizScore> Quizzes, string? LastLesson);
public sealed record LessonDoneRequest(string LessonId, bool Done);
public sealed record QuizResultRequest(string Module, int Correct, int Total);
public sealed record LastLessonRequest(string Path);
public sealed record MergeRequest(List<string>? Done, Dictionary<string, QuizScore>? Quizzes, string? LastLesson);

/// <summary>
/// Learner accounts and their progress. Signing in sets a cookie in the browser.
/// The very first account becomes the admin (the trainer); everyone after that is a learner.
/// </summary>
public static class AccountEndpoints
{
    private static readonly PasswordHasher<User> Hasher = new();

    public static void MapAccountApi(this WebApplication app)
    {
        var auth = app.MapGroup("/api/auth");

        auth.MapGet("/me", async (ClaimsPrincipal principal, CourseDb db) =>
        {
            var user = await CurrentUserAsync(principal, db);
            return Results.Ok(new { user = user is null ? null : ToResponse(user) });
        });

        auth.MapPost("/register", async (RegisterRequest r, HttpContext http, CourseDb db) =>
        {
            var name = r.Name?.Trim() ?? "";
            var email = r.Email?.Trim().ToLowerInvariant() ?? "";
            if (name.Length is < 1 or > 60) return Problem("Please enter your name (up to 60 characters).");
            if (email.Length > 200 || !MailAddress.TryCreate(email, out _)) return Problem("Please enter a valid email address.");
            if ((r.Password?.Length ?? 0) < 8) return Problem("Choose a password of at least 8 characters.");
            if (await db.Users.AnyAsync(u => u.Email == email)) return Problem("There's already an account with this email. Sign in instead.", 409);

            var user = new User
            {
                Name = name,
                Email = email,
                PasswordHash = "",
                Role = await db.Users.AnyAsync() ? Roles.Learner : Roles.Admin,
                CreatedAt = DateTime.UtcNow,
                LastSeenAt = DateTime.UtcNow,
            };
            user.PasswordHash = Hasher.HashPassword(user, r.Password!);
            db.Users.Add(user);
            await db.SaveChangesAsync();
            await SignInAsync(http, user);
            return Results.Ok(new { user = ToResponse(user) });
        }).RequireRateLimiting("auth");

        auth.MapPost("/login", async (SignInRequest r, HttpContext http, CourseDb db) =>
        {
            var email = r.Email?.Trim().ToLowerInvariant() ?? "";
            var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
            var check = user is null ? PasswordVerificationResult.Failed : Hasher.VerifyHashedPassword(user, user.PasswordHash, r.Password ?? "");
            if (user is null || check == PasswordVerificationResult.Failed) return Problem("The email or password isn't right.", 401);
            if (check == PasswordVerificationResult.SuccessRehashNeeded) user.PasswordHash = Hasher.HashPassword(user, r.Password!);
            user.LastSeenAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            await SignInAsync(http, user);
            return Results.Ok(new { user = ToResponse(user) });
        }).RequireRateLimiting("auth");

        auth.MapPost("/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.Ok(new { user = (UserResponse?)null });
        });

        // ── Progress: only for a signed-in learner ──────────────────────────────
        var progress = app.MapGroup("/api/progress").RequireAuthorization();

        progress.MapGet("/", async (ClaimsPrincipal p, CourseDb db) => Results.Ok(await LoadProgressAsync(UserId(p), db)));

        progress.MapPut("/lesson", async (LessonDoneRequest r, ClaimsPrincipal p, CourseDb db) =>
        {
            if (!IsLessonId(r.LessonId) || !(await CourseLessons.IdsAsync(db)).Contains(r.LessonId)) return Problem("That isn't a lesson.");
            var id = UserId(p);
            var row = await db.LessonProgress.FindAsync(id, r.LessonId);
            if (r.Done && row is null) db.LessonProgress.Add(new LessonProgress { UserId = id, LessonId = r.LessonId, DoneAt = DateTime.UtcNow });
            if (!r.Done && row is not null) db.LessonProgress.Remove(row);
            await TouchAsync(id, db);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        progress.MapPut("/quiz", async (QuizResultRequest r, ClaimsPrincipal p, CourseDb db) =>
        {
            if (!IsSlug(r.Module) || r.Total is < 1 or > 100 || r.Correct < 0 || r.Correct > r.Total || !(await CourseLessons.ModuleSlugsAsync(db)).Contains(r.Module))
                return Problem("That isn't a quiz result.");
            await SaveBestAsync(UserId(p), r.Module, new QuizScore(r.Correct, r.Total), db);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        progress.MapPut("/last", async (LastLessonRequest r, ClaimsPrincipal p, CourseDb db) =>
        {
            if (r.Path is not { Length: > 0 and <= 300 } || !r.Path.StartsWith('/')) return Problem("That isn't a page.");
            var user = await db.Users.FindAsync(UserId(p));
            if (user is null) return Results.Unauthorized();
            user.LastLesson = r.Path;
            user.LastSeenAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        // The first time you sign in on a browser, what you did there before signing in is added to your account.
        progress.MapPost("/merge", async (MergeRequest r, ClaimsPrincipal p, CourseDb db) =>
        {
            var id = UserId(p);
            var have = (await db.LessonProgress.Where(x => x.UserId == id).Select(x => x.LessonId).ToListAsync()).ToHashSet();
            var lessons = await CourseLessons.IdsAsync(db);
            var modules = await CourseLessons.ModuleSlugsAsync(db);
            foreach (var lesson in (r.Done ?? []).Where(l => IsLessonId(l) && lessons.Contains(l)).Distinct().Where(l => !have.Contains(l)).Take(2000))
                db.LessonProgress.Add(new LessonProgress { UserId = id, LessonId = lesson, DoneAt = DateTime.UtcNow });
            foreach (var (module, score) in (r.Quizzes ?? []).Where(q => IsSlug(q.Key) && modules.Contains(q.Key) && q.Value.Total is >= 1 and <= 100 && q.Value.Correct >= 0 && q.Value.Correct <= q.Value.Total).Take(100))
                await SaveBestAsync(id, module, score, db);
            var user = await db.Users.FindAsync(id);
            if (user is not null && user.LastLesson is null && r.LastLesson is { Length: > 0 and <= 300 } && r.LastLesson.StartsWith('/'))
                user.LastLesson = r.LastLesson;
            await db.SaveChangesAsync();
            return Results.Ok(await LoadProgressAsync(id, db));
        });

        progress.MapDelete("/", async (ClaimsPrincipal p, CourseDb db) =>
        {
            var id = UserId(p);
            await db.LessonProgress.Where(x => x.UserId == id).ExecuteDeleteAsync();
            await db.QuizResults.Where(x => x.UserId == id).ExecuteDeleteAsync();
            return Results.NoContent();
        });
    }

    public static async Task<User?> CurrentUserAsync(ClaimsPrincipal principal, CourseDb db) =>
        principal.Identity?.IsAuthenticated == true ? await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == UserId(principal)) : null;

    public static int UserId(ClaimsPrincipal p) => int.TryParse(p.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    public static UserResponse ToResponse(User u) => new(u.Id, u.Name, u.Email, u.Role);

    public static ClaimsPrincipal Principal(User user) => new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Name),
            new Claim(ClaimTypes.Role, user.Role),
        ],
        CookieAuthenticationDefaults.AuthenticationScheme));

    private static Task SignInAsync(HttpContext http, User user) =>
        http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, Principal(user), new AuthenticationProperties { IsPersistent = true });

    private static async Task<ProgressResponse> LoadProgressAsync(int id, CourseDb db)
    {
        var done = await db.LessonProgress.Where(x => x.UserId == id).OrderBy(x => x.DoneAt).Select(x => x.LessonId).ToListAsync();
        var quizzes = await db.QuizResults.Where(x => x.UserId == id).ToDictionaryAsync(q => q.ModuleSlug, q => new QuizScore(q.Correct, q.Total));
        var last = await db.Users.Where(u => u.Id == id).Select(u => u.LastLesson).FirstOrDefaultAsync();
        return new ProgressResponse(done, quizzes, last);
    }

    /// <summary>Keeps a quiz result only if it's better than the one saved.</summary>
    private static async Task SaveBestAsync(int id, string module, QuizScore score, CourseDb db)
    {
        var row = await db.QuizResults.FindAsync(id, module);
        if (row is null)
        {
            db.QuizResults.Add(new QuizResult { UserId = id, ModuleSlug = module, Correct = score.Correct, Total = score.Total, At = DateTime.UtcNow });
        }
        else if ((double)score.Correct / score.Total > (double)row.Correct / row.Total)
        {
            row.Correct = score.Correct;
            row.Total = score.Total;
            row.At = DateTime.UtcNow;
        }
    }

    private static async Task TouchAsync(int id, CourseDb db)
    {
        var user = await db.Users.FindAsync(id);
        if (user is not null) user.LastSeenAt = DateTime.UtcNow;
    }

    private static bool IsSlug(string? s) => s is { Length: > 0 and <= 100 } && s.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-');
    private static bool IsLessonId(string? s) => s is { Length: > 0 and <= 200 } && s.Split('/') is [var a, var b] && IsSlug(a) && IsSlug(b);

    private static IResult Problem(string message, int status = 400) => Results.Json(new { error = message }, statusCode: status);
}
