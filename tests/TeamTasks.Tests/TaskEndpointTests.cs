using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TeamTasks.Api.Contracts;
using TeamTasks.Api.Data;
using TeamTasks.Api.Domain;
using static TeamTasks.Tests.TestApi;

namespace TeamTasks.Tests;

public class TaskEndpointTests : IDisposable
{
    private readonly TestApi _api = new();

    public void Dispose() => _api.Dispose();

    [Theory]
    [InlineData(null, "user_missing")]
    [InlineData(99, "user_unknown")]
    public async Task Request_without_known_user_is_rejected(int? userId, string code)
    {
        var response = await _api.SendAsync(HttpMethod.Get, "/api/tasks", userId);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(code, await ReadErrorCodeAsync(response));
    }

    [Fact]
    public async Task List_is_split_into_pages_without_gaps_or_repeats()
    {
        var ids = new List<int>();
        for (var i = 0; i < 5; i++)
        {
            ids.Add(await _api.CreateTaskAsync(Mehmet));
        }

        var first = await ListAsync("page=1&pageSize=2");
        var second = await ListAsync("page=2&pageSize=2");
        var third = await ListAsync("page=3&pageSize=2");

        Assert.Equal((5, 3), (first.TotalCount, first.TotalPages));
        Assert.Equal([2, 2, 1], new[] { first, second, third }.Select(p => p.Items.Count));
        Assert.Equal(ids, new[] { first, second, third }.SelectMany(p => p.Items).Select(t => t.Id));
    }

    [Fact]
    public async Task List_can_be_filtered_by_status_and_assignee()
    {
        var mehmetTodo = await _api.CreateTaskAsync(Mehmet);
        var mehmetActive = await _api.CreateStartedTaskAsync(Mehmet);
        var canActive = await _api.CreateStartedTaskAsync(Can);

        Assert.Equal([mehmetTodo, mehmetActive], await ListIdsAsync($"assigneeId={Mehmet}"));
        Assert.Equal([mehmetActive, canActive], await ListIdsAsync("status=InProgress"));
        Assert.Equal([mehmetActive], await ListIdsAsync($"status=InProgress&assigneeId={Mehmet}"));
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("status=Bitti")]
    public async Task Invalid_list_query_is_rejected(string query)
    {
        var response = await _api.SendAsync(HttpMethod.Get, $"/api/tasks?{query}", Ayse);

        await AssertInvalidAsync(response, "invalid_request");
    }

    [Fact]
    public async Task Missing_fields_are_all_reported()
    {
        var response = await _api.SendAsync(HttpMethod.Post, "/api/tasks", Ayse, new { title = " " });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await ReadAsync<JsonElement>(response)).GetProperty("errors");
        Assert.Equal(
            ["assigneeId", "dueDate", "priority", "title"],
            errors.EnumerateObject().Select(e => e.Name).Order());
    }

    [Theory]
    [InlineData("""{"title":"x","assigneeId":2,"priority":"Acil","dueDate":"2030-01-01"}""", "priority", "Böyle bir alan yok ya da değeri geçerli değil.")]
    [InlineData("""{"title":"x","assigneeId":2,"priority":"Low","dueDate":"yarın"}""", "dueDate", "Böyle bir alan yok ya da değeri geçerli değil.")]
    [InlineData("""{"title":"x","renk":"mavi"}""", "renk", "Böyle bir alan yok ya da değeri geçerli değil.")]
    [InlineData("merhaba", "body", "İstek gövdesi geçerli bir JSON nesnesi değil.")]
    [InlineData("[]", "body", "İstek gövdesi geçerli bir JSON nesnesi değil.")]
    [InlineData("null", "body", "İstek gövdesi boş olamaz.")]
    [InlineData("", "body", "İstek gövdesi boş olamaz.")]
    public async Task Unreadable_body_is_explained_in_plain_turkish(string json, string field, string message)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/tasks")
        {
            Headers = { { "X-User-Id", "1" } },
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

        var response = await _api.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var error = Assert.Single((await ReadAsync<JsonElement>(response)).GetProperty("errors").EnumerateObject());
        Assert.Equal((field, message), (error.Name, error.Value[0].GetString()));
    }

    [Fact]
    public async Task Task_cannot_be_assigned_to_unknown_user()
    {
        var id = await _api.CreateTaskAsync(Mehmet);

        await AssertInvalidAsync(await _api.ReassignAsync(id, 99), "assignee_not_found");
    }

    [Fact]
    public async Task Status_cannot_be_changed_through_task_update()
    {
        var id = await _api.CreateTaskAsync(Mehmet);

        var response = await _api.SendAsync(HttpMethod.Put, $"/api/tasks/{id}", Mehmet, new
        {
            title = "Test görevi", assigneeId = Mehmet, priority = "Medium", dueDate = "2030-01-01", status = "Done"
        });

        await AssertInvalidAsync(response, "invalid_request");
        Assert.Equal([id], await ListIdsAsync("status=ToDo"));
    }

    [Fact]
    public async Task Deleting_task_removes_its_subtasks_and_history()
    {
        var id = await _api.CreateStartedTaskAsync(Mehmet);
        await _api.SendAsync(HttpMethod.Post, $"/api/tasks/{id}/subtasks", Mehmet, new { title = "Alt" });
        Assert.Equal((1, 1), await CountSubTasksAndHistoryAsync());

        var deleted = await _api.SendAsync(HttpMethod.Delete, $"/api/tasks/{id}", Can);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal((0, 0), await CountSubTasksAndHistoryAsync());
        var afterDelete = await _api.SendAsync(HttpMethod.Get, $"/api/tasks/{id}", Can);
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    private async Task<PagedResponse<TaskResponse>> ListAsync(string query)
    {
        var response = await _api.SendAsync(HttpMethod.Get, $"/api/tasks?{query}", Ayse);
        response.EnsureSuccessStatusCode();
        return await ReadAsync<PagedResponse<TaskResponse>>(response);
    }

    private async Task<IEnumerable<int>> ListIdsAsync(string query) =>
        (await ListAsync(query)).Items.Select(t => t.Id);

    private async Task<(int SubTasks, int History)> CountSubTasksAndHistoryAsync()
    {
        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await db.SubTasks.CountAsync(), await db.StatusChanges.CountAsync());
    }

    private static async Task AssertInvalidAsync(HttpResponseMessage response, string code)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(code, await ReadErrorCodeAsync(response));
    }
}
