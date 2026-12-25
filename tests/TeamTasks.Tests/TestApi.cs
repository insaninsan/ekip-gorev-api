using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using TeamTasks.Api.Contracts;
using TeamTasks.Api.Domain;

namespace TeamTasks.Tests;

/// <summary>Gerçek uygulamayı bellekte, geçici ve boş bir SQLite dosyasıyla çalıştırır.</summary>
public class TestApi : WebApplicationFactory<Program>
{
    public const int Ayse = 1, Mehmet = 2, Zeynep = 3, Can = 4;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _databasePath =
        Path.Combine(Path.GetTempPath(), $"teamtasks-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={_databasePath};Pooling=False");

    public Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, int? userId, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (userId is not null)
        {
            request.Headers.Add("X-User-Id", userId.ToString());
        }
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: Json);
        }
        return CreateClient().SendAsync(request);
    }

    public async Task<int> CreateTaskAsync(int assigneeId)
    {
        var response = await SendAsync(HttpMethod.Post, "/api/tasks", Ayse, TaskBody(assigneeId));
        response.EnsureSuccessStatusCode();
        return (await ReadAsync<TaskResponse>(response)).Id;
    }

    public async Task<int> CreateStartedTaskAsync(int assigneeId)
    {
        var id = await CreateTaskAsync(assigneeId);
        (await ChangeStatusAsync(id, TaskItemStatus.InProgress, Ayse)).EnsureSuccessStatusCode();
        return id;
    }

    public Task<HttpResponseMessage> ChangeStatusAsync(int taskId, TaskItemStatus status, int userId) =>
        SendAsync(HttpMethod.Put, $"/api/tasks/{taskId}/status", userId, new { status });

    public Task<HttpResponseMessage> ReassignAsync(int taskId, int assigneeId) =>
        SendAsync(HttpMethod.Put, $"/api/tasks/{taskId}", Ayse, TaskBody(assigneeId));

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Json))!;

    public static async Task<string?> ReadErrorCodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();

    private static object TaskBody(int assigneeId) =>
        new { title = "Test görevi", assigneeId, priority = "Medium", dueDate = "2030-01-01" };

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        foreach (var suffix in new[] { "", "-shm", "-wal" })
        {
            File.Delete(_databasePath + suffix);
        }
    }
}
