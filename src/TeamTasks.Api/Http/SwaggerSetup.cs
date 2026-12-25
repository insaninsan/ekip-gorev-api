using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace TeamTasks.Api.Http;

public static class SwaggerSetup
{
    /// <summary>Swagger'daki "Authorize" düğmesinden X-User-Id değerinin girilmesini sağlar.</summary>
    public static void AddCurrentUserHeader(this SwaggerGenOptions options)
    {
        options.AddSecurityDefinition("CurrentUser", new OpenApiSecurityScheme
        {
            Name = CurrentUserMiddleware.HeaderName,
            In = ParameterLocation.Header,
            Type = SecuritySchemeType.ApiKey,
            Description = "Kullanıcı Id: 1 Ayşe (yönetici), 2 Mehmet, 3 Zeynep, 4 Can"
        });
        options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("CurrentUser", document)] = []
        });
    }
}
