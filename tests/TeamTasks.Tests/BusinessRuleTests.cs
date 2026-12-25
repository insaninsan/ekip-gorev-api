using System.Net;
using TeamTasks.Api.Contracts;
using TeamTasks.Api.Domain;
using static TeamTasks.Tests.TestApi;

namespace TeamTasks.Tests;

public class BusinessRuleTests : IDisposable
{
    // xUnit her test için sınıfı yeniden oluşturur; yani her test boş bir veritabanıyla başlar.
    private readonly TestApi _api = new();

    public void Dispose() => _api.Dispose();

    // 1. kural
    [Fact]
    public async Task Task_moves_forward_one_step_at_a_time()
    {
        var id = await _api.CreateTaskAsync(Mehmet);

        Assert.Equal(HttpStatusCode.OK, (await _api.ChangeStatusAsync(id, TaskItemStatus.InProgress, Mehmet)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _api.ChangeStatusAsync(id, TaskItemStatus.Done, Mehmet)).StatusCode);
    }

    [Fact]
    public async Task Todo_task_cannot_skip_to_done()
    {
        var id = await _api.CreateTaskAsync(Mehmet);

        var response = await _api.ChangeStatusAsync(id, TaskItemStatus.Done, Mehmet);

        await AssertRejectedAsync(response, HttpStatusCode.Conflict, "invalid_status_transition");
    }

    [Theory]
    [InlineData(TaskItemStatus.ToDo)]
    [InlineData(TaskItemStatus.InProgress)]
    public async Task Started_task_cannot_move_back_or_stay(TaskItemStatus target)
    {
        var id = await _api.CreateStartedTaskAsync(Mehmet);

        var response = await _api.ChangeStatusAsync(id, target, Mehmet);

        await AssertRejectedAsync(response, HttpStatusCode.Conflict, "invalid_status_transition");
    }

    // 2. kural
    [Fact]
    public async Task Task_cannot_be_done_until_every_subtask_is_completed()
    {
        var id = await _api.CreateStartedTaskAsync(Mehmet);
        var subTaskIds = new List<int>();
        for (var i = 1; i <= 3; i++)
        {
            var created = await _api.SendAsync(HttpMethod.Post, $"/api/tasks/{id}/subtasks", Mehmet, new { title = $"Alt {i}" });
            subTaskIds.Add((await ReadAsync<SubTaskResponse>(created)).Id);
        }
        await CompleteSubTaskAsync(id, subTaskIds[0]);
        await CompleteSubTaskAsync(id, subTaskIds[1]);

        var withOneOpen = await _api.ChangeStatusAsync(id, TaskItemStatus.Done, Mehmet);
        await AssertRejectedAsync(withOneOpen, HttpStatusCode.Conflict, "open_subtasks");

        await CompleteSubTaskAsync(id, subTaskIds[2]);
        var withNoneOpen = await _api.ChangeStatusAsync(id, TaskItemStatus.Done, Mehmet);
        Assert.Equal(HttpStatusCode.OK, withNoneOpen.StatusCode);
    }

    [Fact]
    public async Task Subtask_cannot_be_added_to_done_task()
    {
        var id = await _api.CreateStartedTaskAsync(Mehmet);
        await _api.ChangeStatusAsync(id, TaskItemStatus.Done, Mehmet);

        var response = await _api.SendAsync(HttpMethod.Post, $"/api/tasks/{id}/subtasks", Mehmet, new { title = "Geç kalan" });

        await AssertRejectedAsync(response, HttpStatusCode.Conflict, "task_already_done");
    }

    // 3. kural (yönetici dahil)
    [Theory]
    [InlineData(Mehmet)]
    [InlineData(Ayse)]
    public async Task Fourth_active_task_cannot_be_started(int assigneeId)
    {
        await StartTasksAsync(assigneeId, 3);
        var fourth = await _api.CreateTaskAsync(assigneeId);

        var response = await _api.ChangeStatusAsync(fourth, TaskItemStatus.InProgress, Ayse);

        await AssertRejectedAsync(response, HttpStatusCode.Conflict, "in_progress_limit");
    }

    [Fact]
    public async Task Active_task_cannot_be_reassigned_to_user_at_limit()
    {
        await StartTasksAsync(Mehmet, 3);
        var activeTaskOfCan = await _api.CreateStartedTaskAsync(Can);
        var todoTaskOfCan = await _api.CreateTaskAsync(Can);

        var active = await _api.ReassignAsync(activeTaskOfCan, Mehmet);
        await AssertRejectedAsync(active, HttpStatusCode.Conflict, "in_progress_limit");

        // Sınır yalnızca aktif görevler içindir.
        Assert.Equal(HttpStatusCode.OK, (await _api.ReassignAsync(todoTaskOfCan, Mehmet)).StatusCode);
    }

    [Fact]
    public async Task User_at_limit_can_still_edit_own_active_task()
    {
        await StartTasksAsync(Mehmet, 2);
        var third = await _api.CreateStartedTaskAsync(Mehmet);

        Assert.Equal(HttpStatusCode.OK, (await _api.ReassignAsync(third, Mehmet)).StatusCode);
    }

    // 4. kural
    [Fact]
    public async Task Only_assignee_or_manager_can_change_status()
    {
        var id = await _api.CreateTaskAsync(Mehmet);

        var byZeynep = await _api.ChangeStatusAsync(id, TaskItemStatus.InProgress, Zeynep);
        await AssertRejectedAsync(byZeynep, HttpStatusCode.Forbidden, "not_assignee_or_manager");

        var byManager = await _api.ChangeStatusAsync(id, TaskItemStatus.InProgress, Ayse);
        Assert.Equal(HttpStatusCode.OK, byManager.StatusCode);
    }

    // 5. kural
    [Fact]
    public async Task Every_status_change_is_recorded_and_rejected_ones_are_not()
    {
        var id = await _api.CreateTaskAsync(Mehmet);
        await _api.ChangeStatusAsync(id, TaskItemStatus.Done, Mehmet); // reddedilir
        await _api.ChangeStatusAsync(id, TaskItemStatus.InProgress, Ayse);
        await _api.ChangeStatusAsync(id, TaskItemStatus.Done, Mehmet);

        var response = await _api.SendAsync(HttpMethod.Get, $"/api/tasks/{id}/status-history", Zeynep);
        var history = await ReadAsync<List<StatusChangeResponse>>(response);

        Assert.Collection(history,
            first =>
            {
                Assert.Equal((TaskItemStatus.ToDo, TaskItemStatus.InProgress), (first.FromStatus, first.ToStatus));
                Assert.Equal(Ayse, first.ChangedBy.Id);
                Assert.Equal(DateTime.UtcNow, first.ChangedAt, TimeSpan.FromMinutes(1));
            },
            second =>
            {
                Assert.Equal((TaskItemStatus.InProgress, TaskItemStatus.Done), (second.FromStatus, second.ToStatus));
                Assert.Equal(Mehmet, second.ChangedBy.Id);
            });
    }

    [Fact]
    public async Task Deleting_task_removes_its_subtasks_and_history()
    {
        var id = await _api.CreateStartedTaskAsync(Mehmet);
        await _api.SendAsync(HttpMethod.Post, $"/api/tasks/{id}/subtasks", Mehmet, new { title = "Alt" });

        var deleted = await _api.SendAsync(HttpMethod.Delete, $"/api/tasks/{id}", Can);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        var again = await _api.SendAsync(HttpMethod.Delete, $"/api/tasks/{id}", Can);
        await AssertRejectedAsync(again, HttpStatusCode.NotFound, "task_not_found");
    }

    [Theory]
    [InlineData(null, "user_missing")]
    [InlineData(99, "user_unknown")]
    public async Task Request_without_known_user_is_rejected(int? userId, string code)
    {
        var response = await _api.SendAsync(HttpMethod.Get, "/api/tasks", userId);

        await AssertRejectedAsync(response, HttpStatusCode.Unauthorized, code);
    }

    private async Task StartTasksAsync(int assigneeId, int count)
    {
        for (var i = 0; i < count; i++)
        {
            await _api.CreateStartedTaskAsync(assigneeId);
        }
    }

    private async Task CompleteSubTaskAsync(int taskId, int subTaskId) =>
        (await _api.SendAsync(HttpMethod.Post, $"/api/tasks/{taskId}/subtasks/{subTaskId}/complete", Mehmet))
            .EnsureSuccessStatusCode();

    private static async Task AssertRejectedAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, await ReadErrorCodeAsync(response));
    }
}
