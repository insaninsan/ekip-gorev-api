using Microsoft.EntityFrameworkCore;
using TeamTasks.Api.Data;
using TeamTasks.Api.Domain;

namespace TeamTasks.Api.Http;

/// <summary>X-User-Id başlığını okur; kullanıcı belirtilmemişse veya yoksa isteği reddeder.</summary>
public class CurrentUserMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-User-Id";

    public async Task InvokeAsync(HttpContext context, AppDbContext db, CurrentUser currentUser)
    {
        string? header = context.Request.Headers[HeaderName];
        if (string.IsNullOrWhiteSpace(header))
        {
            throw new AppException(ErrorKind.Unauthenticated, "user_missing",
                $"{HeaderName} başlığı zorunludur.");
        }

        var user = int.TryParse(header, out var userId)
            ? await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, context.RequestAborted)
            : null;

        currentUser.User = user ?? throw new AppException(ErrorKind.Unauthenticated, "user_unknown",
            $"{HeaderName} başlığındaki kullanıcı bulunamadı: '{header}'.");

        await next(context);
    }
}
