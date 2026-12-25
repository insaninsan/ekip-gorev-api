using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using TeamTasks.Api.Data;
using TeamTasks.Api.Http;
using TeamTasks.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<TaskService>();
builder.Services.AddScoped<WorkloadReportService>();
builder.Services.AddScoped<SampleDataSeeder>();

builder.Services.AddExceptionHandler<AppExceptionHandler>();
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemDefaults.Apply);

builder.Services.AddControllers(options =>
{
    options.UseTurkishBindingMessages();
    // Gövde okunamadığında asıl hatanın yanına bir de "request zorunludur" hatası eklenmesin.
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
})
.ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = ValidationErrors.CreateResponse)
.AddJsonOptions(options =>
{
    // Hatanın kendisi ValidationErrors'a ulaşsın; mesajı orada yazılıyor.
    options.AllowInputFormatterExceptionMessages = false;
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    // Bilinmeyen alanlar sessizce yok sayılmaz. Örneğin görev güncellerken "status"
    // gönderen istemci, durumun değişmediğini 400 cevabından anlar.
    options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options => options.AddCurrentUserHeader());

var app = builder.Build();

// Veritabanı yoksa oluşturulur; dört kullanıcı da migration ile birlikte gelir.
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();

    // "dotnet run --project src/TeamTasks.Api -- seed": örnek veriyi ekler ve çıkar.
    if (args.Contains("seed"))
    {
        var count = await scope.ServiceProvider.GetRequiredService<SampleDataSeeder>().SeedAsync();
        Console.WriteLine($"{count} örnek görev eklendi.");
        return;
    }
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSwagger();
app.UseSwaggerUI();
app.UseWhen(
    context => context.Request.Path.StartsWithSegments("/api"),
    api => api.UseMiddleware<CurrentUserMiddleware>());
app.MapControllers();

app.Run();

// Testlerin uygulamayı WebApplicationFactory<Program> ile başlatabilmesi için.
public partial class Program;
