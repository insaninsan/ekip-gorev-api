using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace TeamTasks.Api.Http;

/// <summary>
/// Doğrulama hatalarındaki framework mesajlarını (İngilizce, içinde C# tür adları geçen) istemcinin
/// anlayacağı Türkçe mesajlarla değiştirir ve alan adlarını JSON'daki yazımına çevirir.
/// </summary>
public static class ValidationErrors
{
    private const string InvalidJsonField = "Böyle bir alan yok ya da değeri geçerli değil.";
    private const string InvalidJson = "İstek gövdesi geçerli bir JSON nesnesi değil.";

    /// <summary>Adres satırından okunan değerlerin ve boş gövdenin mesajları.</summary>
    public static void UseTurkishBindingMessages(this MvcOptions options)
    {
        var messages = options.ModelBindingMessageProvider;
        messages.SetAttemptedValueIsInvalidAccessor((value, _) => $"'{value}' geçerli bir değer değil.");
        messages.SetValueMustNotBeNullAccessor(_ => "Bu alan boş bırakılamaz.");
        messages.SetMissingRequestBodyRequiredValueAccessor(() => "İstek gövdesi boş olamaz.");
    }

    public static IActionResult CreateResponse(ActionContext context)
    {
        var errors = new ModelStateDictionary();
        foreach (var (key, entry) in context.ModelState)
        {
            var field = ToFieldName(key);
            foreach (var error in entry.Errors)
            {
                errors.AddModelError(field, ToMessage(field, error));
            }
        }

        var problem = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>()
            .CreateValidationProblemDetails(context.HttpContext, errors);
        return new BadRequestObjectResult(problem);
    }

    // JSON hatalarının anahtarı "$.priority", diğerlerininki "Priority" biçiminde gelir.
    private static string ToFieldName(string key)
    {
        var name = key.TrimStart('$', '.');
        return name.Length == 0 ? "body" : JsonNamingPolicy.CamelCase.ConvertName(name);
    }

    private static string ToMessage(string field, ModelError error) =>
        error.Exception is JsonException
            ? field == "body" ? InvalidJson : InvalidJsonField
            : error.ErrorMessage;
}
