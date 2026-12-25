using Microsoft.AspNetCore.Mvc;

namespace TeamTasks.Api.Http;

/// <summary>
/// ASP.NET Core'un kendi ürettiği hataları da (doğrulama, bilinmeyen adres...) bizim
/// hatalarımızla aynı biçime getirir: her cevapta title, status, detail ve code bulunur.
/// </summary>
public static class ProblemDefaults
{
    public static void Apply(ProblemDetailsContext context)
    {
        var problem = context.ProblemDetails;
        var (title, code, detail) = problem.Status switch
        {
            400 => ("Geçersiz istek", "invalid_request", "Gönderilen veriler geçerli değil."),
            401 => ("Kullanıcı doğrulanamadı", "unauthenticated", "İsteği yapan kullanıcı bilinmiyor."),
            403 => ("Bu işlem için yetkiniz yok", "forbidden", "Bu işlemi yapamazsınız."),
            404 => ("Kayıt bulunamadı", "not_found", "İstenen adres veya kayıt bulunamadı."),
            409 => ("İş kuralı ihlali", "conflict", "İşlem mevcut durumla çelişiyor."),
            >= 500 => ("Sunucu hatası", "server_error", "Beklenmeyen bir hata oluştu."),
            _ => ("İstek işlenemedi", "request_failed", "İstek bu haliyle işlenemiyor.")
        };

        problem.Title = title;
        problem.Detail ??= problem is ValidationProblemDetails
            ? "Gönderilen veriler geçerli değil; ayrıntılar 'errors' alanında."
            : detail;
        problem.Extensions.TryAdd("code", code);
    }
}
